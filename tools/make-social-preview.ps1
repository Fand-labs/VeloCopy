# Gera site\assets\social-preview.png (1280x640) - imagem de preview do projeto.
# Uso: powershell -ExecutionPolicy Bypass -File tools\make-social-preview.ps1
Add-Type -AssemblyName System.Drawing
$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $PSScriptRoot
$out = Join-Path $root 'site\assets\social-preview.png'
New-Item -ItemType Directory (Split-Path $out) -Force | Out-Null

$w = 1280; $h = 640
$bmp = New-Object Drawing.Bitmap($w, $h)
$g = [Drawing.Graphics]::FromImage($bmp)
$g.SmoothingMode = [Drawing.Drawing2D.SmoothingMode]::AntiAlias
$g.TextRenderingHint = [Drawing.Text.TextRenderingHint]::AntiAliasGridFit

# fundo grafite com gradiente
$rect = New-Object Drawing.Rectangle(0, 0, $w, $h)
$bg = New-Object Drawing.Drawing2D.LinearGradientBrush($rect, [Drawing.Color]::FromArgb(255, 30, 31, 36), [Drawing.Color]::FromArgb(255, 14, 14, 16), 90)
$g.FillRectangle($bg, $rect)
# brilho vermelho no canto
$glow = New-Object Drawing.Drawing2D.GraphicsPath
$glow.AddEllipse(760, -220, 900, 560)
$glowBrush = New-Object Drawing.Drawing2D.PathGradientBrush($glow)
$glowBrush.CenterColor = [Drawing.Color]::FromArgb(70, 229, 72, 77)
$glowBrush.SurroundColors = @([Drawing.Color]::FromArgb(0, 229, 72, 77))
$g.FillPath($glowBrush, $glow)

# quadrado com "V"
$s = 200; $x = 96; $y = 96
$r = [int]($s * 0.2)
$p = New-Object Drawing.Drawing2D.GraphicsPath
$d = $r * 2; $x2 = $x + $s - 1; $y2 = $y + $s - 1
$p.AddArc($x, $y, $d, $d, 180, 90); $p.AddArc($x2 - $d, $y, $d, $d, 270, 90)
$p.AddArc($x2 - $d, $y2 - $d, $d, $d, 0, 90); $p.AddArc($x, $y2 - $d, $d, $d, 90, 90)
$p.CloseFigure()
$box = New-Object Drawing.SolidBrush([Drawing.Color]::FromArgb(255, 26, 27, 31))
$g.FillPath($box, $p)
$pen = New-Object Drawing.Pen([Drawing.Color]::FromArgb(255, 229, 72, 77), ($s * 0.13))
$pen.StartCap = [Drawing.Drawing2D.LineCap]::Round; $pen.EndCap = [Drawing.Drawing2D.LineCap]::Round; $pen.LineJoin = [Drawing.Drawing2D.LineJoin]::Round
$pts = @(
    (New-Object Drawing.PointF([float]($x + $s * 0.29), [float]($y + $s * 0.32))),
    (New-Object Drawing.PointF([float]($x + $s * 0.50), [float]($y + $s * 0.70))),
    (New-Object Drawing.PointF([float]($x + $s * 0.71), [float]($y + $s * 0.32)))
)
$g.DrawLines($pen, $pts)

# textos
$fTitle = New-Object Drawing.Font('Segoe UI', 80, [Drawing.FontStyle]::Bold)
$fSub = New-Object Drawing.Font('Segoe UI', 28)
$fMeta = New-Object Drawing.Font('Segoe UI', 22)
$white = New-Object Drawing.SolidBrush([Drawing.Color]::FromArgb(255, 232, 233, 236))
$gray = New-Object Drawing.SolidBrush([Drawing.Color]::FromArgb(255, 152, 156, 165))
$red = New-Object Drawing.SolidBrush([Drawing.Color]::FromArgb(255, 229, 72, 77))
$dot = [string][char]0xB7
$g.DrawString('VeloCopy', $fTitle, $white, 88, 320)
$g.DrawString('Copia e movimentacao de arquivos em alta velocidade.', $fSub, $gray, 92, 470)
$g.DrawString("Windows 10/11  $dot  x64  $dot  open source (MIT)", $fMeta, $red, 92, 530)

# barra inferior
$bar = New-Object Drawing.Drawing2D.LinearGradientBrush((New-Object Drawing.Rectangle(0, ($h - 6), $w, 6)), [Drawing.Color]::FromArgb(255, 229, 72, 77), [Drawing.Color]::FromArgb(255, 255, 138, 92), 0)
$g.FillRectangle($bar, 0, ($h - 6), $w, 6)

$g.Dispose()
$bmp.Save($out, [Drawing.Imaging.ImageFormat]::Png)
$bmp.Dispose()
Write-Host "gerado: $out"
