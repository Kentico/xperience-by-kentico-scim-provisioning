<#
.SYNOPSIS
    Regenerates the SCIM module's Info classes (*Info.generated.cs) in the core library from the DancingGoat database.

.DESCRIPTION
    The SCIM classes (KenticoLabsScimProvisioning.*) belong to the system module CMS.Labs.ScimProvisioning (CMS
    prefix). Xperience's code generator skips classes of system modules unless the application runs in development
    mode, so the script sets the CMSDevelopmentMode environment variable for the generator run only (never in
    appsettings: DancingGoat runs like a site that installed the library). The generator has no per-class output
    path: the script passes --include, --location (src/Kentico.Xperience.Labs.ScimProvisioning/Classes/{name}),
    and --namespace. See "Custom object types" in docs/Contributing-Setup.md.

    In development mode the generator writes non-partial classes; the object type configuration lives in partial
    classes next to them (*Info.cs), so the script adds the partial keyword back.

    Run it after changing ScimSchemaDefinition (installer) and starting DancingGoat once so the installer applies it
    to the database. Stop DancingGoat first unless you pass -NoBuild.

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
$classesPath = Join-Path $repositoryRoot 'src/Kentico.Xperience.Labs.ScimProvisioning/Classes'
$namespace = 'Kentico.Xperience.Labs.ScimProvisioning'
$classPattern = 'KenticoLabsScimProvisioning.*'

$started = Get-Date
$runArguments = @('run', '--launch-profile', 'DancingGoat')
if ($NoBuild) { $runArguments += '--no-build' }
$runArguments += @(
    '--', '--kxp-codegen',
    '--type', 'Classes',
    '--include', $classPattern,
    '--location', (Join-Path $classesPath '{name}'),
    '--namespace', $namespace,
    '--with-provider-class', 'False',
    '--skip-confirmation'
)

# The application reads appsettings from the current folder (content root). Development mode only for this run.
$previousDevelopmentMode = $env:CMSDevelopmentMode
$env:CMSDevelopmentMode = 'true'
Push-Location $projectPath
try {
    & dotnet @runArguments
    if ($LASTEXITCODE -ne 0) { throw "Code generation failed (exit code $LASTEXITCODE)." }
}
finally {
    Pop-Location
    $env:CMSDevelopmentMode = $previousDevelopmentMode
}

$generated = @(Get-ChildItem $classesPath -Recurse -Filter '*Info.generated.cs' | Where-Object LastWriteTime -GE $started)
if ($generated.Count -eq 0) {
    throw 'The generator wrote no files. Do the KenticoLabsScimProvisioning.* classes exist in the DancingGoat database (start DancingGoat once)?'
}

foreach ($file in $generated) {
    $content = [System.IO.File]::ReadAllText($file.FullName)
    # LF line endings like the rest of the repository (.gitattributes)
    $updated = ($content -replace "`r`n", "`n") -replace '(?m)^(\s*public )class (\w+Info) :', '$1partial class $2 :'
    if ($updated -ne $content) {
        [System.IO.File]::WriteAllText($file.FullName, $updated)
    }
    Write-Host "Generated $([System.IO.Path]::GetRelativePath($repositoryRoot, $file.FullName))"
}
