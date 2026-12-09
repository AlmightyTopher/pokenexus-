# Proves the deployed USB application actually starts and renders its interface.
# Redirects the WebView2 profile to %TEMP% so the USB profile is not modified,
# enables the app's DevTools diagnostics, waits for a rendered frame, then closes.
#
# When run elevated, PokeNexus would relaunch itself at a normal integrity level
# and drop the environment, so the elevated path re-runs this script through a
# one-shot Interactive/Limited scheduled task.
#
# Usage: pwsh tools\Test-PokeNexusUsbApp.ps1 -Drive I:
[CmdletBinding()]
param(
    [string]$Drive,
    [switch]$Direct,
    [string]$LogDir
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'PokeNexusRelease.Common.ps1')
$repo = Get-PokeNexusRepoRoot
if ([string]::IsNullOrWhiteSpace($LogDir)) { $LogDir = Join-Path $repo 'artifacts\logs' }
New-Item -ItemType Directory -Force -Path $LogDir | Out-Null

$id = [System.Security.Principal.WindowsIdentity]::GetCurrent()
$isAdmin = (New-Object System.Security.Principal.WindowsPrincipal($id)).IsInRole([System.Security.Principal.WindowsBuiltInRole]::Administrator)

if ($isAdmin -and -not $Direct) {
    $stamp = (Get-Date).ToUniversalTime().ToString('yyyyMMddTHHmmssZ')
    $workerLog = Join-Path $LogDir "usb-app-$stamp.log"
    $worker = Join-Path $LogDir "usb-app-worker-$stamp.ps1"
    $driveArg = if ($Drive) { " -Drive '$Drive'" } else { '' }
    $body = @"
& pwsh -NoProfile -ExecutionPolicy Bypass -File '$PSCommandPath' -Direct$driveArg 2>&1 | Tee-Object -FilePath '$workerLog'
exit `$LASTEXITCODE
"@
    [System.IO.File]::WriteAllText($worker, $body, [System.Text.UTF8Encoding]::new($false))
    $taskName = "PokeNexus-UsbApp-$stamp"
    $action = New-ScheduledTaskAction -Execute 'pwsh.exe' -Argument "-NoProfile -ExecutionPolicy Bypass -File `"$worker`""
    $principal = New-ScheduledTaskPrincipal -UserId "$env:USERDOMAIN\$env:USERNAME" -LogonType Interactive -RunLevel Limited
    $settings = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -ExecutionTimeLimit (New-TimeSpan -Minutes 10)
    Register-ScheduledTask -TaskName $taskName -Action $action -Principal $principal -Settings $settings -Force | Out-Null
    try {
        Start-ScheduledTask -TaskName $taskName
        $deadline = (Get-Date).AddMinutes(8)
        while ((Get-Date) -lt $deadline) {
            Start-Sleep -Seconds 2
            $info = Get-ScheduledTaskInfo -TaskName $taskName
            if ($info.LastTaskResult -ne 267009) { break }
        }
        $info = Get-ScheduledTaskInfo -TaskName $taskName
        if (Test-Path -LiteralPath $workerLog) { Get-Content -LiteralPath $workerLog }
        Write-Output "USB app log: $workerLog"
        exit ([int]$info.LastTaskResult)
    } finally {
        Unregister-ScheduledTask -TaskName $taskName -Confirm:$false -ErrorAction SilentlyContinue
        Remove-Item -LiteralPath $worker -Force -ErrorAction SilentlyContinue
    }
}

$fail = 0
function Check([bool]$cond, [string]$name, [string]$detail = '') {
    $line = if ($cond) { "PASS  $name" } elseif ($detail) { "FAIL  $name - $detail" } else { "FAIL  $name" }
    Write-Output $line
    if (-not $cond) { $script:fail++ }
}

$usb = Resolve-PokeNexusUsb -Drive $Drive
$exe = Join-Path $usb.root 'payload\PokeNexus\PokeNexus.exe'
Check (Test-Path -LiteralPath $exe) "USB app executable present ($($usb.root))"
if (-not (Test-Path -LiteralPath $exe)) { exit 1 }

$profileRoot = Join-Path $usb.root 'payload\PokeNexus\PokeNexus.exe.WebView2'
$before = Get-PokeNexusInventory -Root $usb.root -RelPath 'payload/PokeNexus/PokeNexus.exe.WebView2'

$tempProfile = Join-Path $env:TEMP ('pn-usb-webview2-' + [guid]::NewGuid().ToString('N'))
$diagLog = Join-Path $env:TEMP 'pokenexus-devtools.log'
$render = Join-Path $env:TEMP 'pokenexus-render.png'
Remove-Item -LiteralPath $diagLog,$render -Force -ErrorAction SilentlyContinue
$env:POKENEXUS_DIAG = '1'
$env:WEBVIEW2_USER_DATA_FOLDER = $tempProfile

$p = Start-Process -FilePath $exe -PassThru
$opened = $false
$deadline = (Get-Date).AddSeconds(45)
while ((Get-Date) -lt $deadline) {
    Start-Sleep -Milliseconds 500
    try {
        $p.Refresh()
        if ($p.HasExited) { break }
        if ($p.MainWindowHandle -ne [IntPtr]::Zero) { $opened = $true; break }
    } catch { break }
}
Check $opened 'USB app window opened' $(if ($p.HasExited) { "process exited code $($p.ExitCode)" } else { 'no window within 45 s' })
Check (-not $p.HasExited) 'USB app process stayed alive'

$shotReady = $false
$deadline = (Get-Date).AddSeconds(60)
while ((Get-Date) -lt $deadline) {
    Start-Sleep -Seconds 1
    if ((Test-Path -LiteralPath $diagLog) -and ((Get-Content -LiteralPath $diagLog -Raw -ErrorAction SilentlyContinue) -match 'SCREENSHOT saved')) { $shotReady = $true; break }
    if ($p.HasExited) { break }
}
$diag = if (Test-Path -LiteralPath $diagLog) { Get-Content -LiteralPath $diagLog -Raw } else { '' }
Check $shotReady 'UI rendered a frame (diagnostics screenshot)'
Check ($diag -notmatch '(?i)EXCEPTION') 'no unhandled UI exception reported' (($diag -split "`r?`n" | Where-Object { $_ -match '(?i)EXCEPTION' } | Select-Object -First 2) -join ' | ')
$renderOk = (Test-Path -LiteralPath $render) -and ((Get-Item -LiteralPath $render).Length -gt 5000)
Check $renderOk 'rendered frame file is non-trivial'

try { if (-not $p.HasExited) { $p.CloseMainWindow() | Out-Null } } catch { }
if (-not $p.WaitForExit(15000)) { try { $p.Kill() } catch { } }
Start-Sleep -Seconds 2

$after = Get-PokeNexusInventory -Root $usb.root -RelPath 'payload/PokeNexus/PokeNexus.exe.WebView2'
Check ($before.fileCount -eq $after.fileCount -and $before.bytes -eq $after.bytes) 'USB WebView2 profile untouched by the launch test' "$($before.fileCount)/$($before.bytes) -> $($after.fileCount)/$($after.bytes)"
Remove-Item -LiteralPath $tempProfile -Recurse -Force -ErrorAction SilentlyContinue

Write-Output '----------------------------------------'
if ($fail -eq 0) { Write-Output 'USB APP CHECKS PASSED'; exit 0 }
Write-Output ("USB APP CHECKS FAILED: {0}" -f $fail)
exit 1
