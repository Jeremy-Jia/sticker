param([Parameter(Mandatory)][string]$Destination)

Add-Type -AssemblyName System.Drawing
$images = foreach ($size in @(16, 32, 48, 256)) {
    $bitmap = [Drawing.Bitmap]::new($size, $size)
    $graphics = [Drawing.Graphics]::FromImage($bitmap)
    $graphics.SmoothingMode = [Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $graphics.ScaleTransform($size / 64.0, $size / 64.0)
    $background = [Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(25, 32, 27))
    $paper = [Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(200, 235, 152))
    $fold = [Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(163, 200, 111))
    $pen = [Drawing.Pen]::new([Drawing.Color]::FromArgb(39, 65, 39), 3.0)
    $pen.StartCap = $pen.EndCap = [Drawing.Drawing2D.LineCap]::Round
    $base = [Drawing.Drawing2D.GraphicsPath]::new()
    $base.AddArc(1, 1, 28, 28, 180, 90)
    $base.AddArc(35, 1, 28, 28, 270, 90)
    $base.AddArc(35, 35, 28, 28, 0, 90)
    $base.AddArc(1, 35, 28, 28, 90, 90)
    $base.CloseFigure()
    $graphics.FillPath($background, $base)
    $graphics.FillPolygon($paper, [Drawing.Point[]]@([Drawing.Point]::new(17,13),[Drawing.Point]::new(49,13),
        [Drawing.Point]::new(49,39),[Drawing.Point]::new(38,51),[Drawing.Point]::new(17,51)))
    $graphics.FillPolygon($fold, [Drawing.Point[]]@([Drawing.Point]::new(38,39),[Drawing.Point]::new(49,39),[Drawing.Point]::new(38,51)))
    $graphics.DrawLine($pen, 24, 24, 41, 24)
    $graphics.DrawLine($pen, 24, 32, 37, 32)
    $stream = [IO.MemoryStream]::new()
    $bitmap.Save($stream, [Drawing.Imaging.ImageFormat]::Png)
    [pscustomobject]@{ Size = $size; Bytes = $stream.ToArray() }
    foreach ($object in @($stream,$base,$pen,$fold,$paper,$background,$graphics,$bitmap)) { $object.Dispose() }
}
$writer = [IO.BinaryWriter]::new([IO.File]::Create($Destination))
try {
    $writer.Write([uint16]0)
    $writer.Write([uint16]1)
    $writer.Write([uint16]$images.Count)
    $offset = 6 + 16 * $images.Count
    foreach ($image in $images) {
        $writer.Write([byte]($image.Size % 256))
        $writer.Write([byte]($image.Size % 256))
        $writer.Write([uint16]0)
        $writer.Write([uint16]1)
        $writer.Write([uint16]32)
        $writer.Write([uint32]$image.Bytes.Length)
        $writer.Write([uint32]$offset)
        $offset += $image.Bytes.Length
    }
    foreach ($image in $images) { $writer.Write([byte[]]$image.Bytes) }
}
finally { $writer.Dispose() }
