Add-Type -AssemblyName System.Drawing
$d=$PSScriptRoot
function Kanvas{$b=New-Object Drawing.Bitmap 1040,640;$g=[Drawing.Graphics]::FromImage($b);$g.SmoothingMode='AntiAlias';$g.PixelOffsetMode='HighQuality';@($b,$g)}
function W($h,$a=255){$c=[Drawing.ColorTranslator]::FromHtml($h);New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb($a,$c))}
function Jalur([float[]]$p){$q=New-Object Drawing.Drawing2D.GraphicsPath;$pts=for($i=0;$i -lt $p.Count;$i+=2){New-Object Drawing.PointF $p[$i],$p[$i+1]};$q.AddBeziers([Drawing.PointF[]]$pts);$q.CloseFigure();,$q}
$b,$g=Kanvas
foreach($s in 1,-1){
 $g.ResetTransform();$g.TranslateTransform(520,385);$g.ScaleTransform($s,1);$g.TranslateTransform(212,0);$g.ScaleTransform(1.1,1.1)
 $e=Jalur @(-104,22, -84,-20,-44,-50,8,-52, 58,-52,94,-30,112,-8, 94,24,56,44,8,44, -42,44,-80,38,-104,22)
 $g.FillPath((W '#EFE8E1'),$e);$st=$g.Save();$g.SetClip($e,'Intersect')
 $g.FillEllipse((W '#24150F'),-53,-61,110,110);$g.FillEllipse((W '#4E2E1B'),-47,-55,98,98);$g.FillEllipse((W '#75482A'),-36,-22,76,60)
 for($i=0;$i -lt 40;$i++){$t=$i*[Math]::PI/20;$p=New-Object Drawing.Pen ([Drawing.Color]::FromArgb(70,160,105,62)),2;$g.DrawLine($p,[float](2+22*[Math]::Cos($t)),[float](-6+22*[Math]::Sin($t)),[float](2+43*[Math]::Cos($t)),[float](-6+43*[Math]::Sin($t)))}
 $g.FillEllipse((W '#0E0705'),-20,-28,44,44)
 $g.FillPath((W '#2A1610' 105),(Jalur @(-130,20, -90,-14,-44,-32,8,-33, 58,-33,92,-14,130,8, 130,-40,110,-110,0,-110, -100,-110,-130,-50,-130,20)))
 $g.Restore($st)
 $g.FillEllipse((W '#FFFFFF'),$(if($s -gt 0){6}else{-22}),-36,20,20);$g.FillEllipse((W '#FFFFFF' 170),$(if($s -gt 0){-20}else{12}),12,10,10)
 $g.FillPath((W '#1A0F0C'),(Jalur @(-107,26, -88,-26,-46,-64,8,-66, 64,-66,104,-40,128,-20, 112,-16,106,-10,102,-8, 84,-32,52,-48,8,-48, -42,-46,-82,-18,-107,26)))
 $p=New-Object Drawing.Pen ([Drawing.Color]::FromArgb(200,92,50,36)),7;$p.StartCap='Round';$p.EndCap='Round';$g.DrawBezier($p,-88,36,-40,52,46,54,92,22)
 $p=New-Object Drawing.Pen ([Drawing.Color]::FromArgb(190,112,62,42)),6;$p.StartCap='Round';$p.EndCap='Round';$g.DrawBezier($p,-76,-46,-40,-84,44,-90,100,-54)
}
$b.Save("$d\Mata2.png")
$b,$g=Kanvas;$r=New-Object Random 7
foreach($s in 1,-1){
 $g.ResetTransform();$g.TranslateTransform(520,262);$g.ScaleTransform($s,1);$g.TranslateTransform(212,0);$g.ScaleTransform(1.1,1.1)
 $g.FillPath((W '#33251F'),(Jalur @(-142,26, -148,2,-146,-14,-138,-22, -70,-38,20,-54,82,-44, 120,-34,146,-4,158,28, 122,10,88,2,46,0, -14,0,-80,16,-132,32, -138,34,-142,30,-142,26)))
 for($i=0;$i -lt 90;$i++){$t=$i/90.0;$x=-140+270*$t;$top=-20-34*[Math]::Sin([Math]::PI*[Math]::Min($t*1.15,1))+$(if($t -gt .8){($t-.8)*160}else{0});$len=26+$r.Next(14);$k=.5+1.0*$t;$y=$top+$r.Next(4,26)
  $p=New-Object Drawing.Pen ([Drawing.Color]::FromArgb(255,$(if($i%3){44;}else{74}),$(if($i%3){31}else{53}),$(if($i%3){25}else{43}))),4;$p.StartCap='Round';$p.EndCap='Triangle';$g.DrawLine($p,[float]$x,[float]$y,[float]($x+$len*[Math]::Min($k,1.1)),[float]($y-$len*[Math]::Max(.75-$t*.95,-.25)))}
}
$b.Save("$d\Alis2.png")
