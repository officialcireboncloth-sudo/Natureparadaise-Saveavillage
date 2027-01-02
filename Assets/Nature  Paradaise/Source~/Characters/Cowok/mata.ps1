Add-Type -AssemblyName System.Drawing
$d=$PSScriptRoot
function Kanvas{$b=New-Object Drawing.Bitmap 1040,640;$g=[Drawing.Graphics]::FromImage($b);$g.SmoothingMode='AntiAlias';$g.PixelOffsetMode='HighQuality';@($b,$g)}
function Warna($h){New-Object Drawing.SolidBrush ([Drawing.ColorTranslator]::FromHtml($h))}
function Jalur([float[]]$p){$q=New-Object Drawing.Drawing2D.GraphicsPath;$pts=for($i=0;$i -lt $p.Count;$i+=2){New-Object Drawing.PointF $p[$i],$p[$i+1]};$q.AddBeziers([Drawing.PointF[]]$pts);$q.CloseFigure();,$q}
# mata: digambar untuk sisi kanan gambar (x=785), lalu dicerminkan
$b,$g=Kanvas
foreach($s in 1,-1){
 $g.ResetTransform();$g.TranslateTransform(520,385);$g.ScaleTransform($s,1);$g.TranslateTransform(265,0)
 $e=Jalur @(-112,20, -92,-38,-44,-70,10,-70, 66,-70,104,-36,122,-10, 104,34,62,60,8,60, -48,60,-90,46,-112,20)
 $g.FillPath((Warna '#F7F1EA'),$e)
 $st=$g.Save();$g.SetClip($e,'Intersect')
 $g.FillEllipse((Warna '#2A1710'),-62,-70,124,130);$g.FillEllipse((Warna '#6B4023'),-54,-62,108,114);$g.FillEllipse((Warna '#8A5631'),-38,-6,76,54);$g.FillEllipse((Warna '#150B08'),-29,-36,58,62)
 $g.FillPath((New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(70,60,30,25))),(Jalur @(-130,10, -95,-30,-45,-50,10,-50, 66,-50,100,-26,130,6, 130,-40,110,-110,0,-110, -100,-110,-130,-50,-130,10)))
 $g.Restore($st)
 $g.FillEllipse((Warna '#FFFFFF'),(-4*1+2),-46,34,34);$g.FillEllipse((Warna '#FFFFFF'),-28,18,15,15)
 $g.FillPath((Warna '#1E120F'),(Jalur @(-116,24, -98,-44,-48,-84,10,-84, 74,-84,116,-46,142,-22, 124,-20,116,-14,110,-14, 92,-42,58,-64,8,-64, -44,-64,-88,-34,-116,24)))
 $pen=New-Object Drawing.Pen ([Drawing.Color]::FromArgb(150,90,48,34)),6;$pen.StartCap='Round';$pen.EndCap='Round';$g.DrawBezier($pen,-70,52,-30,68,50,70,96,30)
 $pen2=New-Object Drawing.Pen ([Drawing.Color]::FromArgb(110,110,60,42)),6;$pen2.StartCap='Round';$pen2.EndCap='Round';$g.DrawBezier($pen2,-78,-72,-40,-108,50,-112,104,-66)
}
$b.Save("$d\Mata.png")
$b,$g=Kanvas
foreach($s in 1,-1){
 $g.ResetTransform();$g.TranslateTransform(520,190);$g.ScaleTransform($s,1);$g.TranslateTransform(265,0)
 $g.FillPath((Warna '#3A2C28'),(Jalur @(-150,26, -152,2,-146,-20,-132,-26, -60,-44,40,-58,96,-36, 136,-20,158,8,166,34, 128,16,92,8,52,4, -14,0,-80,14,-136,36, -146,38,-150,34,-150,26)))
}
$b.Save("$d\Alis.png")
