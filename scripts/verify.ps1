[CmdletBinding()]
param(
    [ValidateSet('Debug', 'Release')]
    [string] $Configuration = 'Release'
)

$ErrorActionPreference = 'Stop'

function Invoke-Checked {
    param([string] $Executable, [string[]] $Arguments)
    & $Executable @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "$Executable failed with exit code $LASTEXITCODE."
    }
}

if ([string]::IsNullOrWhiteSpace($env:STUDYTRACKER_TEST_CONNECTION)) {
    throw 'Set STUDYTRACKER_TEST_CONNECTION to a local test server with CREATE DATABASE permission. See docs/verification.md.'
}

$repositoryRoot = Split-Path $PSScriptRoot -Parent
$previousJwtKey = $env:Jwt__Key
Push-Location $repositoryRoot
try {
    # EF builds the host for design-time checks; this key is only for that check.
    $env:Jwt__Key = 'Verification-only-key-0123456789-0123456789-0123456789'
    Invoke-Checked -Executable dotnet -Arguments @('tool', 'restore')
    Invoke-Checked -Executable dotnet -Arguments @('restore', 'StudyTracker.API.slnx')
    Invoke-Checked -Executable dotnet -Arguments @('format', 'whitespace', 'StudyTracker.API.slnx', '--no-restore', '--verify-no-changes', '--exclude', 'Migrations')
    Invoke-Checked -Executable dotnet -Arguments @('format', 'style', 'StudyTracker.API.slnx', '--no-restore', '--verify-no-changes', '--diagnostics', 'IDE0005', 'IDE0065', 'IDE0161', '--severity', 'info', '--exclude', 'Migrations')
    Invoke-Checked -Executable dotnet -Arguments @('build', 'StudyTracker.API.slnx', '--configuration', $Configuration, '--no-restore', '--warnaserror')
    Invoke-Checked -Executable dotnet -Arguments @('ef', 'migrations', 'has-pending-model-changes', '--configuration', $Configuration, '--no-build', '--project', 'StudyTracker.API.csproj')
    Invoke-Checked -Executable node -Arguments @('tests/swagger-interceptor.mjs')
    Invoke-Checked -Executable dotnet -Arguments @('test', '--solution', 'StudyTracker.API.slnx', '--configuration', $Configuration, '--no-build')
    Invoke-Checked -Executable npm -Arguments @('ci', '--prefix', 'web', '--no-audit', '--no-fund')
    Invoke-Checked -Executable npm -Arguments @('run', 'lint', '--prefix', 'web', '--', '--max-warnings', '0')
    Invoke-Checked -Executable npm -Arguments @('run', 'build', '--prefix', 'web')
    Write-Host 'PASS: formatting, build, migration/model alignment, tests and frontend.'
}
finally {
    $env:Jwt__Key = $previousJwtKey
    Pop-Location
}
