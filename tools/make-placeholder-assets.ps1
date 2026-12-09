# Generates neutral placeholder UI assets so the launcher builds and runs
# without the Rockstar store artwork. ASCII only (PS 5.1 reads .ps1 as ANSI).
param([string]$OutDir)
$ErrorActionPreference = 'Stop'
if (-not $OutDir) { $OutDir = Join-Path (Split-Path -Parent $PSScriptRoot) 'assets' }
Add-Type -AssemblyName System.Drawing
New-Item -ItemType Directory -Force $OutDir | Out-Null

function New-Canvas([int]$w, [int]$h, [string]$c1, [string]$c2) {
    $bmp = New-Object System.Drawing.Bitmap($w, $h)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
    $r = New-Object System.Drawing.Rectangle(0, 0, $w, $h)
    $a = [System.Drawing.ColorTranslator]::FromHtml($c1)
    $b = [System.Drawing.ColorTranslator]::FromHtml($c2)
    $br = New-Object System.Drawing.Drawing2D.LinearGradientBrush($r, $a, $b, 45.0)
    $g.FillRectangle($br, $r)
    $br.Dispose()
    return @($bmp, $g)
}

function Save-Jpeg([string]$name, [int]$w, [int]$h, [string]$c1, [string]$c2, [string]$text) {
    $pair = New-Canvas $w $h $c1 $c2
    $bmp = $pair[0]; $g = $pair[1]
    $font = New-Object System.Drawing.Font('Arial', [single]($h / 8), [System.Drawing.FontStyle]::Bold)
    $brush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::White)
    $fmt = New-Object System.Drawing.StringFormat
    $fmt.Alignment = [System.Drawing.StringAlignment]::Center
    $fmt.LineAlignment = [System.Drawing.StringAlignment]::Center
    $g.DrawString($text, $font, $brush, (New-Object System.Drawing.RectangleF(0, 0, $w, $h)), $fmt)
    $path = Join-Path $OutDir $name
    $bmp.Save($path, [System.Drawing.Imaging.ImageFormat]::Jpeg)
    $brush.Dispose(); $font.Dispose(); $g.Dispose(); $bmp.Dispose()
    Write-Output $path
}

function Save-Png([string]$name, [int]$w, [int]$h, [string]$text) {
    $bmp = New-Object System.Drawing.Bitmap($w, $h)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.Clear([System.Drawing.Color]::Transparent)
    $g.TextRenderingHint = [System.Drawing.Text.TextRenderingHint]::AntiAlias
    $font = New-Object System.Drawing.Font('Arial', [single]($h / 3), [System.Drawing.FontStyle]::Bold)
    $brush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(230, 255, 255, 255))
    $fmt = New-Object System.Drawing.StringFormat
    $fmt.Alignment = [System.Drawing.StringAlignment]::Center
    $fmt.LineAlignment = [System.Drawing.StringAlignment]::Center
    $g.DrawString($text, $font, $brush, (New-Object System.Drawing.RectangleF(0, 0, $w, $h)), $fmt)
    $path = Join-Path $OutDir $name
    $bmp.Save($path, [System.Drawing.Imaging.ImageFormat]::Png)
    $brush.Dispose(); $font.Dispose(); $g.Dispose(); $bmp.Dispose()
    Write-Output $path
}

function Save-Ico([string]$name, [int]$size, [string]$c1, [string]$c2, [string]$text) {
    $pair = New-Canvas $size $size $c1 $c2
    $bmp = $pair[0]; $g = $pair[1]
    $font = New-Object System.Drawing.Font('Arial', [single]($size / 3), [System.Drawing.FontStyle]::Bold)
    $brush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::White)
    $fmt = New-Object System.Drawing.StringFormat
    $fmt.Alignment = [System.Drawing.StringAlignment]::Center
    $fmt.LineAlignment = [System.Drawing.StringAlignment]::Center
    $g.DrawString($text, $font, $brush, (New-Object System.Drawing.RectangleF(0, 0, $size, $size)), $fmt)

    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $data = $ms.ToArray()
    $ms.Dispose()
    $path = Join-Path $OutDir $name
    $fs = [System.IO.File]::Create($path)
    $bw = New-Object System.IO.BinaryWriter($fs)
    $bw.Write([uint16]0); $bw.Write([uint16]1); $bw.Write([uint16]1)
    $bw.Write([byte]0); $bw.Write([byte]0); $bw.Write([byte]0); $bw.Write([byte]0)
    $bw.Write([uint16]1); $bw.Write([uint16]32)
    $bw.Write([uint32]$data.Length); $bw.Write([uint32]22)
    $bw.Write($data)
    $bw.Flush(); $bw.Dispose(); $fs.Dispose()
    $brush.Dispose(); $font.Dispose(); $g.Dispose(); $bmp.Dispose()
    Write-Output $path
}

Save-Jpeg 'cover.jpg'  800 450  '#12021f' '#e0447a' 'GTA VI'
Save-Jpeg 'hero.jpg'  1920 1080 '#0a0b1e' '#f26b3a' 'VICE CITY'
Save-Png  'vi-trim.png' 512 512 'VI'
Save-Ico  'vi-original.ico' 256 '#12021f' '#e0447a' 'VI'
Write-Output 'placeholder assets written'
