Add-Type -AssemblyName System.Drawing

function Save-IconPng([int]$size, [string]$file) {
  $bmp = New-Object System.Drawing.Bitmap($size, $size)
  $g = [System.Drawing.Graphics]::FromImage($bmp)
  $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
  $g.TextRenderingHint = [System.Drawing.Text.TextRenderingHint]::AntiAliasGridFit
  $g.Clear([System.Drawing.Color]::Transparent)

  $rad = [int]($size * 0.22)
  $d = $rad * 2
  $path = New-Object System.Drawing.Drawing2D.GraphicsPath
  $path.AddArc(0, 0, $d, $d, 180, 90)
  $path.AddArc($size - $d, 0, $d, $d, 270, 90)
  $path.AddArc($size - $d, $size - $d, $d, $d, 0, 90)
  $path.AddArc(0, $size - $d, $d, $d, 90, 90)
  $path.CloseFigure()

  $bg = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 22, 29, 38))
  $g.FillPath($bg, $path)
  $penW = [Math]::Max(1.0, $size * 0.06)
  $pen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 79, 140, 255), [float]$penW)
  $pen.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round
  $g.DrawPath($pen, $path)

  $fontSize = [float]($size * 0.55)
  $font = New-Object System.Drawing.Font("Segoe UI", $fontSize, [System.Drawing.FontStyle]::Bold, [System.Drawing.GraphicsUnit]::Pixel)
  $sf = New-Object System.Drawing.StringFormat
  $sf.Alignment = [System.Drawing.StringAlignment]::Center
  $sf.LineAlignment = [System.Drawing.StringAlignment]::Center
  $brush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::White)
  $rect = New-Object System.Drawing.RectangleF(0, [float](-$size * 0.04), [float]$size, [float]$size)
  $g.DrawString("S", $font, $brush, $rect, $sf)
  $g.Dispose()

  $bmp.Save($file, [System.Drawing.Imaging.ImageFormat]::Png)
  $bmp.Dispose()
}

$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$tmp = Join-Path ([System.IO.Path]::GetTempPath()) ("sboxicon_" + [Guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Path $tmp | Out-Null

$sizes = @(16, 32, 48, 64)
$files = @()
for ($i = 0; $i -lt $sizes.Count; $i++) {
  $f = Join-Path $tmp ("i" + $i + ".png")
  Save-IconPng $sizes[$i] $f
  $files += $f
}

$datas = @()
foreach ($f in $files) { $datas += ,([System.IO.File]::ReadAllBytes($f)) }

$out = New-Object System.IO.MemoryStream
$bw = New-Object System.IO.BinaryWriter($out)
$bw.Write([UInt16]0)
$bw.Write([UInt16]1)
$bw.Write([UInt16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
  $len = $datas[$i].Length
  $bw.Write([byte]($sizes[$i] % 256))
  $bw.Write([byte]($sizes[$i] % 256))
  $bw.Write([byte]0)
  $bw.Write([byte]0)
  $bw.Write([UInt16]1)
  $bw.Write([UInt16]32)
  $bw.Write([UInt32]$len)
  $bw.Write([UInt32]$offset)
  $offset += $len
}
foreach ($d in $datas) { $bw.Write([byte[]]$d) }
$bw.Flush()
$dest = Join-Path $here "app.ico"
[System.IO.File]::WriteAllBytes($dest, $out.ToArray())
Remove-Item -Recurse -Force $tmp
Write-Host ("icon written: " + $dest + " (" + $out.Length + " bytes)")
