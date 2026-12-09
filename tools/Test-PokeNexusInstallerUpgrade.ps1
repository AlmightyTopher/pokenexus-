# Verifies that PokeNexus-Setup.exe recognises an existing installation and
# upgrades it in place without destroying ROMs, saves, emulator config, keys, or
# unknown user files. Runs entirely in %TEMP% against a trimmed payload (no ROM
# library copy) and restores/removes the desktop shortcut it creates.
#
# Usage: pwsh tools\Test-PokeNexusInstallerUpgrade.ps1
[CmdletBinding()]
param(
    [string]$ReleaseRoot = 'I:\',
    [string]$OldPayloadRoot,
    [switch]$KeepFixture
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'PokeNexusRelease.Common.ps1')

$fail = 0
function Check([bool]$cond, [string]$name, [string]$detail = '') {
    $line = if ($cond) { "PASS  $name" } elseif ($detail) { "FAIL  $name - $detail" } else { "FAIL  $name" }
    Write-Output $line
    if (-not $cond) { $script:fail++ }
}

$ReleaseRoot = ConvertTo-PokeNexusRoot -Path $ReleaseRoot
$setup = Join-Path $ReleaseRoot 'PokeNexus-Setup.exe'
Check (Test-Path -LiteralPath $setup) 'installer present'
if (-not (Test-Path -LiteralPath $setup)) { exit 1 }

$base = Join-Path $env:TEMP ('pn-installer-upgrade-' + [guid]::NewGuid().ToString('N'))
$dist = Join-Path $base 'dist'
$distPayload = Join-Path $dist 'payload\PokeNexus'
$dest = Join-Path $base 'install\PokeNexus'
$desktopLnk = Join-Path ([Environment]::GetFolderPath('DesktopDirectory')) 'PokeNexus.lnk'
$lnkBackup = Join-Path $base 'PokeNexus.lnk.bak'

try {
    New-Item -ItemType Directory -Force -Path $distPayload | Out-Null
    Copy-Item -LiteralPath $setup -Destination (Join-Path $dist 'PokeNexus-Setup.exe') -Force
    Write-Output 'Staging trimmed installer payload (release-owned files only)...'
    $n = Copy-PokeNexusManagedTree -Source (Join-Path $ReleaseRoot 'payload\PokeNexus') -Destination $distPayload
    Write-Output "  $n files (ROMs, saves, and emulator portable state intentionally excluded)"

    # Existing installation fixture with user-owned sentinels.
    $sentinels = [ordered]@{
        'data\roms\fixture.gba' = 'ROM-SENTINEL'
        'data\roms\fixture.sav' = 'SAVE-SENTINEL'
        'dependencies\mgba\0.10.5\mGBA-0.10.5-win64\config.ini' = 'EMU-CONFIG-SENTINEL'
        'dependencies\ryujinx\publish\portable\system\prod.keys' = 'KEYS-SENTINEL'
        'user-note.txt' = 'UNKNOWN-SENTINEL'
    }
    New-Item -ItemType Directory -Force -Path $dest | Out-Null
    if (-not [string]::IsNullOrWhiteSpace($OldPayloadRoot) -and (Test-Path -LiteralPath $OldPayloadRoot)) {
        Copy-Item -Path (Join-Path $OldPayloadRoot '*') -Destination $dest -Recurse -Force
        Write-Output "Seeded fixture from a real previous payload: $OldPayloadRoot"
    } else {
        Set-Content -LiteralPath (Join-Path $dest 'PokeNexus.exe') -Value 'OLD-EXE' -NoNewline
        Set-Content -LiteralPath (Join-Path $dest 'PokeNexus.dll') -Value 'OLD-DLL' -NoNewline
    }
    foreach ($rel in $sentinels.Keys) {
        $full = Join-Path $dest $rel
        New-Item -ItemType Directory -Force -Path (Split-Path -Parent $full) | Out-Null
        Set-Content -LiteralPath $full -Value $sentinels[$rel] -NoNewline
    }
    $before = @{}
    foreach ($rel in $sentinels.Keys) { $before[$rel] = Get-PokeNexusSha256 (Join-Path $dest $rel) }

    if (Test-Path -LiteralPath $desktopLnk) { Copy-Item -LiteralPath $desktopLnk -Destination $lnkBackup -Force }

    $out = Join-Path $base 'install.out.txt'
    $err = Join-Path $base 'install.err.txt'
    Write-Output 'Running installer --install against the existing installation...'
    $p = Start-Process -FilePath (Join-Path $dist 'PokeNexus-Setup.exe') -ArgumentList @('--install', $dest) `
        -RedirectStandardOutput $out -RedirectStandardError $err -PassThru -NoNewWindow
    $finished = $p.WaitForExit(900000)
    if (-not $finished) { try { $p.Kill() } catch { } }
    $text = @()
    if (Test-Path -LiteralPath $out) { $text += Get-Content -LiteralPath $out -Raw }
    if (Test-Path -LiteralPath $err) { $text += Get-Content -LiteralPath $err -Raw }
    $log = ($text -join "`n")
    Check $finished 'installer completed within 15 minutes'
    Check ($p.ExitCode -eq 0) "installer exited 0 (got $($p.ExitCode))" $log.Trim()
    Check ($log -match '(?i)Existing PokeNexus v.+found; updating in place') 'installer detected the existing installation'
    if (-not [string]::IsNullOrWhiteSpace($OldPayloadRoot) -and (Test-Path -LiteralPath $OldPayloadRoot)) {
        Check ($log -match '(?i)Existing PokeNexus v0\.3\.0-beta1') 'installer reported the previous version (0.3.0-beta1)'
    }

    $srcExe = Join-Path $distPayload 'PokeNexus.exe'
    $srcDll = Join-Path $distPayload 'PokeNexus.dll'
    Check ((Test-Path -LiteralPath (Join-Path $dest 'PokeNexus.exe')) -and ((Get-PokeNexusSha256 (Join-Path $dest 'PokeNexus.exe')) -eq (Get-PokeNexusSha256 $srcExe))) 'application executable upgraded to the release'
    Check ((Test-Path -LiteralPath (Join-Path $dest 'PokeNexus.dll')) -and ((Get-PokeNexusSha256 (Join-Path $dest 'PokeNexus.dll')) -eq (Get-PokeNexusSha256 $srcDll))) 'application assembly upgraded to the release'
    Check (Test-Path -LiteralPath (Join-Path $dest 'PokeNexus-Setup.exe')) 'installer copied into the installation (repair path)'

    $mutOk = $true
    $mutDetail = @()
    foreach ($rel in $sentinels.Keys) {
        $full = Join-Path $dest $rel
        if (-not (Test-Path -LiteralPath $full)) { $mutOk = $false; $mutDetail += "missing $rel"; continue }
        if ((Get-PokeNexusSha256 $full) -ne $before[$rel]) { $mutOk = $false; $mutDetail += "changed $rel" }
        if ((Get-Content -LiteralPath $full -Raw) -ne $sentinels[$rel]) { $mutOk = $false; $mutDetail += "content $rel" }
    }
    Check $mutOk 'ROM, save, emulator config, keys, and unknown user file preserved' ($mutDetail -join '; ')
}
catch {
    Check $false 'installer upgrade fixture completed' $_.Exception.Message
}
finally {
    if (Test-Path -LiteralPath $lnkBackup) {
        Copy-Item -LiteralPath $lnkBackup -Destination $desktopLnk -Force -ErrorAction SilentlyContinue
    } elseif (Test-Path -LiteralPath $desktopLnk) {
        Remove-Item -LiteralPath $desktopLnk -Force -ErrorAction SilentlyContinue
    }
    if (-not $KeepFixture) { Remove-Item -LiteralPath $base -Recurse -Force -ErrorAction SilentlyContinue }
    else { Write-Output "fixture kept: $base" }
}

Write-Output '----------------------------------------'
if ($fail -eq 0) { Write-Output 'INSTALLER UPGRADE CHECKS PASSED'; exit 0 }
Write-Output ("INSTALLER UPGRADE CHECKS FAILED: {0}" -f $fail)
exit 1
