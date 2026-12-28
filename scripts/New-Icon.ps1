$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$dest = Join-Path $PSScriptRoot '../src/ReplayDock.App/Assets'
[IO.Directory]::CreateDirectory($dest) | Out-Null
$bitmap = [Drawing.Bitmap]::new(256,256)
$graphics = [Drawing.Graphics]::FromImage($bitmap)
$graphics.SmoothingMode = [Drawing.Drawing2D.SmoothingMode]::AntiAlias
$graphics.Clear([Drawing.Color]::FromArgb(27,29,34))
$pen = [Drawing.Pen]::new([Drawing.Color]::White,12)
$pen.StartCap = [Drawing.Drawing2D.LineCap]::Round
$pen.EndCap = [Drawing.Drawing2D.LineCap]::Round
$graphics.DrawArc($pen,48,48,160,160,212,300)
$graphics.DrawLines($pen,[Drawing.PointF[]]@([Drawing.PointF]::new(56,44),[Drawing.PointF]::new(56,92),[Drawing.PointF]::new(104,92)))
$graphics.DrawLines($pen,[Drawing.PointF[]]@([Drawing.PointF]::new(128,88),[Drawing.PointF]::new(128,132),[Drawing.PointF]::new(164,152)))
$png = [IO.MemoryStream]::new()
$bitmap.Save($png,[Drawing.Imaging.ImageFormat]::Png)
$payload = $png.ToArray()
$file = [IO.File]::Create((Join-Path $dest 'ReplayDock.ico'))
$writer = [IO.BinaryWriter]::new($file)
$writer.Write([UInt16]0);$writer.Write([UInt16]1);$writer.Write([UInt16]1)
$writer.Write([byte]0);$writer.Write([byte]0);$writer.Write([byte]0);$writer.Write([byte]0)
$writer.Write([UInt16]1);$writer.Write([UInt16]32);$writer.Write([UInt32]$payload.Length);$writer.Write([UInt32]22)
$writer.Write($payload)
$writer.Dispose();$png.Dispose();$pen.Dispose();$graphics.Dispose();$bitmap.Dispose()
