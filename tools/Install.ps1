param(
    [string]$Source = (Join-Path $PSScriptRoot "..\\bin\\Release\\net8.0-windows"),
    [string]$InstallDir = (Join-Path $env:LOCALAPPDATA "CatBed"),
    [switch]$AutoStart
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

if (-not (Test-Path $Source)) {
    throw "Source path not found: $Source"
}

New-Item -ItemType Directory -Force -Path $InstallDir | Out-Null
Copy-Item -Path (Join-Path $Source "*") -Destination $InstallDir -Recurse -Force

$exePath = Join-Path $InstallDir "CatBed.exe"
if (-not (Test-Path $exePath)) {
    throw "CatBed.exe not found in $InstallDir"
}

$startMenu = Join-Path $env:APPDATA "Microsoft\\Windows\\Start Menu\\Programs"
$shortcutPath = Join-Path $startMenu "CatBed.lnk"
$shell = New-Object -ComObject WScript.Shell
$shortcut = $shell.CreateShortcut($shortcutPath)
$shortcut.TargetPath = $exePath
$shortcut.WorkingDirectory = $InstallDir
$shortcut.Save()

if ($AutoStart) {
    $runKey = "HKCU:\\Software\\Microsoft\\Windows\\CurrentVersion\\Run"
    New-Item -Path $runKey -Force | Out-Null
    New-ItemProperty -Path $runKey -Name "CatBed" -Value "`"$exePath`"" -PropertyType String -Force | Out-Null
}

Write-Host "Installed to $InstallDir"
