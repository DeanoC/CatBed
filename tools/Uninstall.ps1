param(
    [string]$InstallDir = (Join-Path $env:LOCALAPPDATA "CatBed")
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$runKey = "HKCU:\\Software\\Microsoft\\Windows\\CurrentVersion\\Run"
if (Test-Path $runKey) {
    Remove-ItemProperty -Path $runKey -Name "CatBed" -ErrorAction SilentlyContinue
}

$startMenu = Join-Path $env:APPDATA "Microsoft\\Windows\\Start Menu\\Programs"
$shortcutPath = Join-Path $startMenu "CatBed.lnk"
if (Test-Path $shortcutPath) {
    Remove-Item $shortcutPath -Force
}

if (Test-Path $InstallDir) {
    Remove-Item $InstallDir -Recurse -Force
}

Write-Host "Uninstalled CatBed"
