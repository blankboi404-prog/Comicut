Add-Type -AssemblyName System.Drawing
$directory = Join-Path $PSScriptRoot '../ComicCut.App/Assets'
[System.IO.Directory]::CreateDirectory($directory) | Out-Null
$bitmap = [System.Drawing.Bitmap]::new(256,256)
$g = [System.Drawing.Graphics]::FromImage($bitmap)
$g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
$path = [System.Drawing.Drawing2D.GraphicsPath]::new()
$path.AddArc(12,12,64,64,180,90); $path.AddArc(180,12,64,64,270,90)
$path.AddArc(180,180,64,64,0,90); $path.AddArc(12,180,64,64,90,90); $path.CloseFigure()
$g.FillPath([System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(255,30,27,49)), $path)
$pen = [System.Drawing.Pen]::new([System.Drawing.Color]::FromArgb(255,173,148,255), 13)
$pen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
$pen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
$pen.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round
$g.DrawLines($pen, [System.Drawing.Point[]]@([System.Drawing.Point]::new(55,107),[System.Drawing.Point]::new(55,55),[System.Drawing.Point]::new(111,55)))
$g.DrawLines($pen, [System.Drawing.Point[]]@([System.Drawing.Point]::new(201,149),[System.Drawing.Point]::new(201,201),[System.Drawing.Point]::new(145,201)))
$g.DrawLines($pen, [System.Drawing.Point[]]@([System.Drawing.Point]::new(74,166),[System.Drawing.Point]::new(113,103),[System.Drawing.Point]::new(144,129),[System.Drawing.Point]::new(182,79)))
$memory = [System.IO.MemoryStream]::new()
$bitmap.Save($memory,[System.Drawing.Imaging.ImageFormat]::Png)
$bytes = $memory.ToArray()
[System.IO.File]::WriteAllBytes((Join-Path $directory 'ComicCut.png'), $bytes)
$file = [System.IO.File]::Create((Join-Path $directory 'ComicCut.ico'))
$writer = [System.IO.BinaryWriter]::new($file)
$writer.Write([UInt16]0); $writer.Write([UInt16]1); $writer.Write([UInt16]1)
$writer.Write([Byte]0); $writer.Write([Byte]0); $writer.Write([Byte]0); $writer.Write([Byte]0)
$writer.Write([UInt16]1); $writer.Write([UInt16]32); $writer.Write([Int32]$bytes.Length); $writer.Write([Int32]22); $writer.Write($bytes)
$writer.Dispose(); $memory.Dispose(); $pen.Dispose(); $path.Dispose(); $g.Dispose(); $bitmap.Dispose()
