# PokeNexus release builder + incremental USB deployer.
#
# 1. Builds the app, UI, installer, and release-owned dependencies.
# 2. Stages a verified release under artifacts\release\<version> on the local disk.
# 3. Writes release-manifest.json + SHA256SUMS.txt and runs the deterministic gates.
# 4. Writes BETA_READY.txt only when the gates pass.
# 5. Optionally updates a PokeNexus USB incrementally through Update-PokeNexusUsb.ps1.
#
# ROMs, saves, emulator portable state, the WebView2 profile, logs, and unknown
# files are never copied into the release and never touched on the USB.
#
# Usage:
#   pwsh tools\Build-BetaRelease.ps1
#   pwsh tools\Build-BetaRelease.ps1 -Deploy -Drive I:
#   pwsh tools\Build-BetaRelease.ps1 -SkipBuild -Deploy
[CmdletBinding()]
param(
    [string]$Drive,
    [switch]$Deploy,
    [switch]$SkipBuild,
    [switch]$SkipUiBuild,
    [switch]$SkipUiGate,
    [switch]$PlanOnly
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'PokeNexusRelease.Common.ps1')

$repo = Get-PokeNexusRepoRoot
$version = Get-PokeNexusVersion -RepoRoot $repo
$stage = Join-Path $repo "artifacts\release\$version"
$payload = Join-Path $stage 'payload\PokeNexus'
$uiDir = Join-Path $repo 'web\PokeNexus.UI'

$deployCsproj = Join-Path $repo 'tools\Deploy\Deploy.csproj'
$deployVersion = ([regex]::Match([System.IO.File]::ReadAllText($deployCsproj), '<Version>\s*([^<]+?)\s*</Version>')).Groups[1].Value
if ($deployVersion -ne $version) { throw "Version mismatch: app $version, installer $deployVersion" }

Write-Output "PokeNexus $version"
Write-Output "Stage: $stage"

function Invoke-Step([string]$title, [scriptblock]$body) {
    Write-Output "== $title =="
    & $body
    if ($LASTEXITCODE -ne 0) { throw "$title failed (exit $LASTEXITCODE)" }
}

if (-not $SkipUiBuild) {
    Invoke-Step 'build web UI' {
        Push-Location $uiDir
        try { & npm run build } finally { Pop-Location }
    }
}

if (-not $SkipBuild) {
    if (Test-Path -LiteralPath $stage) { Remove-Item -LiteralPath $stage -Recurse -Force }
    New-Item -ItemType Directory -Force -Path (Join-Path $payload 'data'),(Join-Path $payload 'dependencies') | Out-Null

    Invoke-Step 'publish app (self-contained)' {
        & dotnet publish (Join-Path $repo 'src\PokeNexus.App\PokeNexus.App.csproj') -c Release -r win-x64 --self-contained true -o $payload --nologo
    }

    Write-Output '== stage UI assets =='
    $uiDest = Join-Path $payload 'ui'
    if (Test-Path -LiteralPath $uiDest) { Remove-Item -LiteralPath $uiDest -Recurse -Force }
    Copy-Item -LiteralPath (Join-Path $uiDir 'dist') -Destination $uiDest -Recurse -Force

    Write-Output '== stage DAT files =='
    $datDest = Join-Path $payload 'data\dat'
    if (Test-Path -LiteralPath $datDest) { Remove-Item -LiteralPath $datDest -Recurse -Force }
    Copy-Item -LiteralPath (Join-Path $repo 'data\dat') -Destination $datDest -Recurse -Force

    Write-Output '== stage dependencies (emulator user state excluded) =='
    $depDest = Join-Path $payload 'dependencies'
    $copied = Copy-PokeNexusManagedTree -Source (Join-Path $repo 'dependencies') -Destination $depDest -RelativePrefix 'dependencies'
    Write-Output "  $copied files"

    Invoke-Step 'publish installer (single-file)' {
        & dotnet publish (Join-Path $repo 'tools\Deploy\Deploy.csproj') -c Release -r win-x64 --self-contained true -o $stage --nologo
    }
    # Debug symbols are not part of the distribution and would pollute the USB root.
    Get-ChildItem -LiteralPath $stage -Filter 'PokeNexus-Setup.pdb' -File -ErrorAction SilentlyContinue | Remove-Item -Force
}

foreach ($required in @(
    (Join-Path $payload 'PokeNexus.exe'),
    (Join-Path $payload 'ui\index.html'),
    (Join-Path $payload 'dependencies\webview2\MicrosoftEdgeWebView2RuntimeInstallerX64.exe'),
    (Join-Path $payload 'dependencies\vc_redist\vc_redist.x64.exe'),
    (Join-Path $stage 'PokeNexus-Setup.exe')
)) {
    if (-not (Test-Path -LiteralPath $required)) { throw "Staged release is missing: $required" }
}

Copy-Item -LiteralPath (Join-Path $repo 'BETA_TESTER_GUIDE.txt') -Destination (Join-Path $stage 'BETA_TESTER_GUIDE.txt') -Force

Write-Output '== write manifest + checksums =='
$manifest = New-PokeNexusManifest -ReleaseRoot $stage -RepoRoot $repo -Version $version
Write-PokeNexusManifestSet -ReleaseRoot $stage -Manifest $manifest
Write-Output "  version        : $($manifest.version)"
Write-Output "  build id       : $($manifest.buildId)"
Write-Output "  fingerprint    : $($manifest.sourceFingerprint)"
Write-Output "  source state   : $($manifest.sourceState)"
Write-Output "  managed files  : $($manifest.managed.fileCount) ($([math]::Round($manifest.managed.bytes/1MB,2)) MB)"
Write-Output "  total files    : $(@($manifest.files).Count)"

$readyPath = Join-Path $stage 'payload\release\BETA_READY.txt'
if (Test-Path -LiteralPath $readyPath) { Remove-Item -LiteralPath $readyPath -Force }

Write-Output '== run release harness (staging) =='
& (Join-Path $PSScriptRoot 'Test-PokeNexusBeta.ps1') -ReleaseRoot $stage -Mode Staging -ExpectedVersion $version
if ($LASTEXITCODE -ne 0) { throw 'staging release harness failed' }

if (-not $SkipUiGate) {
    $id = [System.Security.Principal.WindowsIdentity]::GetCurrent()
    $isAdmin = (New-Object System.Security.Principal.WindowsPrincipal($id)).IsInRole([System.Security.Principal.WindowsBuiltInRole]::Administrator)
    if ($isAdmin) {
        Write-Output 'WARN  UI gate skipped: tools\UiCheck must run in a non-elevated session (PokeNexus relaunches itself otherwise).'
        Write-Output '      Run: pwsh tools\Run-PokeNexusUiGate.ps1'
    } else {
        Write-Output '== run UI gate =='
        & dotnet run --project (Join-Path $repo 'tools\UiCheck') -c Debug
        if ($LASTEXITCODE -ne 0) { throw 'UI gate failed' }
    }
}

"POKENEXUS READY $version $((Get-Date).ToUniversalTime().ToString('o')) source=$($manifest.sourceFingerprint)" |
    Set-Content -LiteralPath $readyPath -Encoding utf8
Write-Output "== READY (automated gates) : $stage =="

if ($PlanOnly) {
    if (-not $Deploy -and [string]::IsNullOrWhiteSpace($Drive)) {
        Write-Output 'No deploy requested. Package staged and verified.'
        exit 0
    }
}

if ($Deploy -or -not [string]::IsNullOrWhiteSpace($Drive)) {
    $usb = Resolve-PokeNexusUsb -Drive $Drive
    Write-Output "== incremental deploy to $($usb.root) [$($usb.label)] =="

    if ($PlanOnly) {
        Invoke-PokeNexusUsbUpdate -PackageRoot $stage -UsbRoot $usb.root -PlanOnly | Out-Null
        exit 0
    }

    $txn = $null
    try {
        $result = Invoke-PokeNexusUsbUpdate -PackageRoot $stage -UsbRoot $usb.root
        $txn = $result.transactionId
        if ($txn) {
            Write-Output "  copied  : $($result.copied) files, $([math]::Round($result.copiedBytes/1MB,2)) MB"
            Write-Output "  skipped : $($result.skipped) files, $([math]::Round($result.skippedBytes/1MB,2)) MB"
            Write-Output "  txn log : $($result.logPath)"
        } else {
            Write-Output '  already up to date (0 bytes copied).'
        }

        Write-Output '== validate deployed USB =='
        & (Join-Path $PSScriptRoot 'Test-PokeNexusBeta.ps1') -ReleaseRoot $usb.root -Mode Usb -ExpectedVersion $version -TestInstaller -TestInstallerGui -StrictPreservation
        if ($LASTEXITCODE -ne 0) { throw 'deployed USB validation failed' }
    } catch {
        if ($txn) {
            Write-Output "!! deployment validation failed; rolling back transaction $txn"
            try { Invoke-PokeNexusUsbRollback -UsbRoot $usb.root -TransactionId $txn | Out-Null }
            catch { Write-Output "!! rollback failed: $($_.Exception.Message)" }
        }
        throw
    }
}

Write-Output '== DONE =='
