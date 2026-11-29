# Regenerates wintools.ico (blue rounded square + white wrench) from the approved SVG design.
# Run with Windows PowerShell (WPF needs STA):  powershell -File WinTools\Assets\make-icon.ps1
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationCore, WindowsBase
$out = Join-Path $PSScriptRoot 'wintools.ico'

# same path as the mockup (24-unit glyph placed at translate(5 5) scale(0.9167) in a 32-unit square)
$wrench = 'M14.7 6.3a1 1 0 0 0 0 1.4l1.6 1.6a1 1 0 0 0 1.4 0l3.77-3.77a6 6 0 0 1-7.94 7.94l-6.91 6.91a2.12 2.12 0 0 1-3-3l6.91-6.91a6 6 0 0 1 7.94-7.94l-3.76 3.76z'
$sizes = 16, 20, 24, 32, 48, 64, 256
$frames = @()

foreach ($s in $sizes) {
    $k = $s / 32.0
    $visual = New-Object System.Windows.Media.DrawingVisual
    $dc = $visual.RenderOpen()
    $blue = New-Object System.Windows.Media.SolidColorBrush ([System.Windows.Media.Color]::FromRgb(0x2F, 0x6B, 0xFF))
    $dc.DrawRoundedRectangle($blue, $null, (New-Object System.Windows.Rect 0, 0, $s, $s), (8 * $k), (8 * $k))

    $geo = [System.Windows.Media.Geometry]::Parse($wrench).Clone()
    $t = New-Object System.Windows.Media.TransformGroup
    $t.Children.Add((New-Object System.Windows.Media.ScaleTransform (0.9167 * $k), (0.9167 * $k)))
    $t.Children.Add((New-Object System.Windows.Media.TranslateTransform (5 * $k), (5 * $k)))
    $geo.Transform = $t
    $stroke = if ($s -le 20) { 3.0 } else { 2.3 } # thicker at tray size so it stays legible
    $pen = New-Object System.Windows.Media.Pen ([System.Windows.Media.Brushes]::White), ($stroke * 0.9167 * $k)
    $pen.StartLineCap = 'Round'; $pen.EndLineCap = 'Round'; $pen.LineJoin = 'Round'
    $dc.DrawGeometry($null, $pen, $geo)
    $dc.Close()

    $rtb = New-Object System.Windows.Media.Imaging.RenderTargetBitmap $s, $s, 96, 96, ([System.Windows.Media.PixelFormats]::Pbgra32)
    $rtb.Render($visual)
    $ms = New-Object System.IO.MemoryStream
    if ($s -ge 256) {
        $enc = New-Object System.Windows.Media.Imaging.PngBitmapEncoder
        $enc.Frames.Add([System.Windows.Media.Imaging.BitmapFrame]::Create($rtb))
        $enc.Save($ms)
    }
    else {
        # small sizes as classic 32bpp DIB: some loaders misread PNG frames
        $bgra = New-Object System.Windows.Media.Imaging.FormatConvertedBitmap $rtb, ([System.Windows.Media.PixelFormats]::Bgra32), $null, 0
        $px = New-Object byte[] ($s * $s * 4)
        $bgra.CopyPixels($px, $s * 4, 0)
        $mask = [int]([math]::Ceiling($s / 32.0) * 4) * $s
        $w = New-Object System.IO.BinaryWriter $ms
        $w.Write([UInt32]40); $w.Write([Int32]$s); $w.Write([Int32](2 * $s)); $w.Write([UInt16]1); $w.Write([UInt16]32)
        $w.Write([UInt32]0); $w.Write([UInt32]($s * $s * 4 + $mask)); $w.Write([Int32]0); $w.Write([Int32]0); $w.Write([UInt32]0); $w.Write([UInt32]0)
        for ($y = $s - 1; $y -ge 0; $y--) { $w.Write($px, $y * $s * 4, $s * 4) } # DIB rows are bottom-up
        $w.Write((New-Object byte[] $mask))
        $w.Flush()
    }
    $frames += , $ms.ToArray()
}

$bw = New-Object System.IO.BinaryWriter ([System.IO.File]::Create($out))
$bw.Write([UInt16]0); $bw.Write([UInt16]1); $bw.Write([UInt16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $b = if ($sizes[$i] -ge 256) { 0 } else { $sizes[$i] }
    $bw.Write([byte]$b); $bw.Write([byte]$b); $bw.Write([byte]0); $bw.Write([byte]0)
    $bw.Write([UInt16]1); $bw.Write([UInt16]32)
    $bw.Write([UInt32]$frames[$i].Length); $bw.Write([UInt32]$offset)
    $offset += $frames[$i].Length
}
foreach ($f in $frames) { $bw.Write($f) }
$bw.Close()
"wrote $out"
