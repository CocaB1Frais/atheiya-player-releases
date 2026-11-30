<#
  Dessine le logo d'Atheiya Player (l'arche) et écrit src/AtheiyaPlayer.App/Assets/AppIcon.ico et Logo.png.
  Dessiné en code pour ne dépendre d'aucun outil : formes sur une grille de 256, rendues en 1024 puis réduites (bords lisses).
  Usage : .\tools\make-icon.ps1
#>
Add-Type -AssemblyName System.Drawing
$ErrorActionPreference = 'Stop'
$assets = Join-Path (Split-Path $PSScriptRoot -Parent) 'src\AtheiyaPlayer.App\Assets'
New-Item -ItemType Directory -Force $assets | Out-Null

function Render([int]$size) {
  $ss = 1024; $k = $ss / 256.0
  $big = New-Object System.Drawing.Bitmap $ss, $ss, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
  $g = [System.Drawing.Graphics]::FromImage($big)
  $g.SmoothingMode = 'AntiAlias'; $g.Clear([System.Drawing.Color]::Transparent)
  $g.ScaleTransform($k, $k)
  # fond arrondi, bleu nuit en diagonale
  $r = 58; $d = $r * 2
  $bg = New-Object System.Drawing.Drawing2D.GraphicsPath
  $bg.AddArc(0, 0, $d, $d, 180, 90); $bg.AddArc(256 - $d, 0, $d, $d, 270, 90)
  $bg.AddArc(256 - $d, 256 - $d, $d, $d, 0, 90); $bg.AddArc(0, 256 - $d, $d, $d, 90, 90); $bg.CloseFigure()
  $fill = New-Object System.Drawing.Drawing2D.LinearGradientBrush ([System.Drawing.PointF]::new(0, 0)), ([System.Drawing.PointF]::new(256, 256)), ([System.Drawing.ColorTranslator]::FromHtml('#14183d')), ([System.Drawing.ColorTranslator]::FromHtml('#07081a'))
  $g.FillPath($fill, $bg)
  # arche : bleu, violet, rose
  $arch = New-Object System.Drawing.Drawing2D.GraphicsPath
  $arch.AddLine(60, 196, 60, 128); $arch.AddArc(60, 60, 136, 136, 180, 180); $arch.AddLine(196, 128, 196, 196)
  $grad = New-Object System.Drawing.Drawing2D.LinearGradientBrush ([System.Drawing.PointF]::new(47, 47)), ([System.Drawing.PointF]::new(209, 209)), ([System.Drawing.ColorTranslator]::FromHtml('#7ea4ff')), ([System.Drawing.ColorTranslator]::FromHtml('#ff7ab8'))
  $blend = New-Object System.Drawing.Drawing2D.ColorBlend 3
  $blend.Colors = @([System.Drawing.ColorTranslator]::FromHtml('#7ea4ff'), [System.Drawing.ColorTranslator]::FromHtml('#9a7bff'), [System.Drawing.ColorTranslator]::FromHtml('#ff7ab8'))
  $blend.Positions = @(0.0, 0.55, 1.0); $grad.InterpolationColors = $blend
  $pen = New-Object System.Drawing.Pen $grad, 26; $pen.StartCap = 'Round'; $pen.EndCap = 'Round'; $pen.LineJoin = 'Round'
  $g.DrawPath($pen, $arch)
  # triangle de lecture, blanc, coins arrondis
  $tri = [System.Drawing.PointF[]]@([System.Drawing.PointF]::new(114, 112), [System.Drawing.PointF]::new(114, 166), [System.Drawing.PointF]::new(160, 139))
  $g.FillPolygon([System.Drawing.Brushes]::White, $tri)
  $tp = New-Object System.Drawing.Pen ([System.Drawing.Color]::White), 10; $tp.LineJoin = 'Round'
  $g.DrawPolygon($tp, $tri)
  $g.Dispose()
  $out = New-Object System.Drawing.Bitmap $size, $size, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
  $og = [System.Drawing.Graphics]::FromImage($out); $og.InterpolationMode = 'HighQualityBicubic'; $og.PixelOffsetMode = 'HighQuality'
  $og.DrawImage($big, 0, 0, $size, $size); $og.Dispose(); $big.Dispose()
  return $out
}

$sizes = 16, 20, 24, 32, 40, 48, 64, 128, 256
$pngs = @{}
foreach ($s in $sizes) {
  $bmp = Render $s; $ms = New-Object System.IO.MemoryStream; $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
  $pngs[$s] = $ms.ToArray(); if ($s -eq 256) { $bmp.Save((Join-Path $assets 'Logo.png'), [System.Drawing.Imaging.ImageFormat]::Png) }; $bmp.Dispose()
}
# ICO : en-tête, une entrée par taille, puis les PNG (accepté par Windows depuis Vista)
$ico = New-Object System.IO.MemoryStream; $w = New-Object System.IO.BinaryWriter $ico
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
foreach ($s in $sizes) {
  $w.Write([byte]($s % 256)); $w.Write([byte]($s % 256)); $w.Write([byte]0); $w.Write([byte]0)
  $w.Write([uint16]1); $w.Write([uint16]32); $w.Write([uint32]$pngs[$s].Length); $w.Write([uint32]$offset); $offset += $pngs[$s].Length
}
foreach ($s in $sizes) { $w.Write($pngs[$s]) }
$w.Flush(); [IO.File]::WriteAllBytes((Join-Path $assets 'AppIcon.ico'), $ico.ToArray())
"AppIcon.ico: " + [math]::Round((Get-Item (Join-Path $assets 'AppIcon.ico')).Length / 1KB) + " Ko, Logo.png écrit dans $assets"
