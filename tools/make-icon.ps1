# Gera src\Assets\velocopy.ico (vários tamanhos, entradas PNG).
# Uso: powershell -ExecutionPolicy Bypass -File tools\make-icon.ps1
Add-Type -AssemblyName System.Drawing
$ErrorActionPreference = "Stop"

$out = Join-Path (Split-Path -Parent $PSScriptRoot) 'src\Assets\velocopy.ico'
New-Item -ItemType Directory (Split-Path $out) -Force | Out-Null

$sizes = 16, 24, 32, 48, 64, 128, 256
$entries = @()

foreach ($s in $sizes) {
    $bmp = New-Object Drawing.Bitmap($s, $s)
    $g = [Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.Clear([Drawing.Color]::Transparent)

    # fundo arredondado
    $r = [Math]::Max(2, [int]($s * 0.20))
    $path = New-Object Drawing.Drawing2D.GraphicsPath
    $d = $r * 2; $w = $s - 1; $h = $s - 1
    $path.AddArc(0, 0, $d, $d, 180, 90)
    $path.AddArc($w - $d, 0, $d, $d, 270, 90)
    $path.AddArc($w - $d, $h - $d, $d, $d, 0, 90)
    $path.AddArc(0, $h - $d, $d, $d, 90, 90)
    $path.CloseFigure()
    $bg = New-Object Drawing.SolidBrush([Drawing.Color]::FromArgb(255, 26, 27, 31))
    $g.FillPath($bg, $path)

    # "V" vermelho
    $pen = New-Object Drawing.Pen([Drawing.Color]::FromArgb(255, 229, 72, 77), [Math]::Max(1.5, $s * 0.13))
    $pen.StartCap = [Drawing.Drawing2D.LineCap]::Round
    $pen.EndCap = [Drawing.Drawing2D.LineCap]::Round
    $pen.LineJoin = [Drawing.Drawing2D.LineJoin]::Round
    $pts = @(
        (New-Object Drawing.PointF([float]($s * 0.29), [float]($s * 0.32))),
        (New-Object Drawing.PointF([float]($s * 0.50), [float]($s * 0.70))),
        (New-Object Drawing.PointF([float]($s * 0.71), [float]($s * 0.32)))
    )
    $g.DrawLines($pen, $pts)
    $g.Dispose()

    $ms = New-Object IO.MemoryStream
    $bmp.Save($ms, [Drawing.Imaging.ImageFormat]::Png)
    $entries += , @($s, $ms.ToArray())
    $bmp.Dispose()
}

$fs = [IO.File]::Create($out)
$bw = New-Object IO.BinaryWriter($fs)
$bw.Write([UInt16]0); $bw.Write([UInt16]1); $bw.Write([UInt16]$entries.Count)
$offset = 6 + 16 * $entries.Count
foreach ($e in $entries) {
    $sz = $e[0]; $data = $e[1]
    $dim = if ($sz -ge 256) { 0 } else { $sz }
    $bw.Write([byte]$dim); $bw.Write([byte]$dim)
    $bw.Write([byte]0); $bw.Write([byte]0)
    $bw.Write([UInt16]1); $bw.Write([UInt16]32)
    $bw.Write([UInt32]$data.Length); $bw.Write([UInt32]$offset)
    $offset += $data.Length
}
foreach ($e in $entries) { $bw.Write($e[1]) }
$bw.Close()
Write-Host "ico gerado: $out"
