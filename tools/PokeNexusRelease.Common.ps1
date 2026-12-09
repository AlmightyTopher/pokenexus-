# PokeNexus release + USB update engine (shared by build, update, and test scripts).
# Dot-source this file; it defines functions only and performs no work on load.

$script:PokeNexusProject      = 'PokeNexus'
$script:PokeNexusUsbLabel     = 'POKENEXUS'
$script:PokeNexusPayloadRel   = 'payload/PokeNexus'
$script:PokeNexusReleaseRel   = 'payload/release'
$script:PokeNexusUpdateRel    = 'payload/release/.update'
$script:PokeNexusRequiredDeps = @('mgba','melonds','azahar','ryujinx','7zr','webview2','vc_redist')

function Get-PokeNexusRepoRoot {
    param([string]$Start = $PSScriptRoot)
    return (Split-Path -Parent $Start)
}

# Canonicalizes a path without breaking volume roots ("I:" -> "I:\").
function ConvertTo-PokeNexusRoot {
    param([Parameter(Mandatory)][string]$Path)
    if ($Path -match '^[A-Za-z]:$') { $Path = "$Path\" }
    $p = [System.IO.Path]::GetFullPath($Path)
    if ($p -match '^[A-Za-z]:\\$') { return $p }
    return $p.TrimEnd('\','/')
}

function Get-PokeNexusSha256 {
    param([Parameter(Mandatory)][string]$Path)
    $fs = [System.IO.File]::Open($Path, [System.IO.FileMode]::Open, [System.IO.FileAccess]::Read, [System.IO.FileShare]::ReadWrite)
    try { return [Convert]::ToHexString([System.Security.Cryptography.SHA256]::HashData($fs)).ToLowerInvariant() }
    finally { $fs.Dispose() }
}

function Get-PokeNexusStringSha256 {
    param([Parameter(Mandatory)][AllowEmptyString()][string]$Text)
    return [Convert]::ToHexString([System.Security.Cryptography.SHA256]::HashData([System.Text.Encoding]::UTF8.GetBytes($Text))).ToLowerInvariant()
}

function Get-PokeNexusVersion {
    param([Parameter(Mandatory)][string]$RepoRoot)
    $csproj = Join-Path $RepoRoot 'src\PokeNexus.App\PokeNexus.App.csproj'
    if (-not (Test-Path -LiteralPath $csproj)) { throw "App project not found: $csproj" }
    $text = [System.IO.File]::ReadAllText($csproj)
    $m = [regex]::Match($text, '<Version>\s*([^<]+?)\s*</Version>')
    if (-not $m.Success) { throw "No <Version> in $csproj" }
    return $m.Groups[1].Value
}

function Get-PokeNexusGitState {
    param([Parameter(Mandatory)][string]$RepoRoot)
    $head = $null
    $dirty = $true
    try {
        $head = (& git -C $RepoRoot rev-parse HEAD 2>$null | Select-Object -First 1)
        $status = @(& git -C $RepoRoot status --porcelain 2>$null)
        $dirty = ($status | Where-Object { -not [string]::IsNullOrWhiteSpace($_) }).Count -gt 0
    } catch {
        $dirty = $true
    }
    return [pscustomobject][ordered]@{
        commit = $(if ($dirty -or [string]::IsNullOrWhiteSpace($head)) { $null } else { $head.Trim() })
        dirty  = $dirty
    }
}

function Get-PokeNexusRelativePath {
    param([Parameter(Mandatory)][string]$Base, [Parameter(Mandatory)][string]$Full)
    $b = [System.IO.Path]::GetFullPath($Base).TrimEnd('\','/')
    $f = [System.IO.Path]::GetFullPath($Full)
    if (-not $f.StartsWith($b, [System.StringComparison]::OrdinalIgnoreCase)) {
        throw "Path '$f' is not under '$b'"
    }
    return $f.Substring($b.Length).TrimStart('\','/').Replace('\','/')
}

# Paths (relative to payload/PokeNexus) that belong to the user or to emulator
# runtime state. These are never hashed into the release, never copied, never
# replaced, and never removed by the updater.
function Test-PokeNexusPreservedPath {
    param([Parameter(Mandatory)][string]$RelativePath)
    $rel = $RelativePath.Replace('\','/').TrimStart('/')
    if ($rel -match '(?i)^data/roms(/|$)') { return $true }
    if ($rel -match '(?i)(^|/)PokeNexus\.exe\.WebView2(/|$)') { return $true }
    if ($rel -match '(?i)^dependencies/azahar/(?:[^/]+/)+user(/|$)') { return $true }
    if ($rel -match '(?i)^dependencies/ryujinx/portable(/|$)') { return $true }
    if ($rel -match '(?i)^dependencies/ryujinx/publish/portable(/|$)') { return $true }
    if ($rel -match '(?i)^dependencies/ryujinx/publish/Logs(/|$)') { return $true }
    if ($rel -match '(?i)^dependencies/mgba/.*/(config\.ini|qt\.ini|nointro\.(dat|sqlite3)|saves|cheats|palettes|screenshots)(/|$)') { return $true }
    if ($rel -match '(?i)\.(log|dmp)$') { return $true }
    if ($rel -match '(?i)^dependencies/melonds/.*/(melonDS\.toml|rtc\.bin|wfcsettings\.bin|saves|savestates|firmware)(/|$)') { return $true }
    if ($rel -match '(?i)^logs(/|$)') { return $true }
    if ($rel -match '(?i)\.(sav|srm|dsv|state|ss[0-9])$') { return $true }
    return $false
}

function Get-PokeNexusManagedFiles {
    param([Parameter(Mandatory)][string]$PayloadRoot, [string]$RelativePrefix = '')
    if (-not (Test-Path -LiteralPath $PayloadRoot)) { return @() }
    $out = New-Object System.Collections.Generic.List[object]
    foreach ($f in (Get-ChildItem -LiteralPath $PayloadRoot -Recurse -File -Force -ErrorAction Stop)) {
        $rel = Get-PokeNexusRelativePath -Base $PayloadRoot -Full $f.FullName
        $testRel = if ($RelativePrefix) { "$($RelativePrefix.TrimEnd('/'))/$rel" } else { $rel }
        if (Test-PokeNexusPreservedPath -RelativePath $testRel) { continue }
        $out.Add([pscustomobject]@{
            full = $f.FullName
            rel  = $rel
            size = $f.Length
        })
    }
    return @($out | Sort-Object rel)
}

function Copy-PokeNexusManagedTree {
    param([Parameter(Mandatory)][string]$Source, [Parameter(Mandatory)][string]$Destination, [string]$RelativePrefix = '')
    $count = 0
    foreach ($item in (Get-PokeNexusManagedFiles -PayloadRoot $Source -RelativePrefix $RelativePrefix)) {
        $dest = Join-Path $Destination ($item.rel -replace '/','\')
        $dir = Split-Path -Parent $dest
        if ($dir) { New-Item -ItemType Directory -Force -Path $dir | Out-Null }
        Copy-Item -LiteralPath $item.full -Destination $dest -Force
        $count++
    }
    return $count
}

function Get-PokeNexusDependencyVersions {
    param([Parameter(Mandatory)][string]$RepoRoot)
    $deps = Join-Path $RepoRoot 'dependencies'
    $one = {
        param($name)
        $d = Join-Path $deps $name
        if (-not (Test-Path -LiteralPath $d)) { return 'missing' }
        $sub = Get-ChildItem -LiteralPath $d -Directory -ErrorAction SilentlyContinue | Select-Object -First 1
        if ($null -eq $sub) { return 'unknown' }
        return $sub.Name
    }
    $ryuExe = Join-Path $deps 'ryujinx\publish\Ryujinx.exe'
    $ryuVer = if (Test-Path -LiteralPath $ryuExe) { (Get-Item -LiteralPath $ryuExe).VersionInfo.FileVersion } else { 'missing' }
    return @(
        [ordered]@{ name='mGBA';    version=(& $one 'mgba') }
        [ordered]@{ name='melonDS'; version=(& $one 'melonds') }
        [ordered]@{ name='Azahar';  version=(& $one 'azahar') }
        [ordered]@{ name='Ryujinx'; version=$ryuVer }
    )
}

function New-PokeNexusManifest {
    param(
        [Parameter(Mandatory)][string]$ReleaseRoot,
        [Parameter(Mandatory)][string]$RepoRoot,
        [Parameter(Mandatory)][string]$Version
    )
    $ReleaseRoot = [System.IO.Path]::GetFullPath($ReleaseRoot).TrimEnd('\','/')
    $payloadRoot = Join-Path $ReleaseRoot 'payload\PokeNexus'
    $installer   = Join-Path $ReleaseRoot 'PokeNexus-Setup.exe'
    $guide       = Join-Path $ReleaseRoot 'BETA_TESTER_GUIDE.txt'
    foreach ($p in @($installer, $guide)) {
        if (-not (Test-Path -LiteralPath $p -PathType Leaf)) { throw "Release file missing: $p" }
    }
    if (-not (Test-Path -LiteralPath $payloadRoot -PathType Container)) { throw "Payload missing: $payloadRoot" }

    $files = New-Object System.Collections.Generic.List[object]
    foreach ($p in @($installer, $guide)) {
        $rel = Get-PokeNexusRelativePath -Base $ReleaseRoot -Full $p
        $files.Add([ordered]@{ path=$rel; sha256=(Get-PokeNexusSha256 $p); size=(Get-Item -LiteralPath $p).Length })
    }
    $managedBytes = 0L
    $managed = Get-PokeNexusManagedFiles -PayloadRoot $payloadRoot
    foreach ($f in $managed) {
        $rel = "$script:PokeNexusPayloadRel/$($f.rel)"
        $files.Add([ordered]@{ path=$rel; sha256=(Get-PokeNexusSha256 $f.full); size=$f.size })
        $managedBytes += $f.size
    }

    $sorted = @($files | Sort-Object { $_.path })
    $fingerprint = Get-PokeNexusStringSha256 -Text (($sorted | ForEach-Object { "$($_.path)=$($_.sha256)" }) -join "`n")
    $utc = (Get-Date).ToUniversalTime()
    $git = Get-PokeNexusGitState -RepoRoot $RepoRoot

    $wv2 = Join-Path $payloadRoot 'dependencies\webview2\MicrosoftEdgeWebView2RuntimeInstallerX64.exe'
    $vc  = Join-Path $payloadRoot 'dependencies\vc_redist\vc_redist.x64.exe'
    foreach ($p in @($wv2, $vc)) {
        if (-not (Test-Path -LiteralPath $p -PathType Leaf)) { throw "Prerequisite missing: $p" }
    }
    if ((Get-Item -LiteralPath $wv2).Length -lt 100MB) { throw 'WebView2 standalone installer is missing or too small' }
    $sig = Get-AuthenticodeSignature -LiteralPath $wv2
    if ($sig.Status -ne 'Valid' -or $sig.SignerCertificate.Subject -notmatch 'Microsoft') {
        throw 'WebView2 installer is not Microsoft-signed'
    }

    return [ordered]@{
        schema          = 2
        project         = $script:PokeNexusProject
        version         = $Version
        channel         = $(if ($Version -match '(?i)beta') { 'beta' } else { 'stable' })
        buildUtc        = $utc.ToString('o')
        buildId         = "$Version+$($utc.ToString('yyyyMMddTHHmmssZ'))"
        sourceFingerprint = $fingerprint
        sourceState     = $(if ($git.dirty) { 'dirty' } else { 'clean' })
        commit          = $git.commit
        installer       = [ordered]@{
            path=$installer.Substring($ReleaseRoot.Length).TrimStart('\','/').Replace('\','/')
            sha256=(Get-PokeNexusSha256 $installer)
            size=(Get-Item -LiteralPath $installer).Length
        }
        prerequisites   = [ordered]@{
            webview2 = [ordered]@{
                file='MicrosoftEdgeWebView2RuntimeInstallerX64.exe'
                sha256=(Get-PokeNexusSha256 $wv2)
                size=(Get-Item -LiteralPath $wv2).Length
                signedBy=$sig.SignerCertificate.Subject
            }
            vcRedist = [ordered]@{
                file='vc_redist.x64.exe'
                sha256=(Get-PokeNexusSha256 $vc)
                size=(Get-Item -LiteralPath $vc).Length
            }
        }
        emulators       = Get-PokeNexusDependencyVersions -RepoRoot $RepoRoot
        managed         = [ordered]@{ root=$script:PokeNexusPayloadRel; fileCount=$managed.Count; bytes=$managedBytes }
        files           = $sorted
    }
}

function Write-PokeNexusJson {
    param([Parameter(Mandatory)][string]$Path, [Parameter(Mandatory)]$Object, [int]$Depth = 12)
    $dir = Split-Path -Parent $Path
    if ($dir) { New-Item -ItemType Directory -Force -Path $dir | Out-Null }
    $tmp = "$Path.tmp-$([guid]::NewGuid().ToString('N'))"
    [System.IO.File]::WriteAllText($tmp, ($Object | ConvertTo-Json -Depth $Depth), [System.Text.UTF8Encoding]::new($false))
    Move-Item -LiteralPath $tmp -Destination $Path -Force
}

function Write-PokeNexusManifestSet {
    param([Parameter(Mandatory)][string]$ReleaseRoot, [Parameter(Mandatory)]$Manifest)
    $dir = Join-Path $ReleaseRoot $script:PokeNexusReleaseRel
    New-Item -ItemType Directory -Force -Path $dir | Out-Null
    $manifestText = $Manifest | ConvertTo-Json -Depth 12
    [System.IO.File]::WriteAllText((Join-Path $dir 'release-manifest.json'), $manifestText, [System.Text.UTF8Encoding]::new($false))
    $sumLines = @($Manifest.files | Sort-Object { $_.path } | ForEach-Object { "$($_.sha256)  $($_.path)" })
    [System.IO.File]::WriteAllText((Join-Path $dir 'SHA256SUMS.txt'), ($sumLines -join "`r`n") + "`r`n", [System.Text.UTF8Encoding]::new($false))
    [System.IO.File]::WriteAllText((Join-Path $dir 'README.txt'),
        "1. Run PokeNexus-Setup.exe.`r`n2. Choose the desired installation location.`r`n3. Complete installation.`r`n4. Launch PokeNexus from the desktop shortcut.`r`n",
        [System.Text.UTF8Encoding]::new($false))
}

function Get-PokeNexusVolumeInfo {
    param([Parameter(Mandatory)][string]$Root)
    $rootPath = [System.IO.Path]::GetPathRoot([System.IO.Path]::GetFullPath($Root))
    if ([string]::IsNullOrWhiteSpace($rootPath)) { throw "Cannot resolve a volume from '$Root'" }
    $di = [System.IO.DriveInfo]::new($rootPath)
    return [pscustomobject]@{
        root      = $rootPath
        label     = $di.VolumeLabel
        fileSystem= $di.DriveFormat
        driveType = $di.DriveType
        size      = $di.TotalSize
        free      = $di.AvailableFreeSpace
    }
}

function Resolve-PokeNexusUsb {
    param([string]$Drive)
    $candidates = @()
    if (-not [string]::IsNullOrWhiteSpace($Drive)) {
        $root = $Drive
        if ($root -match '^[A-Za-z]$') { $root = "$root\" }
        $candidates = @(ConvertTo-PokeNexusRoot -Path $root)
    } else {
        # Any ready volume can be a PokeNexus USB; some USB SSDs report as Fixed.
        foreach ($di in [System.IO.DriveInfo]::GetDrives()) {
            try {
                if (-not $di.IsReady) { continue }
                if ($di.VolumeLabel -ne $script:PokeNexusUsbLabel) { continue }
                $candidates += $di.RootDirectory.FullName
            } catch { }
        }
    }

    $valid = @()
    foreach ($root in $candidates) {
        if (-not (Test-Path -LiteralPath $root)) { continue }
        $vi = Get-PokeNexusVolumeInfo -Root $root
        if ($vi.label -ne $script:PokeNexusUsbLabel) { continue }
        $manifest = Join-Path $root 'payload\release\release-manifest.json'
        $exe = Join-Path $root 'payload\PokeNexus\PokeNexus.exe'
        if (-not (Test-Path -LiteralPath $manifest) -and -not (Test-Path -LiteralPath $exe)) { continue }
        $valid += $vi
    }

    if ($valid.Count -eq 0) {
        throw "No PokeNexus USB found (volume label '$($script:PokeNexusUsbLabel)' with payload\PokeNexus or release-manifest.json)."
    }
    if ($valid.Count -gt 1) {
        throw "Multiple PokeNexus USBs found: $($valid.root -join ', '). Pass -Drive to choose one."
    }
    return $valid[0]
}

function Get-PokeNexusInventory {
    param([Parameter(Mandatory)][string]$Root, [Parameter(Mandatory)][string]$RelPath)
    $full = Join-Path $Root ($RelPath -replace '/','\')
    if (-not (Test-Path -LiteralPath $full)) {
        return [ordered]@{ path=$RelPath; exists=$false; fileCount=0; bytes=0; newestUtc=$null }
    }
    $files = @(Get-ChildItem -LiteralPath $full -Recurse -File -Force -ErrorAction SilentlyContinue)
    $sum = ($files | Measure-Object -Property Length -Sum).Sum
    if ($null -eq $sum) { $sum = 0 }
    $newest = ($files | Sort-Object LastWriteTimeUtc -Descending | Select-Object -First 1)
    return [ordered]@{
        path      = $RelPath
        exists    = $true
        fileCount = $files.Count
        bytes     = [int64]$sum
        newestUtc = $(if ($newest) { $newest.LastWriteTimeUtc.ToString('o') } else { $null })
    }
}

function Get-PokeNexusSaveHashes {
    param([Parameter(Mandatory)][string]$UsbRoot)
    $payload = Join-Path $UsbRoot 'payload\PokeNexus'
    $map = [ordered]@{}
    if (-not (Test-Path -LiteralPath $payload)) { return $map }
    foreach ($f in (Get-ChildItem -LiteralPath $payload -Recurse -File -Force -ErrorAction SilentlyContinue | Where-Object { $_.Extension -match '(?i)^\.(sav|srm|dsv)$' })) {
        $rel = Get-PokeNexusRelativePath -Base $payload -Full $f.FullName
        $map[$rel] = Get-PokeNexusSha256 $f.FullName
    }
    return $map
}

function Get-PokeNexusAggregateInventory {
    param([Parameter(Mandatory)][string]$Root, [string[]]$RelPaths = @())
    $count = 0; $bytes = 0L; $newest = $null
    $found = New-Object System.Collections.Generic.List[string]
    foreach ($rel in @($RelPaths)) {
        $i = Get-PokeNexusInventory -Root $Root -RelPath $rel
        if (-not $i.exists) { continue }
        $found.Add($rel)
        $count += [int]$i.fileCount
        $bytes += [int64]$i.bytes
        if ($i.newestUtc -and ($null -eq $newest -or [datetime]$i.newestUtc -gt [datetime]$newest)) { $newest = [datetime]$i.newestUtc }
    }
    return [ordered]@{
        paths     = @($found)
        exists    = ($found.Count -gt 0)
        fileCount = $count
        bytes     = [int64]$bytes
        newestUtc = $(if ($newest) { $newest.ToUniversalTime().ToString('o') } else { $null })
    }
}

function Get-PokeNexusUserStatePaths {
    param([Parameter(Mandatory)][string]$UsbRoot, [Parameter(Mandatory)][string]$RelRoot, [Parameter(Mandatory)][string]$LeafName)
    $base = Join-Path $UsbRoot ($RelRoot -replace '/','\')
    if (-not (Test-Path -LiteralPath $base)) { return @() }
    $dirs = @(Get-ChildItem -LiteralPath $base -Recurse -Directory -Force -ErrorAction SilentlyContinue | Where-Object { $_.Name -eq $LeafName })
    $kept = New-Object System.Collections.Generic.List[string]
    foreach ($d in $dirs) {
        $parentHit = $false
        foreach ($other in $dirs) {
            if ($other.FullName -eq $d.FullName) { continue }
            if ($d.FullName.StartsWith($other.FullName + '\', [System.StringComparison]::OrdinalIgnoreCase)) { $parentHit = $true; break }
        }
        if ($parentHit) { continue }
        $kept.Add((Get-PokeNexusRelativePath -Base $UsbRoot -Full $d.FullName))
    }
    return @($kept | Sort-Object)
}

function Get-PokeNexusPreservedInventory {
    param([Parameter(Mandatory)][string]$UsbRoot)
    $azaharUsers = Get-PokeNexusUserStatePaths -UsbRoot $UsbRoot -RelRoot 'payload/PokeNexus/dependencies/azahar' -LeafName 'user'
    $ryuPortable = Get-PokeNexusUserStatePaths -UsbRoot $UsbRoot -RelRoot 'payload/PokeNexus/dependencies/ryujinx' -LeafName 'portable'
    return [ordered]@{
        roms            = Get-PokeNexusInventory -Root $UsbRoot -RelPath 'payload/PokeNexus/data/roms'
        azaharUser      = Get-PokeNexusAggregateInventory -Root $UsbRoot -RelPaths $azaharUsers
        ryujinxPortable = Get-PokeNexusAggregateInventory -Root $UsbRoot -RelPaths $ryuPortable
        webView2Profile = Get-PokeNexusInventory -Root $UsbRoot -RelPath 'payload/PokeNexus/PokeNexus.exe.WebView2'
        saveHashes      = Get-PokeNexusSaveHashes -UsbRoot $UsbRoot
    }
}

function Compare-PokeNexusPreserved {
    param([Parameter(Mandatory)]$Before, [Parameter(Mandatory)]$After)
    $problems = New-Object System.Collections.Generic.List[string]
    foreach ($key in @('roms','azaharUser','ryujinxPortable','webView2Profile')) {
        $b = $Before[$key]; $a = $After[$key]
        if ($b.fileCount -ne $a.fileCount -or $b.bytes -ne $a.bytes) {
            $problems.Add("preserved '$key' changed: $($b.fileCount) files/$($b.bytes) bytes -> $($a.fileCount) files/$($a.bytes) bytes")
        }
    }
    $bSaves = @($Before.saveHashes.Keys | Sort-Object)
    $aSaves = @($After.saveHashes.Keys | Sort-Object)
    if (($bSaves -join '|') -ne ($aSaves -join '|')) { $problems.Add('preserved save-file set changed') }
    foreach ($k in $bSaves) {
        if (-not $After.saveHashes.Contains($k)) { $problems.Add("preserved save missing: $k"); continue }
        if ($Before.saveHashes[$k] -ne $After.saveHashes[$k]) { $problems.Add("preserved save changed: $k") }
    }
    return @($problems)
}

function Read-PokeNexusManifest {
    param([Parameter(Mandatory)][string]$Path)
    if (-not (Test-Path -LiteralPath $Path -PathType Leaf)) { return $null }
    try { return (Get-Content -LiteralPath $Path -Raw | ConvertFrom-Json) } catch { return $null }
}

function Get-PokeNexusLock {
    param([Parameter(Mandatory)][string]$UpdateRoot)
    New-Item -ItemType Directory -Force -Path $UpdateRoot | Out-Null
    $lockPath = Join-Path $UpdateRoot 'lock.json'
    for ($attempt = 0; $attempt -lt 3; $attempt++) {
        try {
            $fs = [System.IO.File]::Open($lockPath, [System.IO.FileMode]::CreateNew, [System.IO.FileAccess]::Write, [System.IO.FileShare]::None)
            try {
                $json = [ordered]@{ pid=$PID; host=$env:COMPUTERNAME; startedUtc=(Get-Date).ToUniversalTime().ToString('o') } | ConvertTo-Json
                $bytes = [System.Text.Encoding]::UTF8.GetBytes($json)
                $fs.Write($bytes, 0, $bytes.Length)
            } finally { $fs.Dispose() }
            return $lockPath
        } catch {
            $info = $null
            try { $info = Get-Content -LiteralPath $lockPath -Raw | ConvertFrom-Json } catch { }
            $alive = $false
            if ($info -and $info.pid) { $alive = [bool](Get-Process -Id ([int]$info.pid) -ErrorAction SilentlyContinue) }
            if ($alive) { throw "Another PokeNexus USB update is already running (pid $($info.pid))." }
            Remove-Item -LiteralPath $lockPath -Force -ErrorAction SilentlyContinue
        }
    }
    throw 'Could not acquire the PokeNexus USB update lock.'
}

function Exit-PokeNexusLock {
    param([string]$LockPath)
    if ($LockPath -and (Test-Path -LiteralPath $LockPath)) {
        Remove-Item -LiteralPath $LockPath -Force -ErrorAction SilentlyContinue
    }
}

function Write-PokeNexusTxnLog {
    param([Parameter(Mandatory)][string]$LogPath, [Parameter(Mandatory)][string]$Message)
    $line = "$((Get-Date).ToUniversalTime().ToString('o')) $Message"
    [System.IO.File]::AppendAllText($LogPath, $line + "`r`n", [System.Text.UTF8Encoding]::new($false))
}

function Save-PokeNexusJournal {
    param([Parameter(Mandatory)][string]$UpdateRoot, [Parameter(Mandatory)]$Journal)
    $Journal.updatedUtc = (Get-Date).ToUniversalTime().ToString('o')
    Write-PokeNexusJson -Path (Join-Path $UpdateRoot 'journal.json') -Object $Journal
}

function New-PokeNexusUpdateEntry {
    param(
        [Parameter(Mandatory)][string]$UsbRoot,
        [Parameter(Mandatory)][string]$RelPath,
        [Parameter(Mandatory)][string]$SourceFile,
        [Parameter(Mandatory)][string]$Sha256,
        [Parameter(Mandatory)][int64]$Size,
        [switch]$Metadata
    )
    $dest = Join-Path $UsbRoot ($RelPath -replace '/','\')
    if (-not $dest.StartsWith($UsbRoot, [System.StringComparison]::OrdinalIgnoreCase)) {
        throw "Unsafe destination path: $RelPath"
    }
    $exists = Test-Path -LiteralPath $dest -PathType Leaf
    $oldHash = $null
    if ($exists) { $oldHash = Get-PokeNexusSha256 $dest }
    $action = if ($exists -and $oldHash -eq $Sha256) { 'skip' } else { 'copy' }
    return [pscustomobject]@{
        path          = $RelPath
        dest          = $dest
        source        = $SourceFile
        sha256        = $Sha256
        size          = $Size
        action        = $action
        existedBefore = $exists
        oldSha256     = $oldHash
        metadata      = [bool]$Metadata
    }
}

function Invoke-PokeNexusEntryApply {
    param(
        [Parameter(Mandatory)]$Entry,
        [Parameter(Mandatory)][string]$TransactionId,
        [Parameter(Mandatory)][string]$UpdateRoot,
        [Parameter(Mandatory)][string]$LogPath
    )
    $tmpDir = Join-Path $UpdateRoot "tmp\$TransactionId"
    New-Item -ItemType Directory -Force -Path $tmpDir | Out-Null
    $tmp = Join-Path $tmpDir ("{0}.tmp" -f [guid]::NewGuid().ToString('N'))

    Copy-Item -LiteralPath $Entry.source -Destination $tmp -Force
    $actual = Get-PokeNexusSha256 $tmp
    if ($actual -ne $Entry.sha256) {
        Remove-Item -LiteralPath $tmp -Force -ErrorAction SilentlyContinue
        throw "Staged copy hash mismatch for $($Entry.path) (expected $($Entry.sha256), got $actual)"
    }

    $backupRel = $null
    if ($Entry.existedBefore) {
        $backupRel = "rollback/$TransactionId/files/$($Entry.path)"
        $backupFull = Join-Path $UpdateRoot ($backupRel -replace '/','\')
        New-Item -ItemType Directory -Force -Path (Split-Path -Parent $backupFull) | Out-Null
        Copy-Item -LiteralPath $Entry.dest -Destination $backupFull -Force
        $backupHash = Get-PokeNexusSha256 $backupFull
        if ($backupHash -ne $Entry.oldSha256) {
            Remove-Item -LiteralPath $tmp -Force -ErrorAction SilentlyContinue
            throw "Rollback backup hash mismatch for $($Entry.path)"
        }
    }

    $destDir = Split-Path -Parent $Entry.dest
    if ($destDir) { New-Item -ItemType Directory -Force -Path $destDir | Out-Null }

    # Never delete the destination first: exFAT has no atomic replace and a
    # delete-then-move leaves an unreadable delete-pending entry if anything
    # holds the file. Overwrite in place instead (the rollback copy already
    # exists), with a short retry for transient scanner locks.
    if (Test-Path -LiteralPath $Entry.dest -PathType Leaf) {
        $attrs = [System.IO.File]::GetAttributes($Entry.dest)
        if ($attrs -band [System.IO.FileAttributes]::ReadOnly) {
            [System.IO.File]::SetAttributes($Entry.dest, $attrs -bxor [System.IO.FileAttributes]::ReadOnly)
        }
        $replaced = $false
        $lastError = $null
        for ($attempt = 1; $attempt -le 4; $attempt++) {
            try { [System.IO.File]::Copy($tmp, $Entry.dest, $true); $replaced = $true; break }
            catch { $lastError = $_; Start-Sleep -Milliseconds (300 * $attempt) }
        }
        if (-not $replaced) { throw "Could not replace $($Entry.path): $($lastError.Exception.Message)" }
        Remove-Item -LiteralPath $tmp -Force -ErrorAction SilentlyContinue
    } else {
        $moved = $false
        $lastError = $null
        for ($attempt = 1; $attempt -le 4; $attempt++) {
            try { [System.IO.File]::Move($tmp, $Entry.dest); $moved = $true; break }
            catch { $lastError = $_; Start-Sleep -Milliseconds (300 * $attempt) }
        }
        if (-not $moved) { throw "Could not create $($Entry.path): $($lastError.Exception.Message)" }
    }

    $finalHash = Get-PokeNexusSha256 $Entry.dest
    if ($finalHash -ne $Entry.sha256) {
        throw "Post-copy hash mismatch for $($Entry.path) (expected $($Entry.sha256), got $finalHash)"
    }

    Write-PokeNexusTxnLog -LogPath $LogPath -Message ("REPLACE {0} ({1} bytes, sha256 {2})" -f $Entry.path, $Entry.size, $Entry.sha256)
    return [ordered]@{
        path          = $Entry.path
        existedBefore = $Entry.existedBefore
        oldSha256     = $Entry.oldSha256
        newSha256     = $Entry.sha256
        backupRel     = $backupRel
        size          = $Entry.size
        metadata      = $Entry.metadata
    }
}

function Invoke-PokeNexusRollbackApplied {
    param(
        [Parameter(Mandatory)][string]$UsbRoot,
        [Parameter(Mandatory)][string]$UpdateRoot,
        [Parameter(Mandatory)]$Journal,
        [Parameter(Mandatory)][string]$LogPath
    )
    $applied = @($Journal.applied)
    [array]::Reverse($applied)
    $errors = New-Object System.Collections.Generic.List[string]
    foreach ($a in $applied) {
        try {
            $dest = Join-Path $UsbRoot ($a.path -replace '/','\')
            if ($a.existedBefore) {
                if (-not $a.backupRel) { throw "no backup recorded for $($a.path)" }
                $backup = Join-Path $UpdateRoot ($a.backupRel -replace '/','\')
                if (-not (Test-Path -LiteralPath $backup -PathType Leaf)) { throw "backup missing: $($a.backupRel)" }
                if ((Get-PokeNexusSha256 $backup) -ne $a.oldSha256) { throw "backup hash mismatch: $($a.backupRel)" }
                $dir = Split-Path -Parent $dest
                if ($dir) { New-Item -ItemType Directory -Force -Path $dir | Out-Null }
                $tmp = "$dest.restore-$([guid]::NewGuid().ToString('N'))"
                Copy-Item -LiteralPath $backup -Destination $tmp -Force
                if ((Get-PokeNexusSha256 $tmp) -ne $a.oldSha256) { throw "restore copy hash mismatch: $($a.path)" }
                if (Test-Path -LiteralPath $dest -PathType Leaf) {
                    $attrs = [System.IO.File]::GetAttributes($dest)
                    if ($attrs -band [System.IO.FileAttributes]::ReadOnly) {
                        [System.IO.File]::SetAttributes($dest, $attrs -bxor [System.IO.FileAttributes]::ReadOnly)
                    }
                    [System.IO.File]::Copy($tmp, $dest, $true)
                    Remove-Item -LiteralPath $tmp -Force -ErrorAction SilentlyContinue
                } else {
                    [System.IO.File]::Move($tmp, $dest)
                }
                Write-PokeNexusTxnLog -LogPath $LogPath -Message "ROLLBACK restore $($a.path)"
            } else {
                if (Test-Path -LiteralPath $dest -PathType Leaf) { Remove-Item -LiteralPath $dest -Force }
                Write-PokeNexusTxnLog -LogPath $LogPath -Message "ROLLBACK remove (was new) $($a.path)"
            }
        } catch {
            $errors.Add("$($a.path): $($_.Exception.Message)")
        }
    }
    return @($errors)
}

function Get-PokeNexusLatestJournal {
    param([Parameter(Mandatory)][string]$UpdateRoot)
    $current = Join-Path $UpdateRoot 'journal.json'
    if (Test-Path -LiteralPath $current) {
        try { return (Get-Content -LiteralPath $current -Raw | ConvertFrom-Json) } catch { }
    }
    $hist = Join-Path $UpdateRoot 'history'
    if (Test-Path -LiteralPath $hist) {
        $f = Get-ChildItem -LiteralPath $hist -Filter 'journal-*.json' -File | Sort-Object LastWriteTimeUtc -Descending | Select-Object -First 1
        if ($f) { try { return (Get-Content -LiteralPath $f.FullName -Raw | ConvertFrom-Json) } catch { } }
    }
    return $null
}

function Invoke-PokeNexusUsbUpdate {
    param(
        [Parameter(Mandatory)][string]$PackageRoot,
        [Parameter(Mandatory)][string]$UsbRoot,
        [switch]$PlanOnly,
        [switch]$Force,
        [switch]$Resume,
        [int]$FailAfter = 0,
        [int]$CrashAfter = 0,
        [switch]$AllowNonPokeNexusVolume
    )
    $PackageRoot = ConvertTo-PokeNexusRoot -Path $PackageRoot
    $UsbRoot = ConvertTo-PokeNexusRoot -Path $UsbRoot
    $pkgManifestPath = Join-Path $PackageRoot 'payload\release\release-manifest.json'
    $pkgManifest = Read-PokeNexusManifest -Path $pkgManifestPath
    if ($null -eq $pkgManifest) { throw "Package manifest missing or unreadable: $pkgManifestPath" }
    if ($null -eq $pkgManifest.files -or @($pkgManifest.files).Count -eq 0) { throw 'Package manifest has no files' }

    $usbManifestPath = Join-Path $UsbRoot 'payload\release\release-manifest.json'
    $usbManifest = Read-PokeNexusManifest -Path $usbManifestPath
    $fromVersion = if ($usbManifest -and $usbManifest.version) { [string]$usbManifest.version } else { 'unknown' }
    $toVersion = [string]$pkgManifest.version

    $updateRoot = Join-Path $UsbRoot ($script:PokeNexusUpdateRel -replace '/','\')
    $logDir = Join-Path $UsbRoot 'logs'
    New-Item -ItemType Directory -Force -Path $logDir | Out-Null

    $running = @(Get-Process -Name 'PokeNexus','mGBA','melonDS','azahar','Ryujinx' -ErrorAction SilentlyContinue)
    if ($running.Count -gt 0) { throw "Close PokeNexus/emulators before updating the USB (running: $($running.ProcessName -join ', '))." }

    $vi = Get-PokeNexusVolumeInfo -Root $UsbRoot
    if (-not $AllowNonPokeNexusVolume -and $vi.label -ne $script:PokeNexusUsbLabel) {
        throw "Drive $($vi.root) is not a PokeNexus USB (label '$($vi.label)')."
    }

    # Old release files that the new release no longer owns. They are reported
    # and kept, never deleted automatically (they may be user files now).
    $orphans = New-Object System.Collections.Generic.List[string]
    if ($usbManifest -and $usbManifest.files) {
        $newPaths = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::OrdinalIgnoreCase)
        foreach ($nf in @($pkgManifest.files)) { [void]$newPaths.Add(([string]$nf.path).Replace('\','/')) }
        foreach ($of in @($usbManifest.files)) {
            $op = ([string]$of.path).Replace('\','/')
            if ($newPaths.Contains($op)) { continue }
            if ($op.StartsWith("$script:PokeNexusPayloadRel/", [System.StringComparison]::OrdinalIgnoreCase)) {
                $pr = $op.Substring("$script:PokeNexusPayloadRel/".Length)
                if (Test-PokeNexusPreservedPath -RelativePath $pr) { continue }
            }
            $orphans.Add($op)
        }
    }

    if ($PlanOnly) {
        $plan = New-Object System.Collections.Generic.List[object]
        $copy = 0; $skip = 0; $copyBytes = 0L; $skipBytes = 0L
        foreach ($f in @($pkgManifest.files)) {
            $src = Join-Path $PackageRoot ($f.path -replace '/','\')
            if (-not (Test-Path -LiteralPath $src -PathType Leaf)) { throw "Package file missing: $($f.path)" }
            $e = New-PokeNexusUpdateEntry -UsbRoot $UsbRoot -RelPath $f.path -SourceFile $src -Sha256 $f.sha256 -Size ([int64]$f.size)
            if ($e.action -eq 'skip') { $skip++; $skipBytes += $e.size } else { $copy++; $copyBytes += $e.size }
            $plan.Add($e)
        }
        $preserved = Get-PokeNexusPreservedInventory -UsbRoot $UsbRoot
        Write-Host "PokeNexus USB update plan"
        Write-Host "  Package : $toVersion ($($pkgManifest.sourceFingerprint))"
        Write-Host "  Target  : $($vi.root) [$($vi.label)] installed $fromVersion"
        Write-Host "  Files   : $(@($pkgManifest.files).Count) total | $copy to copy ($([math]::Round($copyBytes/1MB,2)) MB) | $skip unchanged ($([math]::Round($skipBytes/1MB,2)) MB)"
        Write-Host "  ROMs    : $($preserved.roms.fileCount) files / $([math]::Round($preserved.roms.bytes/1GB,2)) GB (preserved, not hashed)"
        Write-Host "  Free    : $([math]::Round($vi.free/1GB,2)) GB"
        Write-Host "  Orphans : $($orphans.Count) old release file(s) kept (not deleted)"
        foreach ($e in ($plan | Where-Object { $_.action -eq 'copy' })) {
            Write-Host ("  COPY    {0} ({1:N0} bytes)" -f $e.path, $e.size)
        }
        return [pscustomobject]@{ planOnly=$true; copyCount=$copy; copyBytes=$copyBytes; skipCount=$skip; skipBytes=$skipBytes; fromVersion=$fromVersion; toVersion=$toVersion }
    }

    $lock = Get-PokeNexusLock -UpdateRoot $updateRoot
    $txn = 'pn-' + (Get-Date).ToUniversalTime().ToString('yyyyMMddTHHmmssZ') + '-' + (Get-Random -Minimum 1000 -Maximum 9999)
    $logPath = Join-Path $logDir "update-$txn.log"
    $createdLog = $false

    try {
        $existingJournal = Join-Path $updateRoot 'journal.json'
        $resuming = $false
        $journal = $null
        if (Test-Path -LiteralPath $existingJournal) {
            $existing = Get-Content -LiteralPath $existingJournal -Raw | ConvertFrom-Json
            if ($existing.status -ne 'completed' -and $existing.status -ne 'rolled-back') {
                if (-not $Resume -and -not $Force) {
                    throw "An unfinished update transaction exists ($($existing.transactionId), status $($existing.status)). Re-run with -Resume to continue it, or -Rollback to undo it."
                }
                if ($existing.package.fingerprint -ne $pkgManifest.sourceFingerprint) {
                    throw "The unfinished transaction is for a different package ($($existing.package.fingerprint)). Use -Rollback first."
                }
                $journal = $existing
                $txn = [string]$existing.transactionId
                $logPath = Join-Path $logDir "update-$txn.log"
                $resuming = $true
            }
        }

        $preservedBefore = Get-PokeNexusPreservedInventory -UsbRoot $UsbRoot
        Write-PokeNexusTxnLog -LogPath $logPath -Message "BEGIN txn=$txn from=$fromVersion to=$toVersion package=$($pkgManifest.sourceFingerprint)"
        foreach ($o in $orphans) { Write-PokeNexusTxnLog -LogPath $logPath -Message "ORPHAN (kept) $o" }
        $createdLog = $true

        if ($null -eq $journal) {
            $journal = [ordered]@{
                schema        = 1
                transactionId = $txn
                status        = 'applying'
                phase         = 'apply'
                startedUtc    = (Get-Date).ToUniversalTime().ToString('o')
                updatedUtc    = $null
                package       = [ordered]@{ version=$toVersion; fingerprint=$pkgManifest.sourceFingerprint; root=$PackageRoot }
                target        = [ordered]@{ root=$UsbRoot; label=$vi.label; fromVersion=$fromVersion }
                counts        = [ordered]@{ copied=0; skipped=0; copiedBytes=0; skippedBytes=0 }
                orphans       = @($orphans)
                applied       = @()
                failure       = $null
            }
        } else {
            Write-PokeNexusTxnLog -LogPath $logPath -Message "RESUME transaction $txn (status $($journal.status), phase $($journal.phase))"
        }

        $entries = New-Object System.Collections.Generic.List[object]
        $copyEntries = New-Object System.Collections.Generic.List[object]
        $skip = 0; $skipBytes = 0L; $copyBytes = 0L
        foreach ($f in @($pkgManifest.files)) {
            $rel = ([string]$f.path).Replace('\','/')
            if ($rel -match '(^|/)\.\.(/|$)') { throw "Unsafe path in package manifest: $rel" }
            if ($rel.StartsWith("$script:PokeNexusPayloadRel/", [System.StringComparison]::OrdinalIgnoreCase)) {
                $payloadRel = $rel.Substring("$script:PokeNexusPayloadRel/".Length)
                if (Test-PokeNexusPreservedPath -RelativePath $payloadRel) {
                    throw "Release manifest incorrectly owns a preserved path: $rel"
                }
            }
            $src = Join-Path $PackageRoot ($rel -replace '/','\')
            if (-not (Test-Path -LiteralPath $src -PathType Leaf)) { throw "Package file missing: $rel" }
            $e = New-PokeNexusUpdateEntry -UsbRoot $UsbRoot -RelPath $rel -SourceFile $src -Sha256 ([string]$f.sha256) -Size ([int64]$f.size)
            $entries.Add($e)
            if ($e.action -eq 'skip') { $skip++; $skipBytes += $e.size } else { $copyEntries.Add($e); $copyBytes += $e.size }
        }

        if (-not $resuming -and $copyEntries.Count -eq 0) {
            $readyPath = Join-Path $UsbRoot 'payload\release\BETA_READY.txt'
            $sameRelease = $null -ne $usbManifest -and
                ([string]$usbManifest.sourceFingerprint -eq [string]$pkgManifest.sourceFingerprint) -and
                ([string]$usbManifest.version -eq $toVersion)
            $readyOk = (Test-Path -LiteralPath $readyPath) -and ((Get-Content -LiteralPath $readyPath -Raw) -match [regex]::Escape($toVersion))
            if ($sameRelease -and $readyOk) {
                Write-Host "Already up to date: $toVersion ($skip files unchanged, 0 bytes copied)."
                return [pscustomobject]@{
                    ok=$true; transactionId=$null; fromVersion=$fromVersion; toVersion=$toVersion
                    copied=0; skipped=$skip; copiedBytes=0; skippedBytes=$skipBytes
                    logPath=$null; rolledBack=$false; alreadyCurrent=$true
                }
            }
        }

        $needed = [int64]($copyBytes * 2) + 64MB
        if ($vi.free -lt $needed) {
            throw "Not enough free space on $($vi.root): need ~$([math]::Round($needed/1MB,1)) MB, have $([math]::Round($vi.free/1MB,1)) MB."
        }

        $journal.counts.copied = 0
        $journal.counts.skipped = $skip
        $journal.counts.copiedBytes = 0
        $journal.counts.skippedBytes = $skipBytes
        Save-PokeNexusJournal -UpdateRoot $updateRoot -Journal $journal

        $appliedThisRun = 0
        foreach ($e in $copyEntries) {
            if ($CrashAfter -gt 0 -and $appliedThisRun -ge $CrashAfter) {
                [System.Environment]::Exit(70)   # test-only abrupt stop; leaves the journal for -Resume
            }
            if ($FailAfter -gt 0 -and $appliedThisRun -ge $FailAfter) {
                throw "Injected test failure after $appliedThisRun file(s) (FailAfter=$FailAfter)."
            }
            $record = Invoke-PokeNexusEntryApply -Entry $e -TransactionId $txn -UpdateRoot $updateRoot -LogPath $logPath
            $journal.applied = @($journal.applied) + $record
            $journal.counts.copied++
            $journal.counts.copiedBytes = [int64]$journal.counts.copiedBytes + $e.size
            Save-PokeNexusJournal -UpdateRoot $updateRoot -Journal $journal
            $appliedThisRun++
        }

        $journal.phase = 'verify'
        Save-PokeNexusJournal -UpdateRoot $updateRoot -Journal $journal
        foreach ($f in @($pkgManifest.files)) {
            $dest = Join-Path $UsbRoot (([string]$f.path) -replace '/','\')
            if (-not (Test-Path -LiteralPath $dest -PathType Leaf)) { throw "Verification failed: missing $($f.path)" }
            if ((Get-Item -LiteralPath $dest).Length -ne [int64]$f.size) { throw "Verification failed: size mismatch $($f.path)" }
            if ((Get-PokeNexusSha256 $dest) -ne [string]$f.sha256) { throw "Verification failed: hash mismatch $($f.path)" }
        }
        Write-PokeNexusTxnLog -LogPath $logPath -Message "VERIFY all $(@($pkgManifest.files).Count) release files match the package."

        $preservedAfter = Get-PokeNexusPreservedInventory -UsbRoot $UsbRoot
        $problems = Compare-PokeNexusPreserved -Before $preservedBefore -After $preservedAfter
        if ($problems.Count -gt 0) { throw "Preserved user data changed during update: $($problems -join '; ')" }

        $journal.phase = 'metadata'
        Save-PokeNexusJournal -UpdateRoot $updateRoot -Journal $journal

        $releaseDir = Join-Path $UsbRoot ($script:PokeNexusReleaseRel -replace '/','\')
        New-Item -ItemType Directory -Force -Path $releaseDir | Out-Null
        $metaTmp = Join-Path $updateRoot "tmp\$txn"
        New-Item -ItemType Directory -Force -Path $metaTmp | Out-Null

        $sumLines = @($pkgManifest.files | Sort-Object { $_.path } | ForEach-Object { "$($_.sha256)  $($_.path)" })
        $sumPath = Join-Path $metaTmp 'SHA256SUMS.txt'
        [System.IO.File]::WriteAllText($sumPath, ($sumLines -join "`r`n") + "`r`n", [System.Text.UTF8Encoding]::new($false))

        $manPath = Join-Path $metaTmp 'release-manifest.json'
        [System.IO.File]::WriteAllText($manPath, ($pkgManifest | ConvertTo-Json -Depth 12), [System.Text.UTF8Encoding]::new($false))

        $readyPath = Join-Path $metaTmp 'BETA_READY.txt'
        [System.IO.File]::WriteAllText($readyPath, "POKENEXUS READY $toVersion $((Get-Date).ToUniversalTime().ToString('o')) txn=$txn`r`n", [System.Text.UTF8Encoding]::new($false))

        $readmePath = Join-Path $metaTmp 'README.txt'
        [System.IO.File]::WriteAllText($readmePath, "1. Run PokeNexus-Setup.exe.`r`n2. Choose the desired installation location.`r`n3. Complete installation.`r`n4. Launch PokeNexus from the desktop shortcut.`r`n", [System.Text.UTF8Encoding]::new($false))

        $historyPath = Join-Path $releaseDir 'update-history.json'
        $history = @()
        if (Test-Path -LiteralPath $historyPath) {
            try { $history = @(Get-Content -LiteralPath $historyPath -Raw | ConvertFrom-Json) } catch { $history = @() }
        }
        $history = @($history) + [ordered]@{
            transactionId     = $txn
            fromVersion       = $fromVersion
            toVersion         = $toVersion
            appliedUtc        = (Get-Date).ToUniversalTime().ToString('o')
            sourceFingerprint = $pkgManifest.sourceFingerprint
            copiedFiles       = [int]$journal.counts.copied
            copiedBytes       = [int64]$journal.counts.copiedBytes
            skippedFiles      = [int]$journal.counts.skipped
            skippedBytes      = [int64]$journal.counts.skippedBytes
            status            = 'success'
        }
        $historyTmp = Join-Path $metaTmp 'update-history.json'
        [System.IO.File]::WriteAllText($historyTmp, ($history | ConvertTo-Json -Depth 8), [System.Text.UTF8Encoding]::new($false))

        $stateTmp = Join-Path $metaTmp 'deployment-state.json'
        $state = [ordered]@{
            schema        = 1
            project       = $script:PokeNexusProject
            version       = $toVersion
            transactionId = $txn
            deployedUtc   = (Get-Date).ToUniversalTime().ToString('o')
            previousVersion = $fromVersion
            sourceFingerprint = $pkgManifest.sourceFingerprint
            counts        = [ordered]@{ copied=[int]$journal.counts.copied; skipped=[int]$journal.counts.skipped; copiedBytes=[int64]$journal.counts.copiedBytes; skippedBytes=[int64]$journal.counts.skippedBytes }
            preserved     = $preservedAfter
        }
        [System.IO.File]::WriteAllText($stateTmp, ($state | ConvertTo-Json -Depth 12), [System.Text.UTF8Encoding]::new($false))

        $metadata = @(
            @{ rel="$script:PokeNexusReleaseRel/SHA256SUMS.txt"; src=$sumPath },
            @{ rel="$script:PokeNexusReleaseRel/release-manifest.json"; src=$manPath },
            @{ rel="$script:PokeNexusReleaseRel/BETA_READY.txt"; src=$readyPath },
            @{ rel="$script:PokeNexusReleaseRel/README.txt"; src=$readmePath },
            @{ rel="$script:PokeNexusReleaseRel/update-history.json"; src=$historyTmp },
            @{ rel="$script:PokeNexusReleaseRel/deployment-state.json"; src=$stateTmp }
        )
        foreach ($m in $metadata) {
            $hash = Get-PokeNexusSha256 $m.src
            $size = (Get-Item -LiteralPath $m.src).Length
            $e = New-PokeNexusUpdateEntry -UsbRoot $UsbRoot -RelPath $m.rel -SourceFile $m.src -Sha256 $hash -Size $size -Metadata
            if ($e.action -eq 'skip') { continue }
            $record = Invoke-PokeNexusEntryApply -Entry $e -TransactionId $txn -UpdateRoot $updateRoot -LogPath $logPath
            $journal.applied = @($journal.applied) + $record
            Save-PokeNexusJournal -UpdateRoot $updateRoot -Journal $journal
        }

        $journal.status = 'completed'
        $journal.phase = 'completed'
        Save-PokeNexusJournal -UpdateRoot $updateRoot -Journal $journal
        New-Item -ItemType Directory -Force -Path (Join-Path $updateRoot 'history') | Out-Null
        Copy-Item -LiteralPath (Join-Path $updateRoot 'journal.json') -Destination (Join-Path $updateRoot "history\journal-$txn.json") -Force
        Remove-Item -LiteralPath (Join-Path $updateRoot 'journal.json') -Force
        Remove-Item -LiteralPath (Join-Path $updateRoot "tmp\$txn") -Recurse -Force -ErrorAction SilentlyContinue

        Write-PokeNexusTxnLog -LogPath $logPath -Message "DONE txn=$txn copied=$($journal.counts.copied) skipped=$($journal.counts.skipped) bytes=$($journal.counts.copiedBytes)"
        return [pscustomobject]@{
            ok            = $true
            transactionId = $txn
            fromVersion   = $fromVersion
            toVersion     = $toVersion
            copied        = [int]$journal.counts.copied
            skipped       = [int]$journal.counts.skipped
            copiedBytes   = [int64]$journal.counts.copiedBytes
            skippedBytes  = [int64]$journal.counts.skippedBytes
            logPath       = $logPath
            rolledBack    = $false
        }
    } catch {
        $reason = $_.Exception.Message
        try {
            if ($createdLog) { Write-PokeNexusTxnLog -LogPath $logPath -Message "FAILED txn=$txn reason=$reason" }
            if ($journal -and @($journal.applied).Count -gt 0) {
                $journal.status = 'failed'
                $journal.failure = $reason
                Save-PokeNexusJournal -UpdateRoot $updateRoot -Journal $journal
                Write-PokeNexusTxnLog -LogPath $logPath -Message "ROLLBACK starting ($(@($journal.applied).Count) applied entries)"
                $errors = Invoke-PokeNexusRollbackApplied -UsbRoot $UsbRoot -UpdateRoot $updateRoot -Journal $journal -LogPath $logPath
                if ($errors.Count -gt 0) {
                    Write-PokeNexusTxnLog -LogPath $logPath -Message "ROLLBACK INCOMPLETE: $($errors -join '; ')"
                } else {
                    $journal.status = 'rolled-back'
                    $journal.phase = 'rolled-back'
                    Save-PokeNexusJournal -UpdateRoot $updateRoot -Journal $journal
                    Write-PokeNexusTxnLog -LogPath $logPath -Message "ROLLBACK complete"
                }
            } elseif ($journal) {
                $journal.status = 'failed'
                $journal.failure = $reason
                Save-PokeNexusJournal -UpdateRoot $updateRoot -Journal $journal
            }
        } catch {
            Write-PokeNexusTxnLog -LogPath $logPath -Message "ROLLBACK ERROR: $($_.Exception.Message)"
        }
        throw
    } finally {
        Exit-PokeNexusLock -LockPath $lock
    }
}

function Invoke-PokeNexusUsbRollback {
    param([Parameter(Mandatory)][string]$UsbRoot, [string]$TransactionId = 'last')
    $UsbRoot = ConvertTo-PokeNexusRoot -Path $UsbRoot
    $updateRoot = Join-Path $UsbRoot ($script:PokeNexusUpdateRel -replace '/','\')
    $logDir = Join-Path $UsbRoot 'logs'
    New-Item -ItemType Directory -Force -Path $logDir | Out-Null

    $journal = $null
    if ($TransactionId -eq 'last') {
        $journal = Get-PokeNexusLatestJournal -UpdateRoot $updateRoot
        if ($null -eq $journal) { throw 'No update transaction found to roll back.' }
    } else {
        $p = Join-Path $updateRoot "history\journal-$TransactionId.json"
        if (Test-Path -LiteralPath $p) { $journal = Get-Content -LiteralPath $p -Raw | ConvertFrom-Json }
        elseif ((Test-Path -LiteralPath (Join-Path $updateRoot 'journal.json'))) {
            $j = Get-Content -LiteralPath (Join-Path $updateRoot 'journal.json') -Raw | ConvertFrom-Json
            if ($j.transactionId -eq $TransactionId) { $journal = $j }
        }
        if ($null -eq $journal) { throw "Transaction not found: $TransactionId" }
    }

    $running = @(Get-Process -Name 'PokeNexus','mGBA','melonDS','azahar','Ryujinx' -ErrorAction SilentlyContinue)
    if ($running.Count -gt 0) { throw "Close PokeNexus/emulators before rolling back (running: $($running.ProcessName -join ', '))." }

    $lock = Get-PokeNexusLock -UpdateRoot $updateRoot
    $logPath = Join-Path $logDir "rollback-$($journal.transactionId).log"
    try {
        Write-PokeNexusTxnLog -LogPath $logPath -Message "BEGIN rollback txn=$($journal.transactionId) status=$($journal.status)"
        $errors = Invoke-PokeNexusRollbackApplied -UsbRoot $UsbRoot -UpdateRoot $updateRoot -Journal $journal -LogPath $logPath
        $journal.status = if ($errors.Count -eq 0) { 'rolled-back' } else { 'rollback-failed' }
        $journal.phase = 'rolled-back'
        $journal.failure = if ($errors.Count -gt 0) { ($errors -join '; ') } else { $journal.failure }
        Save-PokeNexusJournal -UpdateRoot $updateRoot -Journal $journal
        New-Item -ItemType Directory -Force -Path (Join-Path $updateRoot 'history') | Out-Null
        Copy-Item -LiteralPath (Join-Path $updateRoot 'journal.json') -Destination (Join-Path $updateRoot "history\journal-$($journal.transactionId).json") -Force
        Remove-Item -LiteralPath (Join-Path $updateRoot 'journal.json') -Force
        Write-PokeNexusTxnLog -LogPath $logPath -Message ("DONE errors={0}" -f $errors.Count)
        if ($errors.Count -gt 0) { throw "Rollback incomplete: $($errors -join '; ')" }
        return [pscustomobject]@{ ok=$true; transactionId=$journal.transactionId; logPath=$logPath }
    } finally {
        Exit-PokeNexusLock -LockPath $lock
    }
}
