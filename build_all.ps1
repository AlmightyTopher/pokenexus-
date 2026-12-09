# PokeNexus build + verification pipeline.
# Builds every project, then runs the verification harnesses (the harnesses are
# the test-equivalent until xUnit test projects land). Fails the script on any
# failure so CI / a smoke-test wrapper can rely on the exit code.
# Usage:  pwsh .\build_all.ps1
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot

function Invoke-Step {
    param([string]$Title, [scriptblock]$Body)
    Write-Host "== $Title ==" -ForegroundColor Cyan
    & $Body
    if ($LASTEXITCODE -ne 0) { throw "$Title failed (exit $LASTEXITCODE)" }
}

$projects = @(
    'src\PokeNexus.Core',
    'src\PokeNexus.Providers',
    'src\PokeNexus.Emulators',
    'src\PokeNexus.App',
    'tools\DataModelCheck',
    'tools\IdentificationCheck',
    'tools\EmulatorCheck',
    'tools\UiCheck'
)

foreach ($p in $projects) {
    Invoke-Step "build $p" { dotnet build (Join-Path $root $p) --nologo }
}

Invoke-Step "DataModelCheck"     { dotnet run --project (Join-Path $root 'tools\DataModelCheck') }
Invoke-Step "IdentificationCheck" { dotnet run --project (Join-Path $root 'tools\IdentificationCheck') }
Invoke-Step "EmulatorCheck"      { dotnet run --project (Join-Path $root 'tools\EmulatorCheck') }
Invoke-Step "UiCheck"            { dotnet run --project (Join-Path $root 'tools\UiCheck') }

Write-Host "ALL BUILDS AND CHECKS PASSED" -ForegroundColor Green
