Add-Type -AssemblyName System.Drawing
$icon=[IO.BinaryWriter]::new([IO.File]::Create("$PSScriptRoot\coach.ico"))
$icon.Write([int16]0);$icon.Write([int16]1)
$sizes=@(16,24,32,48,64,128,256)
$icon.Write([int16]$sizes.Count)
$offset=6+$sizes.Count*16
$streams=@()
foreach ($size in $sizes) {
$b=[Drawing.Bitmap]::new($size,$size)
$g=[Drawing.Graphics]::FromImage($b)
$g.SmoothingMode='AntiAlias'
$g.ScaleTransform($size/64.0,$size/64.0)
$g.FillEllipse([Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml("#152527")),0,0,64,64)
$ink=[Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml("#8AE5C3"))
$pen=[Drawing.Pen]::new($ink,2.4)
$g.DrawPolygon($pen,[Drawing.Point[]]@([Drawing.Point]::new(32,4),[Drawing.Point]::new(56,32),[Drawing.Point]::new(32,60),[Drawing.Point]::new(8,32)))
$g.DrawBezier($pen,4,32,20,13,44,13,60,32)
$g.DrawBezier($pen,4,32,20,51,44,51,60,32)
$g.FillPolygon($ink,[Drawing.Point[]]@([Drawing.Point]::new(32,10),[Drawing.Point]::new(36,28),[Drawing.Point]::new(50,32),[Drawing.Point]::new(36,36),[Drawing.Point]::new(32,54),[Drawing.Point]::new(28,36),[Drawing.Point]::new(14,32),[Drawing.Point]::new(28,28)))
$g.FillEllipse([Drawing.Brushes]::Black,29,29,6,6)
$ms=[IO.MemoryStream]::new();$b.Save($ms,[Drawing.Imaging.ImageFormat]::Png)
$icon.Write([byte]($size%256));$icon.Write([byte]($size%256));$icon.Write([int16]0);$icon.Write([int16]1);$icon.Write([int16]32)
$icon.Write([int32]$ms.Length);$icon.Write([int32]$offset);$offset+=$ms.Length
$streams+=@($ms)
$g.Dispose();$b.Dispose()
}
foreach($ms in $streams){$icon.Write($ms.ToArray());$ms.Dispose()}
$icon.Dispose()
