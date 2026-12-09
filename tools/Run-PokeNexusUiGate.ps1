# Runs the mandatory PokeNexus UI gate at a normal user integrity level.
# PokeNexus relaunches itself when elevated, which makes --uitest exit without
# evidence, so an elevated shell cannot run this gate directly. When elevated,
# this script registers a one-shot Interactive/Limited scheduled task, runs the
# gate there, mirrors its output, and removes the task.
#
# Usage: pwsh tools\Run-PokeNexusUiGate.ps1
[CmdletBinding()]
param([string]$LogDir)

$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
if ([string]::IsNullOrWhiteSpace($LogDir)) { $LogDir = Join-Path $repo 'artifacts\logs' }
New-Item -ItemType Directory -Force -Path $LogDir | Out-Null
$stamp = (Get-Date).ToUniversalTime().ToString('yyyyMMddTHHmmssZ')
$log = Join-Path $LogDir "uigate-$stamp.log"

$id = [System.Security.Principal.WindowsIdentity]::GetCurrent()
$isAdmin = (New-Object System.Security.Principal.WindowsPrincipal($id)).IsInRole([System.Security.Principal.WindowsBuiltInRole]::Administrator)

if (-not $isAdmin) {
    Push-Location $repo
    try {
        & dotnet run --project (Join-Path $repo 'tools\UiCheck') -c Debug 2>&1 | Tee-Object -FilePath $log
        $code = $LASTEXITCODE
    } finally { Pop-Location }
    Write-Output "UI gate log: $log"
    exit $code
}

$worker = Join-Path $LogDir "uigate-worker-$stamp.ps1"
$workerBody = @"
Set-Location '$repo'
& dotnet run --project '$repo\tools\UiCheck' -c Debug 2>&1 | Tee-Object -FilePath '$log'
exit `$LASTEXITCODE
"@
[System.IO.File]::WriteAllText($worker, $workerBody, [System.Text.UTF8Encoding]::new($false))

$taskName = "PokeNexus-UiGate-$stamp"
$action = New-ScheduledTaskAction -Execute 'pwsh.exe' -Argument "-NoProfile -ExecutionPolicy Bypass -File `"$worker`""
$principal = New-ScheduledTaskPrincipal -UserId "$env:USERDOMAIN\$env:USERNAME" -LogonType Interactive -RunLevel Limited
$settings = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -ExecutionTimeLimit (New-TimeSpan -Minutes 30)
Register-ScheduledTask -TaskName $taskName -Action $action -Principal $principal -Settings $settings -Force | Out-Null

try {
    Start-ScheduledTask -TaskName $taskName
    $deadline = (Get-Date).AddMinutes(25)
    while ((Get-Date) -lt $deadline) {
        Start-Sleep -Seconds 3
        $info = Get-ScheduledTaskInfo -TaskName $taskName
        if ($info.LastTaskResult -ne 267009) { break }
    }
    $info = Get-ScheduledTaskInfo -TaskName $taskName
    $code = [int]$info.LastTaskResult
    if ($code -eq 267009) { throw 'UI gate task did not finish within 25 minutes.' }
    if (Test-Path -LiteralPath $log) { Get-Content -LiteralPath $log }
    Write-Output "UI gate log: $log"
    Write-Output "UI gate exit: $code"
    exit $code
} finally {
    Unregister-ScheduledTask -TaskName $taskName -Confirm:$false -ErrorAction SilentlyContinue
    Remove-Item -LiteralPath $worker -Force -ErrorAction SilentlyContinue
}
