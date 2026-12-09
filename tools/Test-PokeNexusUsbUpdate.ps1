# Safe, disposable test fixture for tools\Update-PokeNexusUsb.ps1.
# Proves delta copy, no-op repeats, preserved-data safety, automatic rollback,
# manual rollback, and resume after an abrupt interruption. Never touches a real USB.
[CmdletBinding()]
param([switch]$KeepFixture)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'PokeNexusRelease.Common.ps1')

$failures = New-Object System.Collections.Generic.List[string]
function Check([bool]$cond, [string]$name, [string]$detail = '') {
    $line = if ($cond) { "PASS  $name" } else { "FAIL  $name$(if ($detail) { " - $detail" })" }
    Write-Output $line
    if (-not $cond) { $failures.Add($name) }
}
function AssertEqual($actual, $expected, [string]$name) {
    Check ($actual -eq $expected) $name "expected '$expected', got '$actual'"
}
function HashMap([string]$root) {
    $map = [ordered]@{}
    Get-ChildItem -LiteralPath $root -Recurse -File -Force | ForEach-Object {
        $rel = Get-PokeNexusRelativePath -Base $root -Full $_.FullName
        $map[$rel] = Get-PokeNexusSha256 $_.FullName
    }
    return $map
}
function SnapshotPreserved([string]$usb) {
    $p = Get-PokeNexusPreservedInventory -UsbRoot $usb
    return [ordered]@{
        roms = "$($p.roms.fileCount)/$($p.roms.bytes)"
        azahar = "$($p.azaharUser.fileCount)/$($p.azaharUser.bytes)"
        ryujinx = "$($p.ryujinxPortable.fileCount)/$($p.ryujinxPortable.bytes)"
        webview = "$($p.webView2Profile.fileCount)/$($p.webView2Profile.bytes)"
        saves = (@($p.saveHashes.Keys | Sort-Object) -join '|')
        saveHashes = ($p.saveHashes | ConvertTo-Json -Compress)
    }
}
function New-FixtureRelease([string]$root, [string]$version, [string]$variant) {
    if (Test-Path -LiteralPath $root) { Remove-Item -LiteralPath $root -Recurse -Force }
    $payload = Join-Path $root 'payload\PokeNexus'
    $dirs = @(
        $payload,
        (Join-Path $payload 'ui'),
        (Join-Path $payload 'data\dat'),
        (Join-Path $payload 'dependencies\mgba\0.10.5\mGBA-0.10.5-win64'),
        (Join-Path $root 'payload\release')
    )
    foreach ($d in $dirs) { New-Item -ItemType Directory -Force -Path $d | Out-Null }

    Set-Content -LiteralPath (Join-Path $payload 'PokeNexus.exe') -Value "app-$variant" -NoNewline
    Set-Content -LiteralPath (Join-Path $payload 'ui\index.html') -Value "ui-$variant" -NoNewline
    Set-Content -LiteralPath (Join-Path $payload 'data\dat\test.dat') -Value 'dat-stable' -NoNewline
    Set-Content -LiteralPath (Join-Path $payload 'dependencies\mgba\0.10.5\mGBA-0.10.5-win64\mGBA.exe') -Value 'mgba-stable' -NoNewline
    Set-Content -LiteralPath (Join-Path $payload 'dependencies\mgba\0.10.5\mGBA-0.10.5-win64\portable.ini') -Value '' -NoNewline
    Set-Content -LiteralPath (Join-Path $root 'PokeNexus-Setup.exe') -Value "setup-$variant" -NoNewline
    Set-Content -LiteralPath (Join-Path $root 'BETA_TESTER_GUIDE.txt') -Value "guide-$variant" -NoNewline
    if ($variant -eq 'v1') {
        Set-Content -LiteralPath (Join-Path $payload 'ui\obsolete.txt') -Value 'obsolete-asset' -NoNewline
    } else {
        Set-Content -LiteralPath (Join-Path $payload 'ui\new-asset.txt') -Value 'new-asset' -NoNewline
    }

    $files = New-Object System.Collections.Generic.List[object]
    foreach ($p in @((Join-Path $root 'PokeNexus-Setup.exe'), (Join-Path $root 'BETA_TESTER_GUIDE.txt'))) {
        $files.Add([ordered]@{ path=(Get-PokeNexusRelativePath -Base $root -Full $p); sha256=(Get-PokeNexusSha256 $p); size=(Get-Item -LiteralPath $p).Length })
    }
    foreach ($f in (Get-PokeNexusManagedFiles -PayloadRoot $payload)) {
        $files.Add([ordered]@{ path="payload/PokeNexus/$($f.rel)"; sha256=(Get-PokeNexusSha256 $f.full); size=$f.size })
    }
    $sorted = @($files | Sort-Object { $_.path })
    $fp = Get-PokeNexusStringSha256 -Text (($sorted | ForEach-Object { "$($_.path)=$($_.sha256)" }) -join "`n")
    $manifest = [ordered]@{ schema=2; project='PokeNexus'; version=$version; sourceFingerprint=$fp; files=$sorted }
    Write-PokeNexusJson -Path (Join-Path $root 'payload\release\release-manifest.json') -Object $manifest
    $sums = @($sorted | ForEach-Object { "$($_.sha256)  $($_.path)" }) -join "`r`n"
    [System.IO.File]::WriteAllText((Join-Path $root 'payload\release\SHA256SUMS.txt'), $sums + "`r`n")
}
function New-FixtureUsb([string]$root, [string]$oldPackage) {
    if (Test-Path -LiteralPath $root) { Remove-Item -LiteralPath $root -Recurse -Force }
    New-Item -ItemType Directory -Force -Path $root | Out-Null
    Copy-Item -Path (Join-Path $oldPackage '*') -Destination $root -Recurse -Force
    $payload = Join-Path $root 'payload\PokeNexus'
    $preserved = @(
        @{ rel='data\roms\gba\game.gba'; text='ROM-DATA' },
        @{ rel='data\roms\gba\game.sav'; text='SAVE-DATA' },
        @{ rel='dependencies\mgba\0.10.5\mGBA-0.10.5-win64\config.ini'; text='USER-CONFIG' },
        @{ rel='dependencies\azahar\2126.0\azahar-windows-msvc-2126.0\user\save.bin'; text='AZAHAR-USER' },
        @{ rel='dependencies\ryujinx\publish\portable\system\prod.keys'; text='RYUJINX-KEYS' },
        @{ rel='PokeNexus.exe.WebView2\EBWebView\cache.bin'; text='WEBVIEW2-PROFILE' }
    )
    foreach ($p in $preserved) {
        $full = Join-Path $payload $p.rel
        New-Item -ItemType Directory -Force -Path (Split-Path -Parent $full) | Out-Null
        Set-Content -LiteralPath $full -Value $p.text -NoNewline
    }
    New-Item -ItemType Directory -Force -Path (Join-Path $root 'logs') | Out-Null
    Set-Content -LiteralPath (Join-Path $root 'logs\old.log') -Value 'OLD-LOG' -NoNewline
    Set-Content -LiteralPath (Join-Path $root 'random-unknown.txt') -Value 'UNKNOWN' -NoNewline
}

$base = Join-Path $env:TEMP ('pn-usb-fixture-' + [guid]::NewGuid().ToString('N'))
$oldPkg = Join-Path $base 'pkg-v1'
$newPkg = Join-Path $base 'pkg-v2'
$usb = Join-Path $base 'usb'
$common = Join-Path $PSScriptRoot 'PokeNexusRelease.Common.ps1'

try {
    New-Item -ItemType Directory -Force -Path $base | Out-Null
    New-FixtureRelease -root $oldPkg -version '0.0.1' -variant 'v1'
    New-FixtureRelease -root $newPkg -version '0.0.2' -variant 'v2'

    # ---------- delta copy + preserved safety ----------
    New-FixtureUsb -root $usb -oldPackage $oldPkg
    $preservedBefore = SnapshotPreserved $usb
    $v1Hashes = HashMap $usb
    $plan = Invoke-PokeNexusUsbUpdate -PackageRoot $newPkg -UsbRoot $usb -PlanOnly -AllowNonPokeNexusVolume
    AssertEqual $plan.copyCount 5 'plan: 5 changed/new files to copy'
    AssertEqual $plan.skipCount 3 'plan: 3 unchanged files skipped'

    $r1 = Invoke-PokeNexusUsbUpdate -PackageRoot $newPkg -UsbRoot $usb -AllowNonPokeNexusVolume
    AssertEqual $r1.toVersion '0.0.2' 'update: target version'
    AssertEqual $r1.copied 5 'update: 5 files copied'
    AssertEqual $r1.skipped 3 'update: 3 files skipped'

    $pkg2 = Read-PokeNexusManifest -Path (Join-Path $newPkg 'payload\release\release-manifest.json')
    $bad = @()
    foreach ($f in @($pkg2.files)) {
        $dest = Join-Path $usb ($f.path -replace '/','\')
        if (-not (Test-Path -LiteralPath $dest)) { $bad += "missing $($f.path)"; continue }
        if ((Get-PokeNexusSha256 $dest) -ne $f.sha256) { $bad += "hash $($f.path)" }
    }
    Check ($bad.Count -eq 0) 'update: every release file verifies' ($bad -join '; ')
    Check (Test-Path -LiteralPath (Join-Path $usb 'payload\PokeNexus\ui\obsolete.txt')) 'update: orphaned release file is not deleted'
    AssertEqual (Get-Content -LiteralPath (Join-Path $usb 'random-unknown.txt') -Raw) 'UNKNOWN' 'update: unknown root file untouched'
    AssertEqual (Get-Content -LiteralPath (Join-Path $usb 'logs\old.log') -Raw) 'OLD-LOG' 'update: existing logs untouched'
    $preservedAfter = SnapshotPreserved $usb
    AssertEqual ($preservedAfter | ConvertTo-Json -Compress) ($preservedBefore | ConvertTo-Json -Compress) 'update: preserved ROM/save/emulator/WebView2 data unchanged'
    Check (Test-Path -LiteralPath (Join-Path $usb "logs\update-$($r1.transactionId).log")) 'update: transaction log written'
    Check (Test-Path -LiteralPath (Join-Path $usb 'payload\release\BETA_READY.txt')) 'update: readiness marker written'
    AssertEqual ((Get-Content -LiteralPath (Join-Path $usb 'payload\release\BETA_READY.txt') -Raw).Contains('0.0.2')) $true 'update: readiness marker names the new version'
    $history = @(Get-Content -LiteralPath (Join-Path $usb 'payload\release\update-history.json') -Raw | ConvertFrom-Json)
    AssertEqual $history.Count 1 'update: history has one entry'
    $state = Get-Content -LiteralPath (Join-Path $usb 'payload\release\deployment-state.json') -Raw | ConvertFrom-Json
    AssertEqual $state.version '0.0.2' 'update: deployment state names the new version'

    # ---------- repeat is a true no-op ----------
    $r2 = Invoke-PokeNexusUsbUpdate -PackageRoot $newPkg -UsbRoot $usb -AllowNonPokeNexusVolume
    AssertEqual $r2.copied 0 'repeat: zero files copied'
    AssertEqual $r2.skipped 8 'repeat: all release files skipped'

    # ---------- injected failure -> automatic rollback ----------
    New-FixtureUsb -root $usb -oldPackage $oldPkg
    $preservedBefore = SnapshotPreserved $usb
    $threw = $false
    try { Invoke-PokeNexusUsbUpdate -PackageRoot $newPkg -UsbRoot $usb -AllowNonPokeNexusVolume -FailAfter 2 | Out-Null }
    catch { $threw = $true }
    Check $threw 'failure: injected failure surfaced'
    $now = HashMap $usb
    $diff = @()
    foreach ($k in $v1Hashes.Keys) { if ($now[$k] -ne $v1Hashes[$k]) { $diff += $k } }
    Check ($diff.Count -eq 0) 'failure: automatic rollback restored every original file' ($diff -join ', ')
    AssertEqual ((SnapshotPreserved $usb) | ConvertTo-Json -Compress) ($preservedBefore | ConvertTo-Json -Compress) 'failure: preserved data unchanged after rollback'
    $j = Get-Content -LiteralPath (Join-Path $usb 'payload\release\.update\journal.json') -Raw | ConvertFrom-Json
    AssertEqual $j.status 'rolled-back' 'failure: journal records the rollback'

    # ---------- manual rollback of a successful update ----------
    New-FixtureUsb -root $usb -oldPackage $oldPkg
    $preservedBefore = SnapshotPreserved $usb
    $r3 = Invoke-PokeNexusUsbUpdate -PackageRoot $newPkg -UsbRoot $usb -AllowNonPokeNexusVolume
    $rb = Invoke-PokeNexusUsbRollback -UsbRoot $usb -TransactionId 'last'
    AssertEqual $rb.transactionId $r3.transactionId 'rollback: targets the latest transaction'
    $now = HashMap $usb
    $diff = @()
    foreach ($k in $v1Hashes.Keys) { if ($now[$k] -ne $v1Hashes[$k]) { $diff += $k } }
    Check ($diff.Count -eq 0) 'rollback: original files restored' ($diff -join ', ')
    $m = Read-PokeNexusManifest -Path (Join-Path $usb 'payload\release\release-manifest.json')
    AssertEqual $m.version '0.0.1' 'rollback: release manifest restored'
    AssertEqual ((SnapshotPreserved $usb) | ConvertTo-Json -Compress) ($preservedBefore | ConvertTo-Json -Compress) 'rollback: preserved data unchanged'

    # ---------- abrupt crash -> resume ----------
    New-FixtureUsb -root $usb -oldPackage $oldPkg
    $preservedBefore = SnapshotPreserved $usb
    $cmd = ". '$common'; Invoke-PokeNexusUsbUpdate -PackageRoot '$newPkg' -UsbRoot '$usb' -CrashAfter 2 -AllowNonPokeNexusVolume | Out-Null"
    & pwsh -NoProfile -Command $cmd | Out-Null
    AssertEqual $LASTEXITCODE 70 'resume: child process stopped abruptly'
    $j = Get-Content -LiteralPath (Join-Path $usb 'payload\release\.update\journal.json') -Raw | ConvertFrom-Json
    AssertEqual $j.status 'applying' 'resume: unfinished journal remains'
    $r4 = Invoke-PokeNexusUsbUpdate -PackageRoot $newPkg -UsbRoot $usb -AllowNonPokeNexusVolume -Resume
    AssertEqual $r4.toVersion '0.0.2' 'resume: update completed'
    $bad = @()
    foreach ($f in @($pkg2.files)) {
        $dest = Join-Path $usb ($f.path -replace '/','\')
        if (-not (Test-Path -LiteralPath $dest)) { $bad += "missing $($f.path)"; continue }
        if ((Get-PokeNexusSha256 $dest) -ne $f.sha256) { $bad += "hash $($f.path)" }
    }
    Check ($bad.Count -eq 0) 'resume: every release file verifies' ($bad -join '; ')
    AssertEqual ((SnapshotPreserved $usb) | ConvertTo-Json -Compress) ($preservedBefore | ConvertTo-Json -Compress) 'resume: preserved data unchanged'
    Check (-not (Test-Path -LiteralPath (Join-Path $usb 'payload\release\.update\journal.json'))) 'resume: completed journal archived'
    Check (-not (Test-Path -LiteralPath (Join-Path $usb 'payload\release\.update\lock.json'))) 'resume: stale lock cleared'
}
catch {
    Check $false 'fixture harness completed' $_.Exception.Message
}
finally {
    if (-not $KeepFixture) { Remove-Item -LiteralPath $base -Recurse -Force -ErrorAction SilentlyContinue }
    else { Write-Output "fixture kept: $base" }
}

Write-Output '----------------------------------------'
if ($failures.Count -eq 0) { Write-Output 'ALL UPDATE FIXTURE CHECKS PASSED'; exit 0 }
Write-Output ("UPDATE FIXTURE CHECKS FAILED: {0}" -f $failures.Count)
exit 1
