param(
    [string]$PngPath = (Join-Path $PSScriptRoot "..\\Assets\\catbed.png"),
    [string]$IcoPath = (Join-Path $PSScriptRoot "..\\Assets\\catbed.ico"),
    [int]$Size = 256
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

if (-not (Test-Path $PngPath)) {
    throw "PNG not found: $PngPath"
}

Add-Type -AssemblyName System.Drawing

$src = [System.Drawing.Image]::FromFile($PngPath)
try {
    $bmp = New-Object System.Drawing.Bitmap $Size, $Size
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.Clear([System.Drawing.Color]::Transparent)
    $g.DrawImage($src, 0, 0, $Size, $Size)
    $g.Dispose()

    $pngStream = New-Object System.IO.MemoryStream
    $bmp.Save($pngStream, [System.Drawing.Imaging.ImageFormat]::Png)
    $pngBytes = $pngStream.ToArray()
    $pngStream.Dispose()
    $bmp.Dispose()

    $dirInfo = [System.IO.DirectoryInfo]::new([System.IO.Path]::GetDirectoryName($IcoPath))
    if (-not $dirInfo.Exists) { $dirInfo.Create() | Out-Null }

    $fs = [System.IO.File]::Open($IcoPath, [System.IO.FileMode]::Create, [System.IO.FileAccess]::Write)
    $bw = New-Object System.IO.BinaryWriter $fs

    # ICONDIR
    $bw.Write([UInt16]0)   | Out-Null
    $bw.Write([UInt16]1)   | Out-Null
    $bw.Write([UInt16]1)   | Out-Null

    # ICONDIRENTRY
    $bw.Write([Byte]0)     | Out-Null # width (0 == 256)
    $bw.Write([Byte]0)     | Out-Null # height (0 == 256)
    $bw.Write([Byte]0)     | Out-Null # color count
    $bw.Write([Byte]0)     | Out-Null # reserved
    $bw.Write([UInt16]1)   | Out-Null # planes
    $bw.Write([UInt16]32)  | Out-Null # bit count
    $bw.Write([UInt32]$pngBytes.Length) | Out-Null
    $bw.Write([UInt32]22)  | Out-Null # image offset

    $bw.Write($pngBytes) | Out-Null
    $bw.Flush()
    $bw.Dispose()
    $fs.Dispose()
}
finally {
    $src.Dispose()
}

Write-Host "Wrote $IcoPath"
