# PokeNexus installer builder.
# Publishes a self-contained payload (PokeNexus.exe + ui + data/dat + data/roms
# + dependencies/mgba + 7zr) and the PokeNexus-Setup.exe installer into one
# distribution folder. The Deploy tool copies payload\PokeNexus to the chosen
# install location, so the distribution root is:
#   PokeNexus-Setup.exe   +   payload\PokeNexus\...
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$dist = Join-Path $env:TEMP 'pokenexus-dist'
$app = Join-Path $dist 'payload\PokeNexus'

if (Test-Path $dist) { Remove-Item -Recurse -Force $dist }
New-Item -ItemType Directory -Force -Path (Join-Path $app 'data')  | Out-Null
New-Item -ItemType Directory -Force -Path (Join-Path $app 'dependencies') | Out-Null

Write-Host "== publish app (self-contained) ==" -ForegroundColor Cyan
dotnet publish (Join-Path $root 'src\PokeNexus.App\PokeNexus.App.csproj') -c Release -r win-x64 --self-contained true -o $app --nologo
if ($LASTEXITCODE -ne 0) { throw "app publish failed" }

Write-Host "== copy ui ==" -ForegroundColor Cyan
Copy-Item -Recurse -Force (Join-Path $root 'web\PokeNexus.UI\dist') (Join-Path $app 'ui')

Write-Host "== copy data\dat ==" -ForegroundColor Cyan
Copy-Item -Recurse -Force (Join-Path $root 'data\dat') (Join-Path $app 'data\dat')

Write-Host "== copy representative ROMs (gb/gbc/gba) to data\roms ==" -ForegroundColor Cyan
New-Item -ItemType Directory -Force -Path (Join-Path $app 'data\roms') | Out-Null
foreach ($d in 'gb','gbc','gba') { Copy-Item -Recurse -Force (Join-Path $root "data\test-roms\$d") (Join-Path $app "data\roms\$d") }

Write-Host "== copy dependencies (emulators + prerequisites) ==" -ForegroundColor Cyan
foreach ($d in 'mgba','melonds','azahar','ryujinx','7zr','webview2','vc_redist') {
    Copy-Item -Recurse -Force (Join-Path $root "dependencies\$d") (Join-Path $app "dependencies\$d")
}

Write-Host "== publish installer (single-file) ==" -ForegroundColor Cyan
dotnet publish (Join-Path $root 'tools\Deploy\Deploy.csproj') -c Release -r win-x64 --self-contained true -o $dist --nologo
if ($LASTEXITCODE -ne 0) { throw "installer publish failed" }

Write-Host "== distribution ready ==" -ForegroundColor Green
Write-Host "  $dist"
