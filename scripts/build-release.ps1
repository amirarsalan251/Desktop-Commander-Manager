param([string]$Runtime = "win-x64")
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$out = Join-Path $root "release\$Runtime"
if (Test-Path $out) { Remove-Item $out -Recurse -Force }
dotnet restore (Join-Path $root "src\DesktopCommanderManager.csproj")
dotnet publish (Join-Path $root "src\DesktopCommanderManager.csproj") -c Release -r $Runtime --self-contained true -p:PublishSingleFile=true -o $out
Write-Host "Release created at: $out"
