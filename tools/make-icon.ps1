<#
.SYNOPSIS
  Regenerates the sample's original app icon (Assets/AppIcon.png + Assets/AppIcon.ico).

.DESCRIPTION
  Draws a dark tile with a magenta-to-orange ring and a play glyph at 1024 px,
  then downsamples it to every icon size and packs the sizes into a PNG-entry ICO.
  The mark is original artwork made for this sample. Requires Windows (System.Drawing).
#>
[CmdletBinding()]
param(
    [string] $OutDir = (Join-Path $PSScriptRoot '..\Assets')
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

function New-Master {
    $size = 1024
    $bmp = [System.Drawing.Bitmap]::new($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.Clear([System.Drawing.Color]::Transparent)

    # Rounded tile.
    $r = 224
    $tile = [System.Drawing.Drawing2D.GraphicsPath]::new()
    $tile.AddArc(0, 0, $r * 2, $r * 2, 180, 90)
    $tile.AddArc($size - $r * 2, 0, $r * 2, $r * 2, 270, 90)
    $tile.AddArc($size - $r * 2, $size - $r * 2, $r * 2, $r * 2, 0, 90)
    $tile.AddArc(0, $size - $r * 2, $r * 2, $r * 2, 90, 90)
    $tile.CloseFigure()
    $bg = [System.Drawing.Drawing2D.LinearGradientBrush]::new(
        [System.Drawing.Point]::new(0, 0), [System.Drawing.Point]::new(0, $size),
        [System.Drawing.Color]::FromArgb(255, 0x24, 0x12, 0x1E), [System.Drawing.Color]::FromArgb(255, 0x0E, 0x07, 0x0C))
    $g.FillPath($bg, $tile)

    # Soft warm glow along the bottom of the tile.
    $g.SetClip($tile)
    $glowPath = [System.Drawing.Drawing2D.GraphicsPath]::new()
    $glowPath.AddEllipse(-160, 700, $size + 320, 640)
    $glow = [System.Drawing.Drawing2D.PathGradientBrush]::new($glowPath)
    $glow.CenterColor = [System.Drawing.Color]::FromArgb(150, 0xC2, 0x2E, 0x4A)
    $glow.SurroundColors = @([System.Drawing.Color]::FromArgb(0, 0x11, 0x09, 0x0F))
    $g.FillPath($glow, $glowPath)
    $g.ResetClip()

    # Gradient ring.
    $cx = 512; $cy = 500; $outer = 340; $inner = 236
    $ring = [System.Drawing.Drawing2D.GraphicsPath]::new()
    $ring.AddEllipse($cx - $outer, $cy - $outer, $outer * 2, $outer * 2)
    $ring.AddEllipse($cx - $inner, $cy - $inner, $inner * 2, $inner * 2)
    $ring.FillMode = [System.Drawing.Drawing2D.FillMode]::Alternate
    $accent = [System.Drawing.Drawing2D.LinearGradientBrush]::new(
        [System.Drawing.Point]::new($cx - $outer, $cy - $outer), [System.Drawing.Point]::new($cx + $outer, $cy + $outer),
        [System.Drawing.Color]::FromArgb(255, 0xF6, 0x07, 0x99), [System.Drawing.Color]::FromArgb(255, 0xEE, 0x5A, 0x12))
    $g.FillPath($accent, $ring)

    # Play glyph, nudged right so it reads as optically centred.
    $h = 236; $w = [int]($h * 0.88); $px = $cx - [int]($w * 0.40); $py = $cy - [int]($h / 2)
    $play = [System.Drawing.Drawing2D.GraphicsPath]::new()
    $play.AddPolygon([System.Drawing.Point[]]@(
        [System.Drawing.Point]::new($px, $py),
        [System.Drawing.Point]::new($px + $w, $cy),
        [System.Drawing.Point]::new($px, $py + $h)))
    $g.FillPath([System.Drawing.Brushes]::White, $play)

    $g.Dispose()
    return $bmp
}

function Get-PngBytes([System.Drawing.Bitmap] $master, [int] $px) {
    $bmp = [System.Drawing.Bitmap]::new($px, $px, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
    $g.Clear([System.Drawing.Color]::Transparent)
    $g.DrawImage($master, 0, 0, $px, $px)
    $g.Dispose()
    $ms = [System.IO.MemoryStream]::new()
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
    return , $ms.ToArray()
}

New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
$master = New-Master
$sizes = 16, 20, 24, 32, 40, 48, 64, 256
$pngs = @{}
foreach ($s in $sizes) { $pngs[$s] = Get-PngBytes $master $s }

[System.IO.File]::WriteAllBytes((Join-Path $OutDir 'AppIcon.png'), $pngs[256])

# ICO container: ICONDIR + one ICONDIRENTRY per size, each pointing at a PNG blob.
$ms = [System.IO.MemoryStream]::new()
$bw = [System.IO.BinaryWriter]::new($ms)
$bw.Write([uint16]0); $bw.Write([uint16]1); $bw.Write([uint16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
foreach ($s in $sizes) {
    $dim = if ($s -ge 256) { 0 } else { $s }
    $bw.Write([byte]$dim); $bw.Write([byte]$dim); $bw.Write([byte]0); $bw.Write([byte]0)
    $bw.Write([uint16]1); $bw.Write([uint16]32)
    $bw.Write([uint32]$pngs[$s].Length); $bw.Write([uint32]$offset)
    $offset += $pngs[$s].Length
}
foreach ($s in $sizes) { $bw.Write($pngs[$s]) }
$bw.Flush()
[System.IO.File]::WriteAllBytes((Join-Path $OutDir 'AppIcon.ico'), $ms.ToArray())
$master.Dispose()
Write-Host "Wrote AppIcon.png and AppIcon.ico to $OutDir"
