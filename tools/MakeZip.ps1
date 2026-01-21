param(
    [string]$Source = (Join-Path $PSScriptRoot "..\\bin\\Release\\net8.0-windows"),
    [string]$OutDir = (Join-Path $PSScriptRoot "out"),
    [string]$Name = "CatBed"
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

if (-not (Test-Path $Source)) {
    throw "Source path not found: $Source"
}

New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
$zipPath = Join-Path $OutDir "$Name.zip"
if (Test-Path $zipPath) {
    Remove-Item $zipPath -Force
}

Compress-Archive -Path (Join-Path $Source "*") -DestinationPath $zipPath
Write-Host "Created $zipPath"
