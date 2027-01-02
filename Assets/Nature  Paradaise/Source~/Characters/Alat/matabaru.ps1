# 5 eyes + 5 brows per person, drawn on a straight-on tile .136 wide (2048 px), plus an iris mask for recolouring
Add-Type -AssemblyName System.Drawing
Add-Type -ReferencedAssemblies System.Drawing @"
using System;using System.Drawing;using System.Drawing.Drawing2D;using System.Drawing.Imaging;
public class E{ public float cx,cz,w,hu,hl,tilt,iris,ix,iz,lid,wing;public int lash;public float peak=-.02f,crease=.18f;
 const float K=2048/136f; static PointF P(float x,float y){return new PointF(x*K,y*K);}
 static GraphicsPath Curve(PointF a,PointF b,PointF c,PointF d){var g=new GraphicsPath();g.AddBezier(a,b,c,d);return g;}
 static PointF B(PointF a,PointF b,PointF c,PointF d,float t){float u=1-t;float q=u*u*u,r=3*u*u*t,s=3*u*t*t,v=t*t*t;return new PointF(a.X*q+b.X*r+c.X*s+d.X*v,a.Y*q+b.Y*r+c.Y*s+d.Y*v);}
 public void Draw(string file,string mask){ using(var bmp=new Bitmap(2048,2048))using(var mk=new Bitmap(2048,2048)){ using(var g=Graphics.FromImage(bmp))using(var m=Graphics.FromImage(mk)){ g.SmoothingMode=m.SmoothingMode=SmoothingMode.AntiAlias;m.Clear(Color.Black);
  foreach(int s in new[]{-1,1}){ var M=new Matrix();M.Translate(1024+s*cx*K,1024-(cz-908)*K);M.Scale(s,1);g.Transform=M;m.Transform=M;
   PointF I=P(-w/2,hl*.25f),O=P(w/2,-tilt),U1=P(-w*(.30f-peak),-hu*1.36f),U2=P(w*(.22f+peak),-hu*1.40f-tilt*.5f),L1=P(-w*.25f,hl*1.45f),L2=P(w*.30f,hl*1.45f-tilt*.3f);
   var eye=new GraphicsPath();eye.AddBezier(I,U1,U2,O);eye.AddBezier(O,L2,L1,I);eye.CloseFigure();
   // soft shade around the eye and the crease of the lid
   using(var p=new Pen(Color.FromArgb(26,70,25,10),K*1.5f)){p.LineJoin=LineJoin.Round;g.DrawPath(p,eye);}
   using(var p=new Pen(Color.FromArgb(105,95,40,25),K*.34f)){p.StartCap=p.EndCap=LineCap.Round;float up=hu*crease+lid*.9f;g.DrawBezier(p,P(-w*.36f,-hu*.62f-up*.7f),P(-w*.15f,-hu*1.10f-up),P(w*.20f,-hu*1.18f-up-tilt*.5f),P(w*.47f,-hu*.34f-up*.8f-tilt));}
   var st=g.Save();g.SetClip(eye,CombineMode.Intersect);var mt=m.Save();m.SetClip(eye,CombineMode.Intersect);
   g.Clear(Color.FromArgb(255,246,243,240));
   float R=iris;var c=P(ix*s*0,iz);var box=new RectangleF(c.X-R*K,c.Y-R*K*1.06f,2*R*K,2*R*K*1.06f);
   using(var b=new LinearGradientBrush(new RectangleF(box.X,box.Y-2,box.Width,box.Height+4),Color.FromArgb(255,70,70,70),Color.FromArgb(255,196,196,196),90f))g.FillEllipse(b,box);
   m.FillEllipse(Brushes.White,box);
   var lo=new GraphicsPath();var lb=new RectangleF(c.X-R*K*.72f,c.Y+R*K*.02f,R*K*1.44f,R*K*.98f);lo.AddEllipse(lb);using(var b=new PathGradientBrush(lo)){b.CenterPoint=new PointF(c.X,c.Y+R*K*.66f);b.CenterColor=Color.FromArgb(190,255,255,255);b.SurroundColors=new[]{Color.FromArgb(0,255,255,255)};g.FillPath(b,lo);}
   using(var p=new Pen(Color.FromArgb(235,38,24,20),K*.42f))g.DrawEllipse(p,box.X+K*.2f,box.Y+K*.2f,box.Width-K*.4f,box.Height-K*.4f);
   float pr=R*.47f;g.FillEllipse(new SolidBrush(Color.FromArgb(255,20,13,13)),c.X-pr*K,c.Y-pr*K*1.08f,2*pr*K,2.16f*pr*K);
   // shadow of the lid on the eyeball
   using(var b=new LinearGradientBrush(P(0,-hu*1.15f),P(0,-hu*.05f),Color.FromArgb(150,40,24,34),Color.FromArgb(0,40,24,34)))g.FillRectangle(b,-w*K,-hu*1.14f*K,2*w*K,hu*1.08f*K);
   g.Restore(st);m.Restore(mt);
   // light: same side in both eyes
   float hx=-R*.34f*s;g.FillEllipse(Brushes.White,c.X+(hx-R*.25f)*K,c.Y-R*.62f*K,R*.50f*K,R*.54f*K);g.FillEllipse(new SolidBrush(Color.FromArgb(215,255,255,255)),c.X+(-hx*1.05f-R*.12f)*K,c.Y+R*.34f*K,R*.24f*K,R*.24f*K);
   // upper lid: thin at the nose, thick outside, with a small wing
   int N=40;var q=new PointF[2*N+2];for(int i=0;i<=N;i++){float t=i/(float)N;var a=B(I,U1,U2,O,t);float th=lid*(.16f+.84f*(float)Math.Pow(t,.75))*K;q[i]=new PointF(a.X,a.Y+th*.22f);q[2*N+1-i]=new PointF(a.X+th*.10f*t,a.Y-th*.78f);}
   var dk=Color.FromArgb(255,34,21,20);using(var b=new SolidBrush(dk)){g.FillPolygon(b,q);
    var wg=new GraphicsPath();wg.AddBezier(P(w*.34f,-hu*.60f-tilt*.9f-lid*.5f),P(w*.45f,-hu*.42f-tilt-lid*.3f),P(w*.5f,-tilt-lid*.25f),P(w*.5f+wing,-tilt-wing*.62f));wg.AddBezier(P(w*.5f+wing,-tilt-wing*.62f),P(w*.5f+wing*.4f,-tilt+lid*.25f),P(w*.48f,-tilt+lid*.35f),P(w*.42f,-hu*.18f-tilt));wg.CloseFigure();g.FillPath(b,wg);
    for(int i=0;i<lash;i++){float t=.66f+.30f*i/Math.Max(1,lash-1);var a=B(I,U1,U2,O,t);float l=(1.5f+1.0f*i/Math.Max(1,lash-1))*K,an=(float)(-Math.PI/2+.45+.52*i/Math.Max(1,lash-1));var tip=new PointF(a.X+(float)Math.Cos(an)*l,a.Y-lid*.6f*K+(float)Math.Sin(an)*l);var ls=new GraphicsPath();ls.AddBezier(new PointF(a.X-.42f*K,a.Y-lid*.5f*K),new PointF(a.X+.25f*K,a.Y-lid*.5f*K-l*.25f),new PointF(tip.X-.2f*K,tip.Y+l*.3f),tip);ls.AddBezier(tip,new PointF(tip.X,tip.Y+l*.45f),new PointF(a.X+.75f*K,a.Y-lid*.4f*K-l*.1f),new PointF(a.X+.55f*K,a.Y-lid*.2f*K));ls.CloseFigure();g.FillPath(b,ls);}}
   using(var p=new Pen(Color.FromArgb(120,80,38,30),K*.30f)){p.StartCap=p.EndCap=LineCap.Round;g.DrawBezier(p,O,L2,L1,P(-w*.38f,hl*.62f));}
  }} bmp.Save(file,ImageFormat.Png);mk.Save(mask,ImageFormat.Png);} }
 // brow: points of the middle line with a thickness each
 public static void Brow(string file,float cz,float[] x,float[] y,float[] th){ using(var bmp=new Bitmap(2048,2048)){ using(var g=Graphics.FromImage(bmp)){ g.SmoothingMode=SmoothingMode.AntiAlias;
  foreach(int s in new[]{-1,1}){ var M=new Matrix();M.Translate(1024,1024-(cz-908)*K);M.Scale(s,1);g.Transform=M;int n=x.Length;var a=new PointF[n];var b=new PointF[n];for(int i=0;i<n;i++){a[i]=P(x[i],-y[i]-th[i]/2);b[n-1-i]=P(x[i],-y[i]+th[i]/2);}
   var gp=new GraphicsPath();gp.AddCurve(a,.5f);gp.AddCurve(b,.5f);gp.AddBezier(b[n-1],new PointF(b[n-1].X-1.3f*K,b[n-1].Y-.1f*K),new PointF(a[0].X-1.0f*K,a[0].Y+.5f*K),a[0]);gp.CloseFigure();g.FillPath(new SolidBrush(Color.FromArgb(235,150,150,150)),gp);
   var st=g.Save();g.SetClip(gp,CombineMode.Intersect);var r=new Random(4);for(int i=0;i<150;i++){float t=(float)r.NextDouble()*(n-1.01f);int k=(int)t;float f=t-k,X=x[k]+(x[k+1]-x[k])*f,Y=y[k]+(y[k+1]-y[k])*f,h=th[k];float oy=((float)r.NextDouble()-.5f)*h;int v=r.Next(2)==0?110:190;using(var p=new Pen(Color.FromArgb(90,v,v,v),K*.16f))g.DrawLine(p,P(X,-Y+oy),P(X+1.7f,-Y+oy-.55f*(1-t/(n-1))));}g.Restore(st);}
  } bmp.Save(file,ImageFormat.Png);} }
}
"@
$d="$PSScriptRoot\mata";New-Item -ItemType Directory -Force $d|Out-Null
function Eye($n,$h){$e=New-Object E;foreach($k in $h.Keys){$e.$k=$h[$k]};$e.Draw("$d\$n.png","$d\${n}_iris.png")}
$i=0;foreach($v in @(
 @{w=25;hu=9.6;hl=6.6;tilt=1.4;iris=7.3;iz=-.9;lid=1.9;wing=2.2;lash=3},
 @{w=26;hu=8.2;hl=5.4;tilt=2.6;iris=6.7;iz=-.9;lid=1.8;wing=2.8;lash=2},
 @{w=25;hu=8.8;hl=5.8;tilt=-.6;iris=6.9;iz=-.9;lid=1.7;wing=1.4;lash=3},
 @{w=26.5;hu=7.8;hl=5.0;tilt=3.6;iris=6.5;iz=-.7;lid=2.2;wing=3.6;lash=0},
 @{w=25;hu=10.6;hl=7.4;tilt=.8;iris=8.0;iz=-.9;lid=2.0;wing=1.6;lash=4})){$i++;$v.cx=[float]27.2;$v.cz=[float]906.5;Eye "cewek_mata$i" $v}
$i=0;foreach($v in @(
 @{w=22.5;hu=6.0;hl=4.2;tilt=1.2;iris=5.1;iz=-.7;lid=1.5;wing=.9;lash=0},
 @{w=22.5;hu=6.9;hl=4.9;tilt=.6;iris=5.7;iz=-.7;lid=1.5;wing=.7;lash=0},
 @{w=22.5;hu=6.2;hl=4.4;tilt=-.7;iris=5.3;iz=-.7;lid=1.4;wing=.6;lash=0},
 @{w=23.5;hu=4.9;hl=3.3;tilt=1.5;iris=4.6;iz=-.7;lid=1.6;wing=1.2;lash=0},
 @{w=23.5;hu=5.5;hl=3.7;tilt=2.5;iris=4.9;iz=-.7;lid=1.8;wing=1.8;lash=0})){$i++;$v.cx=[float]24.2;$v.cz=[float]918.6;Eye "cowok_mata$i" $v}
function Brow($n,$cz,$x,$y,$t){[E]::Brow("$d\$n.png",$cz,[float[]]$x,[float[]]$y,[float[]]$t)}
$gx=14,20,28,36,42.5
Brow cewek_alis1 926.5 $gx (0,1.6,3.4,3.2,.6) (2.4,2.9,2.7,1.8,.3); Brow cewek_alis2 926.8 $gx (.8,1.4,2.0,1.6,-.2) (2.6,3.0,2.8,1.9,.4); Brow cewek_alis3 926.5 $gx (-.4,1.8,4.4,4.0,.9) (1.7,2.0,1.9,1.3,.3); Brow cewek_alis4 926.5 $gx (1.9,2.3,2.4,1.2,-1.1) (2.3,2.7,2.5,1.7,.3); Brow cewek_alis5 926.5 $gx (-.9,1.0,3.6,4.3,2.1) (3.0,3.6,3.3,2.2,.4)
$bx=10.5,17,26,34,41
Brow cowok_alis1 932.5 $bx (-.6,.6,2.2,2.4,-.2) (3.6,4.3,4.1,2.9,.5); Brow cowok_alis2 932.8 $bx (.5,.8,1.2,1.0,-.8) (3.8,4.5,4.2,3.0,.6); Brow cowok_alis3 932.3 $bx (-1.6,.2,2.6,3.6,1.6) (3.4,4.2,4.0,2.7,.4); Brow cowok_alis4 932.5 $bx (-.4,.8,2.4,2.5,.1) (2.6,3.1,2.9,2.0,.4); Brow cowok_alis5 932.6 $bx (-.8,.5,2.2,2.6,.2) (4.8,5.6,5.2,3.8,.9)
