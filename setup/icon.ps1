param([switch]$Installer)
$output = if ($Installer) { "$PSScriptRoot\installer.ico" } else { "$PSScriptRoot\..\app\shield.ico" }
Add-Type -AssemblyName System.Drawing
$sizes=16,20,24,32,40,48,64,96,128,256
$buf=[IO.MemoryStream]::new()
$ico=[IO.BinaryWriter]::new($buf)
$ico.Write([uint16]0);$ico.Write([uint16]1);$ico.Write([uint16]$sizes.Count)
$frames=[IO.MemoryStream]::new()
foreach($n in $sizes){
 $img=[Drawing.Bitmap]::new(($n*4),($n*4))
 $g=[Drawing.Graphics]::FromImage($img)
 $g.SmoothingMode='AntiAlias';$g.ScaleTransform($n/64,$n/64)
 $rect=[Drawing.Drawing2D.GraphicsPath]::new()
 $rect.AddArc(0,0,108,108,180,90);$rect.AddArc(148,0,108,108,270,90);$rect.AddArc(148,148,108,108,0,90);$rect.AddArc(0,148,108,108,90,90);$rect.CloseFigure()
 $grad=[Drawing.Drawing2D.LinearGradientBrush]::new([Drawing.Point]::new(44,0),[Drawing.Point]::new(208,256),[Drawing.Color]::FromArgb(86,86,86),[Drawing.Color]::FromArgb(5,5,5))
 $g.FillPath($grad,$rect)
 $shield=[Drawing.Drawing2D.GraphicsPath]::new()
 $shield.AddBezier(128,36,151,48,177,57,205,64)
 $shield.AddBezier(205,64,205,144,195,187,128,222)
 $shield.AddBezier(128,222,61,187,51,144,51,64)
 $shield.AddBezier(51,64,79,57,105,48,128,36)
 $g.FillPath([Drawing.Brushes]::White,$shield)
 if($Installer){
  $g.FillEllipse([Drawing.Brushes]::Black,0,96,160,160)
  $blue=[Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(0,120,235))
  $g.FillEllipse($blue,8,104,144,144)
  $pen=[Drawing.Pen]::new([Drawing.Color]::White,14)
  $pen.StartCap='Round';$pen.EndCap='Round';$pen.LineJoin='Round'
  $g.DrawLine($pen,80,132,80,186)
  $g.DrawLines($pen,[Drawing.Point[]]@([Drawing.Point]::new(54,162),[Drawing.Point]::new(80,188),[Drawing.Point]::new(106,162)))
  $g.DrawLine($pen,47,211,113,211)
  $pen.Dispose();$blue.Dispose()
 }
 $g.Dispose();$grad.Dispose();$shield.Dispose();$rect.Dispose()
 $dst=[Drawing.Bitmap]::new($n,$n);$g=[Drawing.Graphics]::FromImage($dst)
 $g.InterpolationMode='HighQualityBicubic';$g.PixelOffsetMode='HighQuality';$g.DrawImage($img,0,0,$n,$n);$g.Dispose()
 $pos=$frames.Length
 $bytes=[IO.MemoryStream]::new();$dst.Save($bytes,[Drawing.Imaging.ImageFormat]::Png)
 if(!$Installer -and $n -eq 256){[IO.File]::WriteAllBytes("$PSScriptRoot\..\app\shield.png",$bytes.ToArray())}
 $ico.Write([byte]($n%256));$ico.Write([byte]($n%256));$ico.Write([uint16]0);$ico.Write([uint16]1);$ico.Write([uint16]32)
 $ico.Write([uint32]$bytes.Length);$ico.Write([uint32](6+16*$sizes.Count+$pos))
 $bytes.WriteTo($frames);$bytes.Dispose();$img.Dispose();$dst.Dispose()
}
$frames.WriteTo($buf);[IO.File]::WriteAllBytes($output,$buf.ToArray());$ico.Dispose();$frames.Dispose()
