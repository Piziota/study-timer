# Draws assets/logo.svg at every icon size and saves it as src/app.ico.
# Run it after changing the logo: powershell -ExecutionPolicy Bypass -File tools\make-icon.ps1
# shortcut: understands only the rect and stroked paths the logo uses, extend it if the logo needs more.
param([string]$PreviewFolder)
Add-Type -AssemblyName PresentationCore, WindowsBase
$root = Split-Path $PSScriptRoot
$svg = ([xml][IO.File]::ReadAllText("$root\assets\logo.svg")).svg
$invariant = [Globalization.CultureInfo]::InvariantCulture
function Get-Brush($colour) { New-Object Windows.Media.SolidColorBrush ([Windows.Media.ColorConverter]::ConvertFromString($colour)) }

$images = foreach ($size in 16, 20, 24, 32, 40, 48, 64, 128, 256) {
    $visual = New-Object Windows.Media.DrawingVisual
    $canvas = $visual.RenderOpen()
    $canvas.PushTransform((New-Object Windows.Media.ScaleTransform ($size / 256), ($size / 256)))
    # Thin lines turn grey at small sizes, so they are drawn a little heavier there.
    $weight = if ($size -le 24) { 1.25 } elseif ($size -le 40) { 1.1 } else { 1 }
    foreach ($shape in $svg.ChildNodes) {
        if ($shape.Name -eq 'rect') {
            $rect = New-Object Windows.Rect 0, 0, ([double]$shape.width), ([double]$shape.height)
            $canvas.DrawRoundedRectangle((Get-Brush $shape.fill), $null, $rect, [double]$shape.rx, [double]$shape.rx)
        }
        elseif ($shape.Name -eq 'path') {
            $pen = New-Object Windows.Media.Pen (Get-Brush $shape.stroke), ([double]::Parse($shape.'stroke-width', $invariant) * $weight)
            if ($shape.'stroke-linecap' -eq 'round') { $pen.StartLineCap = 'Round'; $pen.EndLineCap = 'Round'; $pen.LineJoin = 'Round' }
            $canvas.DrawGeometry($null, $pen, [Windows.Media.Geometry]::Parse($shape.d))
        }
    }
    $canvas.Close()
    $bitmap = New-Object Windows.Media.Imaging.RenderTargetBitmap $size, $size, 96, 96, ([Windows.Media.PixelFormats]::Pbgra32)
    $bitmap.Render($visual)
    $encoder = New-Object Windows.Media.Imaging.PngBitmapEncoder
    $encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bitmap))
    $stream = New-Object IO.MemoryStream
    $encoder.Save($stream)
    if ($PreviewFolder) { [IO.File]::WriteAllBytes("$PreviewFolder\logo-$size.png", $stream.ToArray()) }
    [pscustomobject]@{ Size = $size; Bytes = $stream.ToArray() }
}

$writer = New-Object IO.BinaryWriter ([IO.File]::Create("$root\src\app.ico"))
$writer.Write([uint16]0); $writer.Write([uint16]1); $writer.Write([uint16]$images.Count)
$offset = 6 + 16 * $images.Count
foreach ($image in $images) {
    $side = [byte]($image.Size % 256) # 0 means 256
    $writer.Write($side); $writer.Write($side); $writer.Write([uint16]0)
    $writer.Write([uint16]1); $writer.Write([uint16]32)
    $writer.Write([uint32]$image.Bytes.Length); $writer.Write([uint32]$offset)
    $offset += $image.Bytes.Length
}
foreach ($image in $images) { $writer.Write([byte[]]$image.Bytes) }
$writer.Close()
