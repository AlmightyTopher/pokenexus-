# Incremental PokeNexus USB updater.
#
# Finds a PokeNexus USB by volume label (POKENEXUS) and release metadata, compares
# SHA-256 hashes, copies only new/changed release files through temporary files,
# keeps rollback copies, journals every operation, and never touches ROMs, saves,
# emulator portable state, the WebView2 profile, logs, or unknown files.
#
# Usage:
#   pwsh tools\Update-PokeNexusUsb.ps1 -PlanOnly
#   pwsh tools\Update-PokeNexusUsb.ps1 -Drive I:
#   pwsh tools\Update-PokeNexusUsb.ps1 -Drive I: -Package artifacts\release\0.4.0-beta2
#   pwsh tools\Update-PokeNexusUsb.ps1 -Drive I: -Rollback last
#   pwsh tools\Update-PokeNexusUsb.ps1 -Drive I: -Resume
[CmdletBinding()]
param(
    [string]$Drive,
    [string]$Package,
    [switch]$PlanOnly,
    [switch]$Resume,
    [switch]$Force,
    [string]$Rollback,
    [int]$FailAfter = 0
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'PokeNexusRelease.Common.ps1')

$repo = Get-PokeNexusRepoRoot
$usb = Resolve-PokeNexusUsb -Drive $Drive
Write-Output "PokeNexus USB: $($usb.root) [$($usb.label), $($usb.fileSystem), free $([math]::Round($usb.free/1GB,2)) GB]"

if (-not [string]::IsNullOrWhiteSpace($Rollback)) {
    $result = Invoke-PokeNexusUsbRollback -UsbRoot $usb.root -TransactionId $Rollback
    Write-Output "Rollback complete: $($result.transactionId)"
    Write-Output "Log: $($result.logPath)"
    exit 0
}

if ([string]::IsNullOrWhiteSpace($Package)) {
    $version = Get-PokeNexusVersion -RepoRoot $repo
    $Package = Join-Path $repo "artifacts\release\$version"
}
if (-not (Test-Path -LiteralPath $Package)) { throw "Release package not found: $Package" }
$Package = ConvertTo-PokeNexusRoot -Path $Package

$pkgManifest = Read-PokeNexusManifest -Path (Join-Path $Package 'payload\release\release-manifest.json')
if ($null -eq $pkgManifest) { throw "No release manifest in package: $Package" }
Write-Output "Package: $($pkgManifest.version) ($($pkgManifest.buildId))"

if ($PlanOnly) {
    $plan = Invoke-PokeNexusUsbUpdate -PackageRoot $Package -UsbRoot $usb.root -PlanOnly
    exit 0
}

$result = Invoke-PokeNexusUsbUpdate -PackageRoot $Package -UsbRoot $usb.root -Resume:$Resume -Force:$Force -FailAfter $FailAfter
if ($result.copied -eq 0 -and $result.skipped -gt 0) {
    Write-Output "Already up to date: $($result.toVersion) ($($result.skipped) files unchanged, 0 bytes copied)."
} else {
    Write-Output "Updated $($result.fromVersion) -> $($result.toVersion)"
    Write-Output "  copied : $($result.copied) files, $([math]::Round($result.copiedBytes/1MB,2)) MB"
    Write-Output "  skipped: $($result.skipped) files, $([math]::Round($result.skippedBytes/1MB,2)) MB"
}
if ($result.transactionId) { Write-Output "Transaction: $($result.transactionId)" }
if ($result.logPath) { Write-Output "Log: $($result.logPath)" }
