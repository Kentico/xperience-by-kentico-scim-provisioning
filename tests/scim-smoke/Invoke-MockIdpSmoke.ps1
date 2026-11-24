<#
.SYNOPSIS
    Drives the MockIdp (examples/MockIdp) through the provisioning lifecycle against a running DancingGoat.

.DESCRIPTION
    For each profile (okta, entra): assign -> profile update -> deactivate -> reactivate -> group push ->
    membership add/remove -> group rename -> user delete in the IdP -> group delete. Fails when a SCIM exchange
    fails or the DancingGoat database does not show the expected state. Removes what it created.

.EXAMPLE
    ./tests/scim-smoke/Invoke-MockIdpSmoke.ps1 -Token xpscim_abcd1234_...
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string] $Token,

    [string] $MockIdpUrl = 'http://localhost:44231',

    [string] $ScimBaseUrl = 'http://localhost:44221/scim/v2',

    [string] $ConnectionString = 'Server=localhost,1433;Database=xperience-by-kentico-scim-provisioning;User ID=sa;Password=Pass@12345;TrustServerCertificate=True;Encrypt=False',

    [string] $RoleName = 'dancinggoat.articlereviewer',

    [string[]] $Profiles = @('okta', 'entra'),

    [switch] $AadOptscim062020
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$script:Failures = [System.Collections.Generic.List[string]]::new()
$script:Passed = 0

function Invoke-Idp {
    param([string] $Method, [string] $Path, $Body = $null)
    $params = @{ Method = $Method; Uri = "$MockIdpUrl$Path"; ContentType = 'application/json'; SkipHttpErrorCheck = $true }
    if ($null -ne $Body) { $params.Body = $Body | ConvertTo-Json -Depth 10 -Compress }
    Invoke-RestMethod @params
}

function Assert-That {
    param([string] $Name, [bool] $Condition, [string] $Detail = '')
    if ($Condition) { $script:Passed++; Write-Host "  PASS $Name" -ForegroundColor Green }
    else { $script:Failures.Add("$Name $Detail"); Write-Host "  FAIL $Name $Detail" -ForegroundColor Red }
}

function Assert-Action {
    param([string] $Name, $Result, [string[]] $ExpectedMethods = @())
    $exchanges = @($Result.exchanges)
    $summary = ($exchanges | ForEach-Object { "$($_.method) $(([Uri]$_.url).AbsolutePath) $($_.status)" }) -join '; '
    $failed = @($exchanges | Where-Object { $_.status -lt 200 -or $_.status -ge 300 })
    Assert-That "$Name [$summary]" ($failed.Count -eq 0 -and $exchanges.Count -gt 0) (($failed | ForEach-Object { $_.responseBody | ConvertTo-Json -Compress -Depth 5 }) -join ' ')
    foreach ($method in $ExpectedMethods) {
        Assert-That "  $Name sends $method" (@($exchanges.method) -contains $method)
    }
}

function Invoke-Db {
    param([string] $Query)
    Invoke-Sqlcmd -ConnectionString $ConnectionString -Query $Query
}

function Get-DbUser {
    param([string] $Id)
    Invoke-Db "SELECT UserID, FirstName, Email, UserEnabled, UserScimManaged, UserScimExternalId FROM CMS_User WHERE UserGUID = '$Id'"
}

function Test-DbUserRole {
    param([string] $Id)
    (Invoke-Db "SELECT COUNT(*) AS n FROM CMS_UserRole ur JOIN CMS_User u ON u.UserID = ur.UserID JOIN CMS_Role r ON r.RoleID = ur.RoleID WHERE u.UserGUID = '$Id' AND r.RoleName = N'$RoleName'").n -gt 0
}

$http = [System.Net.Http.HttpClient]::new()
$http.DefaultRequestHeaders.Authorization = [System.Net.Http.Headers.AuthenticationHeaderValue]::new('Bearer', $Token)

try {
    foreach ($profile in $Profiles) {
        Write-Host "Profile $profile"
        $suffix = [Guid]::NewGuid().ToString('N').Substring(0, 6)
        Invoke-Idp POST '/api/reset' | Out-Null
        Invoke-Idp DELETE '/api/log' | Out-Null
        Invoke-Idp PUT '/api/config' @{ scimBaseUrl = $ScimBaseUrl; token = $Token; profile = $profile; aadOptscim062020 = [bool]$AadOptscim062020 } | Out-Null

        $alice = (Invoke-Idp POST '/api/users' @{ userName = "alice.$suffix@example.com"; givenName = 'Alice'; familyName = 'Smith'; email = "alice.$suffix@example.com" }).item
        $bob = (Invoke-Idp POST '/api/users' @{ userName = "bob.$suffix@example.com"; givenName = 'Bob'; email = "bob.$suffix@example.com" }).item

        $r = Invoke-Idp POST "/api/users/$($alice.id)/assign"
        Assert-Action 'assign alice' $r @('GET', 'POST')
        $aliceId = $r.item.scimId
        $db = Get-DbUser $aliceId
        Assert-That 'DB: alice provisioned, managed, externalId stored' ($db.UserScimManaged -and $db.UserEnabled -and $db.UserScimExternalId -eq $alice.id)
        $r = Invoke-Idp POST "/api/users/$($bob.id)/assign"
        Assert-Action 'assign bob' $r
        $bobId = $r.item.scimId

        $expectedUpdate = if ($profile -eq 'okta') { 'PUT' } else { 'PATCH' }
        $r = Invoke-Idp PUT "/api/users/$($alice.id)" @{ givenName = 'Alicia'; email = "alicia.$suffix@example.com" }
        Assert-Action 'profile update' $r @($expectedUpdate)
        $db = Get-DbUser $aliceId
        Assert-That 'DB: profile updated' ($db.FirstName -eq 'Alicia' -and $db.Email -eq "alicia.$suffix@example.com") "($($db.FirstName), $($db.Email))"
        $r = Invoke-Idp PUT "/api/users/$($bob.id)" @{ familyName = 'Jones' }
        Assert-Action 'profile update adds missing value' $r

        $r = Invoke-Idp POST "/api/users/$($alice.id)/deactivate"
        Assert-Action 'deactivate' $r @($expectedUpdate)
        Assert-That 'DB: alice disabled' (-not (Get-DbUser $aliceId).UserEnabled)
        $r = Invoke-Idp POST "/api/users/$($alice.id)/reactivate"
        Assert-Action 'reactivate' $r
        Assert-That 'DB: alice enabled' ((Get-DbUser $aliceId).UserEnabled)

        $group = (Invoke-Idp POST '/api/groups' @{ displayName = $RoleName; members = @($alice.id) }).item
        $r = Invoke-Idp POST "/api/groups/$($group.id)/push"
        Assert-Action 'push group' $r @('POST')
        $groupId = $r.item.scimId
        if (-not (@($r.exchanges.method) -contains 'PATCH') -and $profile -eq 'entra') {
            # Entra pushes the group, then adds members with PATCH
            Write-Host '  (no member PATCH on push)'
        }
        $mappedRole = (Invoke-Db "SELECT ScimGroupRoleID FROM KenticoLabsScimProvisioning_ScimGroup WHERE ScimGroupGuid = '$groupId'").ScimGroupRoleID
        Assert-That 'DB: pushed group mapped to role' ($mappedRole -is [int] -and $mappedRole -gt 0)

        $r = Invoke-Idp POST "/api/groups/$($group.id)/members/$($alice.id)"
        if (@($r.exchanges).Count -gt 0) { Assert-Action 'add alice' $r }
        $r = Invoke-Idp POST "/api/groups/$($group.id)/members/$($bob.id)"
        Assert-Action 'add bob' $r
        Assert-That 'DB: alice and bob have the role' ((Test-DbUserRole $aliceId) -and (Test-DbUserRole $bobId))

        $r = Invoke-Idp DELETE "/api/groups/$($group.id)/members/$($bob.id)"
        Assert-Action 'remove bob' $r
        Assert-That 'DB: bob lost the role, alice kept it' ((-not (Test-DbUserRole $bobId)) -and (Test-DbUserRole $aliceId))

        $r = Invoke-Idp PUT "/api/groups/$($group.id)" @{ displayName = "Renamed $suffix" }
        Assert-Action 'rename group' $r
        $roleAfter = (Invoke-Db "SELECT ScimGroupRoleID, ScimGroupDisplayName FROM KenticoLabsScimProvisioning_ScimGroup WHERE ScimGroupGuid = '$groupId'")
        Assert-That 'DB: rename kept mapping' ($roleAfter.ScimGroupRoleID -eq $mappedRole -and $roleAfter.ScimGroupDisplayName -eq "Renamed $suffix")

        $r = Invoke-Idp POST '/api/sync'
        Assert-That "sync [$(@($r.exchanges).Count) exchanges]" (@($r.exchanges | Where-Object { $_.status -ge 300 }).Count -eq 0)

        $r = Invoke-Idp DELETE "/api/users/$($bob.id)"
        Assert-Action 'delete bob in IdP' $r
        if ($profile -eq 'okta') {
            Assert-That 'DB: okta deactivates bob (no DELETE)' (-not (Get-DbUser $bobId).UserEnabled)
        }
        else {
            Assert-That 'DB: entra deleted bob' ($null -eq (Get-DbUser $bobId))
        }

        $r = Invoke-Idp DELETE "/api/groups/$($group.id)"
        Assert-Action 'delete group' $r @('DELETE')
        Assert-That 'DB: group delete removed alice role' (-not (Test-DbUserRole $aliceId))

        $r = Invoke-Idp POST "/api/users/$($alice.id)/unassign"
        Assert-Action 'unassign alice' $r
        Assert-That 'DB: unassigned alice disabled' (-not (Get-DbUser $aliceId).UserEnabled)

        # Clean up: Okta never deletes users
        foreach ($id in @($aliceId, $bobId)) {
            if (Get-DbUser $id) { $http.DeleteAsync("$ScimBaseUrl/Users/$id").GetAwaiter().GetResult() | Out-Null }
        }
        Assert-That 'cleanup removed provisioned users' (($null -eq (Get-DbUser $aliceId)) -and ($null -eq (Get-DbUser $bobId)))
    }
}
finally {
    $http.Dispose()
}

Write-Host ''
Write-Host "Passed: $script:Passed, failed: $($script:Failures.Count)"
if ($script:Failures.Count -gt 0) {
    $script:Failures | ForEach-Object { Write-Host "  $_" -ForegroundColor Red }
    exit 1
}
