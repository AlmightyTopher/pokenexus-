# PokeNexus release acceptance harness (deterministic checks only).
#
# Validates a staged release package or a deployed PokeNexus USB:
#   - release manifest + SHA-256 integrity for every release-owned file
#   - installer/guide + offline prerequisites (WebView2, VC++ redist)
#   - emulator payload and portable markers
#   - ROM/save preservation against the recorded deployment state (no ROM hashing)
#   - repeat-update delta is zero (no unnecessary copying)
#
# Human-interactive gameplay/controller checks remain in BETA_TEST_CHECKLIST.md.
#
# Usage:
#   pwsh tools\Test-PokeNexusBeta.ps1 -ReleaseRoot artifacts\release\0.4.0-beta2
#   pwsh tools\Test-PokeNexusBeta.ps1 -Drive I: -ExpectedVersion 0.4.0-beta2
[CmdletBinding()]
param(
    [string]$ReleaseRoot,
    [ValidateSet('Auto','Usb','Staging')][string]$Mode = 'Auto',
    [string]$ExpectedVersion,
    [switch]$TestInstaller,
    [switch]$TestInstallerGui,
    [switch]$StrictPreservation
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'PokeNexusRelease.Common.ps1')

if ([string]::IsNullOrWhiteSpace($ReleaseRoot)) {
    $usb = Resolve-PokeNexusUsb
    $ReleaseRoot = $usb.root
}
$ReleaseRoot = ConvertTo-PokeNexusRoot -Path $ReleaseRoot

$payload = Join-Path $ReleaseRoot 'payload\PokeNexus'
$releaseDir = Join-Path $ReleaseRoot 'payload\release'
if ($Mode -eq 'Auto') {
    $Mode = if (Test-Path -LiteralPath (Join-Path $payload 'data\roms')) { 'Usb' } else { 'Staging' }
}

$fail = 0
$pass = 0
$warn = 0
function Check([bool]$cond, [string]$name, [string]$detail = '') {
    $line = if ($cond) { "PASS  $name" } elseif ($detail) { "FAIL  $name - $detail" } else { "FAIL  $name" }
    Write-Output $line
    if ($cond) { $script:pass++ } else { $script:fail++ }
}
function Warn([string]$name) { Write-Output "WARN  $name"; $script:warn++ }

Write-Output "PokeNexus release check"
Write-Output "  root : $ReleaseRoot"
Write-Output "  mode : $Mode"
Write-Output ""

$manifestPath = Join-Path $releaseDir 'release-manifest.json'
$man = Read-PokeNexusManifest -Path $manifestPath
Check ($null -ne $man) 'release manifest parseable' $(if (Test-Path -LiteralPath $manifestPath) { 'invalid JSON' } else { 'missing' })
if ($null -eq $man) {
    Write-Output '----------------------------------------'
    Write-Output "BETA CHECKS FAILED: $fail"
    exit 1
}

Check ([int]$man.schema -ge 2) "manifest schema is current ($($man.schema))"
Check (-not [string]::IsNullOrWhiteSpace([string]$man.version)) "manifest version present ($($man.version))"
if (-not [string]::IsNullOrWhiteSpace($ExpectedVersion)) {
    Check ([string]$man.version -eq $ExpectedVersion) "manifest version equals expected ($($man.version) / $ExpectedVersion)"
}
Check (-not [string]::IsNullOrWhiteSpace([string]$man.sourceFingerprint)) 'manifest has a source fingerprint'
Check ([int]$man.managed.fileCount -gt 0) 'manifest declares managed files'
Check (@($man.files).Count -gt 0) 'manifest file list is not empty'

$installer = Join-Path $ReleaseRoot 'PokeNexus-Setup.exe'
$guide = Join-Path $ReleaseRoot 'BETA_TESTER_GUIDE.txt'
$validExe = $false
if (Test-Path -LiteralPath $installer) {
    $b = [System.IO.File]::ReadAllBytes($installer)
    $validExe = ($b.Length -gt 2 -and $b[0] -eq 0x4D -and $b[1] -eq 0x5A)
}
Check $validExe 'installer exists and is a valid PE'

# ---- Release-owned file integrity (single pass, reused for the delta check) ---- #
$diffs = New-Object System.Collections.Generic.List[string]
$checked = 0
$checkedBytes = 0L
foreach ($f in @($man.files)) {
    $rel = ([string]$f.path).Replace('\','/')
    if ($rel -match '(^|/)\.\.(/|$)') { $diffs.Add("unsafe path $rel"); continue }
    if ($rel.StartsWith("$($script:PokeNexusPayloadRel)/", [System.StringComparison]::OrdinalIgnoreCase)) {
        $payloadRel = $rel.Substring("$($script:PokeNexusPayloadRel)/".Length)
        if (Test-PokeNexusPreservedPath -RelativePath $payloadRel) {
            $diffs.Add("manifest owns preserved path $rel")
            continue
        }
    }
    $full = Join-Path $ReleaseRoot ($rel -replace '/','\')
    if (-not (Test-Path -LiteralPath $full -PathType Leaf)) { $diffs.Add("missing $rel"); continue }
    $info = Get-Item -LiteralPath $full
    if ($info.Length -ne [int64]$f.size) { $diffs.Add("size $rel"); continue }
    if ((Get-PokeNexusSha256 $full) -ne [string]$f.sha256) { $diffs.Add("hash $rel"); continue }
    $checked++
    $checkedBytes += $info.Length
}
Check ($diffs.Count -eq 0) "release files match the manifest ($checked files, $([math]::Round($checkedBytes/1MB,1)) MB)" (($diffs | Select-Object -First 8) -join '; ')
Check ($diffs.Count -eq 0) 'repeat update needs zero copies (delta is empty)'

# ---- Installer + guide declared identities ---- #
if ($man.installer) {
    $ok = (Test-Path -LiteralPath $installer) -and ((Get-PokeNexusSha256 $installer) -eq [string]$man.installer.sha256)
    Check $ok 'installer hash matches the manifest'
}
if (Test-Path -LiteralPath $guide) {
    $ok = $true
    if ($man.guide) { $ok = ((Get-PokeNexusSha256 $guide) -eq [string]$man.guide.sha256) }
    Check $ok 'tester guide present and matches the manifest'
} else {
    Check $false 'tester guide present'
}

# ---- Offline prerequisites ---- #
$deps = Join-Path $payload 'dependencies'
$wv2 = Join-Path $deps 'webview2\MicrosoftEdgeWebView2RuntimeInstallerX64.exe'
$wv2ok = $false
if (Test-Path -LiteralPath $wv2) {
    $wv2ok = ((Get-Item -LiteralPath $wv2).Length -gt 100MB)
    $sig = Get-AuthenticodeSignature -LiteralPath $wv2
    $wv2ok = $wv2ok -and ($sig.Status -eq 'Valid') -and ($sig.SignerCertificate.Subject -match 'Microsoft')
    if ($man.prerequisites -and $man.prerequisites.webview2) {
        $wv2ok = $wv2ok -and ((Get-PokeNexusSha256 $wv2) -eq [string]$man.prerequisites.webview2.sha256)
    }
}
Check $wv2ok 'WebView2 standalone installer present, signed, and hash-verified'
$vc = Join-Path $deps 'vc_redist\vc_redist.x64.exe'
$vcok = Test-Path -LiteralPath $vc
if ($vcok -and $man.prerequisites -and $man.prerequisites.vcRedist) {
    $vcok = ((Get-PokeNexusSha256 $vc) -eq [string]$man.prerequisites.vcRedist.sha256)
}
Check $vcok 'VC++ redistributable present and hash-verified'

# ---- Emulator payload ---- #
foreach ($d in $script:PokeNexusRequiredDeps) {
    Check (Test-Path -LiteralPath (Join-Path $deps $d)) "dependency dir present: $d"
}
foreach ($e in @(@('mgba','mGBA.exe'), @('melonds','melonDS.exe'), @('azahar','azahar.exe'), @('ryujinx','Ryujinx.exe'))) {
    $found = Get-ChildItem -LiteralPath (Join-Path $deps $e[0]) -Recurse -File -Filter $e[1] -ErrorAction SilentlyContinue | Select-Object -First 1
    Check ($null -ne $found) "emulator exe present: $($e[0])"
}
$mgbaPortable = Get-ChildItem -LiteralPath (Join-Path $deps 'mgba') -Recurse -File -Filter portable.ini -ErrorAction SilentlyContinue | Select-Object -First 1
Check ($null -ne $mgbaPortable) 'mGBA portable marker present'

if ($Mode -eq 'Usb') {
    $azExe = Get-ChildItem -LiteralPath (Join-Path $deps 'azahar') -Recurse -File -Filter azahar.exe -ErrorAction SilentlyContinue | Select-Object -First 1
    Check (($null -ne $azExe) -and (Test-Path -LiteralPath (Join-Path $azExe.DirectoryName 'user'))) 'Azahar portable user data present'
    Check (Test-Path -LiteralPath (Join-Path $deps 'melonds\1.1\melonDS.toml')) 'melonDS portable config present'
    Check (Test-Path -LiteralPath (Join-Path $deps 'ryujinx\publish\portable')) 'Ryujinx portable data present'
}

# ---- UI + DAT ---- #
Check (Test-Path -LiteralPath (Join-Path $payload 'ui\index.html')) 'UI assets present'
$datCount = (Get-ChildItem -LiteralPath (Join-Path $payload 'data\dat') -Filter *.dat -File -ErrorAction SilentlyContinue | Measure-Object).Count
Check ($datCount -ge 5) "DAT files present ($datCount)"

$managedBytes = [int64]$man.managed.bytes
Check ($managedBytes -gt 500MB -and $managedBytes -lt 5GB) "release-owned payload size is sane ($([math]::Round($managedBytes/1MB,1)) MB)"

$onedriveHit = (@($man.files | ForEach-Object { [string]$_.path }) -join "`n") -match '(?i)onedrive'
Check (-not $onedriveHit) 'no release path points into OneDrive'

# ---- User data preservation (USB only; verified from the recorded deployment state) ---- #
if ($Mode -eq 'Usb') {
    $statePath = Join-Path $releaseDir 'deployment-state.json'
    if (Test-Path -LiteralPath $statePath) {
        $state = Get-Content -LiteralPath $statePath -Raw | ConvertFrom-Json
        $now = Get-PokeNexusPreservedInventory -UsbRoot $ReleaseRoot
        $s = $state.preserved
        # ROMs are immutable user content: always strict.
        Check ([int]$now.roms.fileCount -eq [int]$s.roms.fileCount) "ROM count unchanged ($($now.roms.fileCount) / $($s.roms.fileCount))"
        Check ([int64]$now.roms.bytes -eq [int64]$s.roms.bytes) "ROM byte total unchanged ($($now.roms.bytes) / $($s.roms.bytes))"

        # Emulator state, the WebView2 profile, and saves legitimately change when
        # the app runs. Immediately after deployment they must match exactly; on
        # later runs only presence is required unless -StrictPreservation is set.
        if ($StrictPreservation) {
            Check ([int]$now.azaharUser.fileCount -eq [int]$s.azaharUser.fileCount -and [int64]$now.azaharUser.bytes -eq [int64]$s.azaharUser.bytes) 'Azahar user data unchanged'
            Check ([int]$now.ryujinxPortable.fileCount -eq [int]$s.ryujinxPortable.fileCount -and [int64]$now.ryujinxPortable.bytes -eq [int64]$s.ryujinxPortable.bytes) 'Ryujinx portable data unchanged'
            Check ([int]$now.webView2Profile.fileCount -eq [int]$s.webView2Profile.fileCount -and [int64]$now.webView2Profile.bytes -eq [int64]$s.webView2Profile.bytes) 'WebView2 profile unchanged'
        } else {
            Check ($now.azaharUser.exists) 'Azahar user data still present'
            Check ($now.ryujinxPortable.exists) 'Ryujinx portable data still present'
            Check ($now.webView2Profile.exists) 'WebView2 profile still present'
        }

        $savedOk = $true
        $savedCount = 0
        foreach ($prop in $s.saveHashes.PSObject.Properties) {
            $savedCount++
            $rel = [string]$prop.Name
            $full = Join-Path $payload ($rel -replace '/','\')
            if (-not (Test-Path -LiteralPath $full -PathType Leaf)) { $savedOk = $false; continue }
            if ($StrictPreservation -and (Get-PokeNexusSha256 $full) -ne [string]$prop.Value) { $savedOk = $false }
        }
        Check $savedOk $(if ($StrictPreservation) { "save files byte-identical ($savedCount checked)" } else { "recorded save files still present ($savedCount checked)" })
    } else {
        Warn 'no deployment-state.json on this USB (preservation cannot be re-verified here)'
    }
}

# ---- Root layout: required items must exist; unknown items are preserved, not errors ---- #
$allowedRoot = @('PokeNexus-Setup.exe','BETA_TESTER_GUIDE.txt','payload','logs')
$rootItems = @(Get-ChildItem -LiteralPath $ReleaseRoot -Force -ErrorAction SilentlyContinue | Where-Object { $_.Name -notin @('System Volume Information','$RECYCLE.BIN') })
foreach ($required in @('PokeNexus-Setup.exe','BETA_TESTER_GUIDE.txt','payload')) {
    Check ([bool]($rootItems | Where-Object { $_.Name -eq $required })) "release root has $required"
}
$unexpected = @($rootItems | Where-Object { $_.Name -notin $allowedRoot } | ForEach-Object { $_.Name })
if ($unexpected.Count -gt 0) { Warn "release root contains preserved unknown item(s), left untouched: $($unexpected -join ', ')" }

# ---- Optional: prove the installer binary actually runs ---- #
$isAdmin = $false
try {
    $id = [System.Security.Principal.WindowsIdentity]::GetCurrent()
    $isAdmin = (New-Object System.Security.Principal.WindowsPrincipal($id)).IsInRole([System.Security.Principal.WindowsBuiltInRole]::Administrator)
} catch { }

if ($TestInstaller) {
    if (-not $isAdmin) {
        Warn 'installer execution check skipped (requires an elevated or consenting shell)'
    } elseif (-not (Test-Path -LiteralPath $installer)) {
        Check $false 'installer execution check (installer missing)'
    } else {
        $tmpDest = Join-Path $env:TEMP ('pn-plan-' + [guid]::NewGuid().ToString('N'))
        New-Item -ItemType Directory -Force -Path $tmpDest | Out-Null
        $out = Join-Path $env:TEMP ('pn-plan-' + [guid]::NewGuid().ToString('N') + '.out.txt')
        $err = Join-Path $env:TEMP ('pn-plan-' + [guid]::NewGuid().ToString('N') + '.err.txt')
        $p = Start-Process -FilePath $installer -ArgumentList @('--plan', $tmpDest) -RedirectStandardOutput $out -RedirectStandardError $err -PassThru -NoNewWindow
        $finished = $p.WaitForExit(60000)
        if (-not $finished) { try { $p.Kill() } catch { } }
        $text = @()
        if (Test-Path -LiteralPath $out) { $text += Get-Content -LiteralPath $out -Raw }
        if (Test-Path -LiteralPath $err) { $text += Get-Content -LiteralPath $err -Raw }
        $joined = ($text -join "`n")
        Check ($finished -and $p.ExitCode -eq 0 -and $joined -match 'Install mode') 'installer CLI runs and reports its install plan'
        Remove-Item -LiteralPath $tmpDest -Recurse -Force -ErrorAction SilentlyContinue
        Remove-Item -LiteralPath $out,$err -Force -ErrorAction SilentlyContinue
    }
}

if ($TestInstallerGui) {
    if (-not $isAdmin) {
        Warn 'installer GUI check skipped (requires an elevated or consenting shell)'
    } elseif (-not (Test-Path -LiteralPath $installer)) {
        Check $false 'installer GUI opens (installer missing)'
    } else {
        $p = Start-Process -FilePath $installer -PassThru
        $opened = $false
        $deadline = (Get-Date).AddSeconds(30)
        while ((Get-Date) -lt $deadline) {
            Start-Sleep -Milliseconds 500
            try {
                $p.Refresh()
                if ($p.HasExited) { break }
                if ($p.MainWindowHandle -ne [IntPtr]::Zero) { $opened = $true; break }
            } catch { break }
        }
        if ($opened) {
            $title = $p.MainWindowTitle
            Check $true "installer GUI opened (window: '$title')"
        } else {
            Check $false 'installer GUI opened (no window observed within 30 s)'
        }
        try { if (-not $p.HasExited) { $p.Kill() } } catch { }
        Start-Sleep -Seconds 1
    }
}

Write-Output '----------------------------------------'
Write-Output ("checks: {0} passed, {1} failed, {2} warning(s)" -f $pass, $fail, $warn)
if ($fail -eq 0) { Write-Output 'ALL BETA CHECKS PASSED'; exit 0 }
Write-Output ("BETA CHECKS FAILED: {0}" -f $fail)
exit 1
