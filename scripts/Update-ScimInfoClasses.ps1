<#
.SYNOPSIS
    Regenerates the SCIM module's Info classes (*Info.generated.cs) in the core library from the DancingGoat database.

.DESCRIPTION
    The SCIM classes belong to the system module CMS.Labs.ScimProvisioning (CMS prefix). Xperience's code generator
    skips classes of system modules unless the application runs in development mode, so DancingGoat sets
    "CMSDevelopmentMode": true in appsettings.Development.json. The generator has no per-class output path:
    this script passes --location (src/Kentico.Xperience.Labs.ScimProvisioning/Data/{name}) and --namespace.

    In development mode the generator writes non-partial classes; the object type configuration lives in partial
    classes next to them (*Info.cs), so the script adds the partial keyword back.

    Run it after changing a SCIM class in the Modules application (development mode), then update
    ScimSchemaDefinition (installer) to match and build.

.EXAMPLE
    ./scripts/Update-ScimInfoClasses.ps1
    ./scripts/Update-ScimInfoClasses.ps1 -NoBuild    # DancingGoat already built (for example, running under Aspire)
#>
[CmdletBinding()]
param (
    # Skip building DancingGoat before running the generator
    [switch]$NoBuild
)

$ErrorActionPreference = 'Stop'

$repositoryRoot = Split-Path $PSScriptRoot -Parent
$projectPath = Join-Path $repositoryRoot 'examples/DancingGoat'
$dataPath = Join-Path $repositoryRoot 'src/Kentico.Xperience.Labs.ScimProvisioning/Data'
$namespace = 'Kentico.Xperience.Labs.ScimProvisioning.Data'
$classPattern = 'KenticoLabs.Scim*'

$started = Get-Date
$runArguments = @('run', '--launch-profile', 'DancingGoat')
if ($NoBuild) { $runArguments += '--no-build' }
$runArguments += @(
    '--', '--kxp-codegen',
    '--type', 'Classes',
    '--include', $classPattern,
    '--location', (Join-Path $dataPath '{name}'),
    '--namespace', $namespace,
    '--with-provider-class', 'False',
    '--skip-confirmation'
)

# The application reads appsettings from the current folder (content root)
Push-Location $projectPath
try {
    & dotnet @runArguments
    if ($LASTEXITCODE -ne 0) { throw "Code generation failed (exit code $LASTEXITCODE)." }
}
finally {
    Pop-Location
}

$generated = @(Get-ChildItem $dataPath -Recurse -Filter '*Info.generated.cs' | Where-Object LastWriteTime -GE $started)
if ($generated.Count -eq 0) {
    throw 'The generator wrote no files. Is "CMSDevelopmentMode": true in examples/DancingGoat/appsettings.Development.json?'
}

foreach ($file in $generated) {
    $content = [System.IO.File]::ReadAllText($file.FullName)
    $updated = $content -replace '(?m)^(\s*public )class (\w+Info) :', '$1partial class $2 :'
    if ($updated -ne $content) {
        [System.IO.File]::WriteAllText($file.FullName, $updated)
    }
    Write-Host "Generated $([System.IO.Path]::GetRelativePath($repositoryRoot, $file.FullName))"
}
