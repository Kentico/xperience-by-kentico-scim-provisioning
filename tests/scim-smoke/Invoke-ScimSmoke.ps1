<#
.SYNOPSIS
    Smoke test of the /scim/v2 endpoint against a running DancingGoat.

.DESCRIPTION
    Runs the SCIM lifecycle (discovery, auth, users, groups, roles, last administrator, adoption, errors) and checks
    results over SCIM and, with a connection string, in the database. Cleans up the users and groups it creates.

    Needs a bearer token. Until the administration UI can create tokens (slice 4), insert one directly; the token
    format and hash are described in src/Kentico.Xperience.Labs.ScimProvisioning/Auth/ScimTokenFormat.cs.

    The last administrator and adoption checks change the database directly (they disable the built-in administrator
    for a moment and insert an unmanaged user) and restore it afterwards. Skip them with -SkipDatabaseChecks.

.EXAMPLE
    ./tests/scim-smoke/Invoke-ScimSmoke.ps1 -Token xpscim_abcd1234_...
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string] $Token,

    [string] $BaseUrl = 'http://localhost:44221/scim/v2',

    [string] $ConnectionString = 'Server=localhost,1433;Database=xperience-by-kentico-scim-provisioning;User ID=sa;Password=Pass@12345;TrustServerCertificate=True;Encrypt=False',

    # Role code name that a group with the same name maps to
    [string] $RoleName = 'dancinggoat.articlereviewer',

    [switch] $SkipDatabaseChecks
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$script:Failures = [System.Collections.Generic.List[string]]::new()
$script:Passed = 0
$client = [System.Net.Http.HttpClient]::new()
$suffix = [Guid]::NewGuid().ToString('N').Substring(0, 8)
$userName = "smoke.$suffix@example.com"
$created = @{ Users = [System.Collections.Generic.List[string]]::new(); Groups = [System.Collections.Generic.List[string]]::new() }
$useDatabase = -not $SkipDatabaseChecks -and (Get-Command Invoke-Sqlcmd -ErrorAction SilentlyContinue)

function Invoke-Scim {
    param(
        [string] $Method,
        [string] $Path,
        $Body = $null,
        [string] $BearerToken = $Token,
        [switch] $NoAuth
    )

    $request = [System.Net.Http.HttpRequestMessage]::new([System.Net.Http.HttpMethod]::new($Method), "$BaseUrl$Path")
    if (-not $NoAuth) {
        $request.Headers.Authorization = [System.Net.Http.Headers.AuthenticationHeaderValue]::new('Bearer', $BearerToken)
    }

    if ($null -ne $Body) {
        $json = if ($Body -is [string]) { $Body } else { $Body | ConvertTo-Json -Depth 20 -Compress }
        $request.Content = [System.Net.Http.StringContent]::new($json, [Text.Encoding]::UTF8, 'application/scim+json')
    }

    $response = $client.Send($request)
    $text = $response.Content.ReadAsStringAsync().GetAwaiter().GetResult()
    [pscustomobject]@{
        Status   = [int]$response.StatusCode
        Headers  = $response.Headers
        Content  = $response.Content.Headers
        Json     = if ($text) { $text | ConvertFrom-Json -Depth 20 } else { $null }
        Text     = $text
    }
}

function Assert-That {
    param([string] $Name, [bool] $Condition, [string] $Detail = '')
    if ($Condition) {
        $script:Passed++
        Write-Host "  PASS $Name" -ForegroundColor Green
    }
    else {
        $script:Failures.Add("$Name $Detail")
        Write-Host "  FAIL $Name $Detail" -ForegroundColor Red
    }
}

function Assert-Status {
    param([string] $Name, $Response, [int] $Expected)
    Assert-That $Name ($Response.Status -eq $Expected) "(expected $Expected, got $($Response.Status): $($Response.Text))"
}

function Invoke-Db {
    param([string] $Query)
    Invoke-Sqlcmd -ConnectionString $ConnectionString -Query $Query
}

function Get-DbUser {
    param([string] $Id)
    Invoke-Db "SELECT UserID, UserName, FirstName, UserEnabled, UserIsExternal, UserAdministrationAccess, UserScimManaged, UserScimExternalId, UserSecurityStamp FROM CMS_User WHERE UserGUID = '$Id'"
}

function Test-DbUserRole {
    param([string] $Id, [string] $Role)
    $row = Invoke-Db "SELECT COUNT(*) AS n FROM CMS_UserRole ur JOIN CMS_User u ON u.UserID = ur.UserID JOIN CMS_Role r ON r.RoleID = ur.RoleID WHERE u.UserGUID = '$Id' AND r.RoleName = N'$Role'"
    $row.n -gt 0
}

function New-PatchOp {
    param([object[]] $Operations)
    @{ schemas = @('urn:ietf:params:scim:api:messages:2.0:PatchOp'); Operations = $Operations }
}

try {
    Write-Host 'Discovery'
    $r = Invoke-Scim GET '/ServiceProviderConfig'
    Assert-Status 'ServiceProviderConfig 200' $r 200
    Assert-That 'ServiceProviderConfig content type' ($r.Content.ContentType.MediaType -eq 'application/scim+json')
    Assert-That 'patch supported' ($r.Json.patch.supported -eq $true)
    $r = Invoke-Scim GET '/ResourceTypes'
    Assert-That 'ResourceTypes lists User and Group' ((@($r.Json.Resources.name) -join ',') -eq 'User,Group')
    $r = Invoke-Scim GET '/Schemas'
    Assert-Status 'Schemas 200' $r 200

    Write-Host 'Authentication'
    $r = Invoke-Scim GET '/Users' -NoAuth
    Assert-Status 'no token 401' $r 401
    Assert-That 'no token WWW-Authenticate: Bearer' (($r.Headers.WwwAuthenticate | Select-Object -First 1).Scheme -eq 'Bearer')
    Assert-That 'no token SCIM error body' ($r.Json.status -eq '401')
    $r = Invoke-Scim GET '/Users' -BearerToken 'xpscim_abcd1234_wrong'
    Assert-Status 'bad token 401' $r 401

    Write-Host 'Users'
    $body = @{
        schemas    = @('urn:ietf:params:scim:schemas:core:2.0:User', 'urn:ietf:params:scim:schemas:extension:enterprise:2.0:User')
        externalId = "ext-$suffix"
        userName   = $userName
        active     = $true
        name       = @{ givenName = 'Smoke'; familyName = 'Test'; formatted = 'Smoke Test' }
        emails     = @(@{ primary = $true; type = 'work'; value = $userName })
        password   = 'ignored'
    }
    $r = Invoke-Scim POST '/Users' $body
    Assert-Status 'create user 201' $r 201
    $userId = $r.Json.id
    $created.Users.Add($userId)
    Assert-That 'create user Location' ("$($r.Headers.Location)" -eq "$BaseUrl/Users/$userId")
    Assert-That 'create user returns externalId' ($r.Json.externalId -eq "ext-$suffix")
    if ($useDatabase) {
        $db = Get-DbUser $userId
        Assert-That 'DB: managed, external, admin access, enabled' ($db.UserScimManaged -and $db.UserIsExternal -and $db.UserAdministrationAccess -and $db.UserEnabled)
    }

    $r = Invoke-Scim POST '/Users' $body
    Assert-Status 'duplicate userName 409' $r 409
    Assert-That 'duplicate scimType uniqueness' ($r.Json.scimType -eq 'uniqueness')

    $r = Invoke-Scim GET "/Users?filter=userName+eq+%22$([Uri]::EscapeDataString($userName.ToUpperInvariant()))%22"
    Assert-That 'filter userName (case-insensitive) finds 1' ($r.Json.totalResults -eq 1 -and $r.Json.Resources[0].id -eq $userId)
    $r = Invoke-Scim GET "/Users?filter=externalId%20eq%20%22ext-$suffix%22&aadOptscim062020"
    Assert-That 'filter externalId + unknown query parameter finds 1' ($r.Json.totalResults -eq 1)
    $r = Invoke-Scim GET "/Users/$userId"
    Assert-Status 'get user 200' $r 200

    $r = Invoke-Scim PATCH "/Users/$userId" (New-PatchOp @(
            @{ op = 'Replace'; value = @{ displayName = 'Smokey Test'; 'name.givenName' = 'Smokey' } },
            @{ op = 'Replace'; path = 'emails[type eq "work"].value'; value = "renamed.$userName" }))
    Assert-Status 'Entra profile PATCH 200' $r 200
    Assert-That 'PATCH applied givenName and email' ($r.Json.name.givenName -eq 'Smokey' -and $r.Json.emails[0].value -eq "renamed.$userName")

    $stampBefore = if ($useDatabase) { (Get-DbUser $userId).UserSecurityStamp } else { $null }
    $r = Invoke-Scim PATCH "/Users/$userId" (New-PatchOp @(@{ op = 'Replace'; path = 'active'; value = 'False' }))
    Assert-Status 'PATCH active "False" 200' $r 200
    Assert-That 'PATCH active false returned' ($r.Json.active -eq $false)
    if ($useDatabase) {
        $db = Get-DbUser $userId
        Assert-That 'DB: user disabled' (-not $db.UserEnabled)
        Assert-That 'DB: security stamp changed' ("$($db.UserSecurityStamp)" -ne "$stampBefore")
    }

    $current = (Invoke-Scim GET "/Users/$userId").Json
    $current.active = $true
    $r = Invoke-Scim PUT "/Users/$userId" $current
    Assert-Status 'Okta PUT active true 200' $r 200
    Assert-That 'PUT active true returned' ($r.Json.active -eq $true)
    if ($useDatabase) { Assert-That 'DB: user enabled' ((Get-DbUser $userId).UserEnabled) }

    Write-Host 'Groups and roles'
    $r = Invoke-Scim POST '/Groups' @{ schemas = @('urn:ietf:params:scim:schemas:core:2.0:Group', 'http://schemas.microsoft.com/2006/11/ResourceManagement/ADSCIM/2.0/Group'); displayName = $RoleName; externalId = "grp-$suffix" }
    Assert-Status 'create mapped group 201' $r 201
    $mappedId = $r.Json.id
    $created.Groups.Add($mappedId)
    $r = Invoke-Scim POST '/Groups' @{ schemas = @('urn:ietf:params:scim:schemas:core:2.0:Group'); displayName = "Smoke unmapped $suffix"; members = @(@{ value = $userId }) }
    Assert-Status 'create unmapped group with member 201' $r 201
    $unmappedId = $r.Json.id
    $created.Groups.Add($unmappedId)
    Assert-That 'unmapped group returns member' (@($r.Json.members).Count -eq 1 -and $r.Json.members[0].value -eq $userId)
    if ($useDatabase) {
        $mappedRole = (Invoke-Db "SELECT ScimGroupRoleID FROM KenticoLabsScimProvisioning_ScimGroup WHERE ScimGroupGuid = '$mappedId'").ScimGroupRoleID
        $unmappedRole = (Invoke-Db "SELECT ScimGroupRoleID FROM KenticoLabsScimProvisioning_ScimGroup WHERE ScimGroupGuid = '$unmappedId'").ScimGroupRoleID
        Assert-That 'DB: group with role code name is mapped' ($mappedRole -is [int] -and $mappedRole -gt 0)
        Assert-That 'DB: other group is unmapped' ($unmappedRole -is [DBNull] -or $unmappedRole -eq 0)
        Assert-That 'DB: unmapped membership grants no role' (-not (Test-DbUserRole $userId $RoleName))
    }

    $r = Invoke-Scim GET "/Groups?excludedAttributes=members&filter=displayName+eq+%22$([Uri]::EscapeDataString($RoleName))%22"
    Assert-That 'filter group by displayName, members excluded' ($r.Json.totalResults -eq 1 -and -not ($r.Json.Resources[0].PSObject.Properties.Name -contains 'members'))

    $r = Invoke-Scim PATCH "/Groups/$mappedId" (New-PatchOp @(@{ op = 'Add'; path = 'members'; value = @(@{ value = $userId }) }))
    Assert-Status 'add member 200' $r 200
    if ($useDatabase) { Assert-That 'DB: member got mapped role' (Test-DbUserRole $userId $RoleName) }
    $r = Invoke-Scim GET "/Users/$userId"
    Assert-That 'user groups lists both groups' (@($r.Json.groups).Count -eq 2)

    $r = Invoke-Scim PATCH "/Groups/$mappedId" (New-PatchOp @(@{ op = 'Remove'; path = 'members'; value = @(@{ value = $userId }) }))
    Assert-Status 'Entra member removal 200' $r 200
    if ($useDatabase) { Assert-That 'DB: role removed' (-not (Test-DbUserRole $userId $RoleName)) }

    $r = Invoke-Scim PATCH "/Groups/$mappedId" (New-PatchOp @(@{ op = 'Replace'; path = 'displayName'; value = "Renamed $suffix" }))
    Assert-Status 'rename group 200' $r 200
    if ($useDatabase) {
        $roleAfter = (Invoke-Db "SELECT ScimGroupRoleID FROM KenticoLabsScimProvisioning_ScimGroup WHERE ScimGroupGuid = '$mappedId'").ScimGroupRoleID
        Assert-That 'DB: rename keeps role mapping' ($roleAfter -eq $mappedRole)
    }
    $r = Invoke-Scim PUT "/Groups/$mappedId" @{ schemas = @('urn:ietf:params:scim:schemas:core:2.0:Group'); id = $mappedId; displayName = "Renamed $suffix"; members = @(@{ value = $userId }) }
    Assert-Status 'Okta group PUT with member 200' $r 200
    if ($useDatabase) { Assert-That 'DB: renamed group still grants role' (Test-DbUserRole $userId $RoleName) }

    Write-Host 'Errors'
    $r = Invoke-Scim GET '/Users?filter=userName+co+%22smoke%22'
    Assert-Status 'unsupported operator 400' $r 400
    Assert-That 'invalidFilter scimType' ($r.Json.scimType -eq 'invalidFilter')
    $r = Invoke-Scim GET '/Me'
    Assert-Status '/Me 501' $r 501
    $r = Invoke-Scim GET '/Bogus'
    Assert-Status 'unknown endpoint 404' $r 404
    $r = Invoke-Scim GET "/Users/$([Guid]::NewGuid())"
    Assert-Status 'unknown user 404' $r 404
    $r = Invoke-Scim POST '/Users' '{"schemas":'
    Assert-Status 'bad JSON 400' $r 400
    $r = Invoke-Scim PATCH "/Users/$userId" (New-PatchOp @(@{ op = 'replace'; path = 'groups'; value = @() }))
    Assert-That 'PATCH read-only groups 400 mutability' ($r.Status -eq 400 -and $r.Json.scimType -eq 'mutability')

    if ($useDatabase) {
        Write-Host 'Last administrator'
        $adminRoleId = (Invoke-Db "SELECT RoleID FROM CMS_Role WHERE RoleName = N'administrator'").RoleID
        $db = Get-DbUser $userId
        $otherAdmins = @(Invoke-Db "SELECT u.UserID FROM CMS_User u JOIN CMS_UserRole ur ON ur.UserID = u.UserID WHERE ur.RoleID = $adminRoleId AND u.UserEnabled = 1")
        $otherAdminIds = ($otherAdmins | ForEach-Object { $_.UserID }) -join ','
        try {
            Invoke-Db "INSERT INTO CMS_UserRole (UserID, RoleID) VALUES ($($db.UserID), $adminRoleId)"
            if ($otherAdminIds) { Invoke-Db "UPDATE CMS_User SET UserEnabled = 0 WHERE UserID IN ($otherAdminIds)" }

            $r = Invoke-Scim PATCH "/Users/$userId" (New-PatchOp @(@{ op = 'replace'; path = 'active'; value = $false }))
            Assert-That 'disable last administrator 400 mutability' ($r.Status -eq 400 -and $r.Json.scimType -eq 'mutability') $r.Text
            $r = Invoke-Scim DELETE "/Users/$userId"
            Assert-That 'delete last administrator 400 mutability' ($r.Status -eq 400 -and $r.Json.scimType -eq 'mutability') $r.Text
            Assert-That 'DB: last administrator still enabled' ((Get-DbUser $userId).UserEnabled)
        }
        finally {
            if ($otherAdminIds) { Invoke-Db "UPDATE CMS_User SET UserEnabled = 1 WHERE UserID IN ($otherAdminIds)" }
            Invoke-Db "DELETE FROM CMS_UserRole WHERE UserID = $($db.UserID) AND RoleID = $adminRoleId"
        }

        Write-Host 'Adoption'
        $r = Invoke-Scim POST '/Users' @{ schemas = @('urn:ietf:params:scim:schemas:core:2.0:User'); userName = 'administrator'; active = $true }
        Assert-That 'built-in administrator not adopted (409)' ($r.Status -eq 409) $r.Text
        $adoptGuid = [Guid]::NewGuid().ToString()
        $adoptName = "jit.$suffix@example.com"
        Invoke-Db @"
INSERT INTO CMS_User (UserName, FirstName, LastName, Email, UserPassword, UserEnabled, UserCreated, UserGUID, UserLastModified, UserIsPendingRegistration, UserAdministrationAccess, UserIsExternal, UserAuthenticatorSharedKeyResetRequested, UserFailedLoginAttempts, UserScimManaged)
VALUES (N'$adoptName', N'Jit', N'User', N'$adoptName', N'', 1, SYSDATETIME(), '$adoptGuid', SYSDATETIME(), 0, 1, 1, 0, 0, 0)
"@
        $created.Users.Add($adoptGuid)
        $r = Invoke-Scim GET "/Users?filter=userName+eq+%22$([Uri]::EscapeDataString($adoptName))%22"
        Assert-That 'unmanaged user not returned by GET filter' ($r.Json.totalResults -eq 0)
        $r = Invoke-Scim POST '/Users' @{ schemas = @('urn:ietf:params:scim:schemas:core:2.0:User'); userName = $adoptName; name = @{ givenName = 'Adopted'; familyName = 'User' }; active = $true }
        Assert-Status 'adopt unmanaged user 201' $r 201
        Assert-That 'adopted user keeps its UserGUID' ($r.Json.id -eq $adoptGuid)
        Assert-That 'DB: adopted user managed' ((Get-DbUser $adoptGuid).UserScimManaged)
    }

    Write-Host 'Delete'
    foreach ($id in @($created.Groups)) {
        $r = Invoke-Scim DELETE "/Groups/$id"
        Assert-Status "delete group 204" $r 204
    }
    if ($useDatabase) { Assert-That 'DB: group delete removed role' (-not (Test-DbUserRole $userId $RoleName)) }
    $created.Groups.Clear()
    foreach ($id in @($created.Users)) {
        $r = Invoke-Scim DELETE "/Users/$id"
        Assert-Status 'delete user 204' $r 204
        $r = Invoke-Scim GET "/Users/$id"
        Assert-Status 'deleted user 404' $r 404
    }
    $created.Users.Clear()
}
finally {
    foreach ($id in @($created.Groups)) { Invoke-Scim DELETE "/Groups/$id" | Out-Null }
    foreach ($id in @($created.Users)) { Invoke-Scim DELETE "/Users/$id" | Out-Null }
    $client.Dispose()
}

Write-Host ''
Write-Host "Passed: $script:Passed, failed: $($script:Failures.Count)"
if ($script:Failures.Count -gt 0) {
    $script:Failures | ForEach-Object { Write-Host "  $_" -ForegroundColor Red }
    exit 1
}
