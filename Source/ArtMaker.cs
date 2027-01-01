using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Markup;
using System.Drawing.Imaging;
using System.Threading;
class ArtMaker{
 static void Sheet(byte[][] pics,string name){
  using(var b=new System.Drawing.Bitmap(900,600))
  using(var g=System.Drawing.Graphics.FromImage(b)){
   g.Clear(System.Drawing.Color.FromArgb(234,240,255));
   int j=0;
   foreach(var i in new[]{0,2,3,1}){
    using(var ms=new MemoryStream(pics[i]))
    using(var im=System.Drawing.Image.FromStream(ms)){
     int n=im.GetFrameCount(FrameDimension.Time);
     for(int k=0;k<6;k++){
      im.SelectActiveFrame(FrameDimension.Time,k*(n-1)/5);
      g.DrawImage(im,k*150,j*150,150,150);
     }
    }
    j++;
   }
   b.Save(@"..\QA\"+name+".png",ImageFormat.Png);
  }
 }
 [STAThread]static void Main(string[] args){
  if(args.Length>0){
   var bytes=File.ReadAllBytes(@"..\..\快连资源整理\小米耳机弹窗资源库\Redmi Buds 3\Redmi Buds 3 白色\01010605.zip");
   Sheet(Animation.ConvertZip(bytes,CancellationToken.None,t=>{}),"referenceAnimation");return;
  }
  for(int i=0;i<2;i++){
   var art=(Viewbox)XamlReader.Parse(File.ReadAllText("Art.xaml"));
   var root=(Canvas)art.Child;
   var node=(Canvas)root.Children[6+i];
   foreach(UIElement element in root.Children)if(element!=node)element.Visibility=Visibility.Collapsed;
   node.RenderTransform=Transform.Identity;Canvas.SetLeft(node,0);Canvas.SetTop(node,0);
   root.Width=62;root.Height=99;
   var bud=art;
   bud.Measure(new Size(62,99));bud.Arrange(new Rect(0,0,62,99));bud.UpdateLayout();
   var face=new RenderTargetBitmap(124,198,192,192,PixelFormats.Pbgra32);
   face.Render(bud);face.Freeze();
   var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(face));
   using(var stream=File.Create(@"..\QA\bud"+i+".png"))enc.Save(stream);
   buds[i]=new ImageBrush(face);
  }
  Directory.CreateDirectory("Demo");var clips=new byte[4][];
  for(int i=0;i<4;i++){
   using(var output=new MemoryStream()){
    int n=new[]{36,32,64,48}[i];
    for(int k=0;k<n;k++){
     byte[] frame=Frame(i,k/(double)n);
     Animation.Append(output,Animation.EncodeFrame(frame),k==0?24:5);
    }
    output.WriteByte(59);clips[i]=output.ToArray();
    Picture.ValidateGif(clips[i]);File.WriteAllBytes(@"Demo\"+Snapshot.Pictures[i],clips[i]);
   }
  }
  Sheet(clips,"motions");
 }

 static DrawingContext dc;
 static Brush[] buds=new Brush[2];
 static double c,h,cy,tilt;
 static Color ColorOf(string hex){return (Color)ColorConverter.ConvertFromString("#"+hex);}
 static Brush B(string hex){return new SolidColorBrush(ColorOf(hex));}
 static Brush Grad(double angle,params string[] stops){
  var g=new LinearGradientBrush(ColorOf(stops[0]),ColorOf(stops.Last()),angle);
  for(int i=1;i<stops.Length-1;i++)g.GradientStops.Add(new GradientStop(ColorOf(stops[i]),(double)i/(stops.Length-1)));
  return g;
 }
 static double Ease(double x){x=Math.Min(1,Math.Max(0,x));return x*x*(3-2*x);}
 static Point Project(double x,double y,double z,bool lid=false){
  if(lid){
   double a=y*Math.Cos(tilt)+(z+21)*Math.Sin(tilt);
   z=-21-y*Math.Sin(tilt)+(z+21)*Math.Cos(tilt);y=a+1;
  }
  return new Point(75+c*x+h*z,cy-0.963*y+0.27*(c*z-h*x));
 }
 static double Round(double v){return Math.Sign(v)*Math.Pow(Math.Abs(v),.56);}
 static Point[] Rim(double y,double width,double depth,bool lid=false){
  var pts=new Point[80];
  for(int j=0;j<80;j++){double a=j*Math.PI/40;pts[j]=Project(width*Round(Math.Cos(a)),y,depth*Round(Math.Sin(a)),lid);}
  return pts;
 }
 static Point[] Hull(params Point[][] rows){
  var pts=rows.SelectMany(x=>x).OrderBy(p=>p.X).ThenBy(p=>p.Y).ToList();
  var result=new System.Collections.Generic.List<Point>();
  for(int i=0;i<2;i++){
   int start=result.Count;
   foreach(var p in pts){
    while(result.Count>=start+2){
     Point a=result[result.Count-2],b=result.Last();
     if(Vector.CrossProduct(b-a,p-b)>0)break;
     result.RemoveAt(result.Count-1);
    }
    result.Add(p);
   }
   result.RemoveAt(result.Count-1);pts.Reverse();
  }
  return result.ToArray();
 }
 static void Fill(Point[] pts,Brush paint,string edge="A0B1DB",double stroke=.85){
  var shape=new StreamGeometry();
  using(var ctx=shape.Open()){ctx.BeginFigure(pts[0],true,true);ctx.PolyLineTo(pts,true,true);}
  dc.DrawGeometry(paint,stroke==0?null:new Pen(B(edge),stroke),shape);
 }
 static Brush Ceramic(){return Grad(9,"A7B7D9","EDF3FF","FFFFFF","F5F9FF","DCE6FE","BECCE9","E6EFFF");}
 static void Lid(){
  var rim=Rim(0,47,22,true);
  Fill(Hull(rim,Rim(13,46.5,21.8,true),Rim(20,43,19,true),Rim(24,37,17,true),Rim(25,31,13,true)),Ceramic());
  if(Math.Sin(tilt)*c*.963-Math.Cos(tilt)*.27>.01){
   Fill(rim,Grad(90,"FFFFFF","CDDAFA"),"ACBEE9");
   Fill(Rim(.1,42,17.7,true),Grad(76,"8DA0C7","DCE7FF","B8CAEF"),"DFE9FF",1.8);
  }
 }
 static void Pair(double up){
  for(int j=0;j<2;j++){
   int i=h<0?j:1-j;
   double side=i*2-1;
   var pos=Project(side*(21+up*6),19+up*45,0);
   dc.PushTransform(new TranslateTransform(pos.X,pos.Y));
   dc.PushTransform(new RotateTransform(-side*(4+12*up)));
   double w=39*(.68+.32*Math.Abs(c));
   dc.DrawRectangle(buds[i],null,new Rect(-w/2,-7,w,62));dc.Pop();dc.Pop();
  }
 }
 static byte[] Frame(int phase,double t){
  var visual=new DrawingVisual();using(dc=visual.RenderOpen()){
   double open=phase==0?Ease((t-.08)/.46)-Ease((t-.79)/.21):1;
   double angle=phase==0?Math.PI*(1+Ease(t/.75)+Ease((t-.75)/.25)):phase==2?Math.PI*2*Ease(t):0;
   double up=phase==3?Ease((t-.12)/.40)-Ease((t-.72)/.28):0;
   if(phase==3)open-=.85*up;
   tilt=open*1.64;cy=67+up*14-3*Math.Cos(t*Math.PI*2);
   c=Math.Cos(angle);h=Math.Sin(angle);
   var shade=new RadialGradientBrush(ColorOf("58577BCA"),ColorOf("00577BCA"));
   dc.DrawEllipse(shade,null,new Point(75,cy+59),51-18*h*h,6);
   var top=Rim(0,47,22);
   Fill(top,Grad(80,"C1CEE9","F8FBFF"),"A2B2D2");
   Fill(Rim(.2,42,18),Grad(85,"8395BA","D1DFF7"),"ECF2FF");
   bool rear=c<0;
   if(rear)Pair(up);
   if(!rear&&(open>.36||up>.5))Lid();
   if(!rear)Pair(up);
   // Front shell occludes the stems, leaving just the ear tips above its rim.
   var edge=Hull(top,Rim(-35,46,21),Rim(-46,43,20),Rim(-51,38,18),Rim(-54,29,14));
   var lower=edge.Where(p=>p.Y>=cy-.05).Concat(top.Where(p=>p.Y>=cy)).ToArray();
   var body=Hull(lower);
   var sorted=top.OrderBy(p=>p.X).ToList();
   var front=new System.Collections.Generic.List<Point>();
   int j0=Array.IndexOf(top,sorted.Last());
   while(true){var p=top[j0];front.Add(p);if(p==sorted.First()||front.Count>=80)break;j0=(j0+1)%80;}
   front.Reverse();
   var wall=body.Where(p=>p.Y>cy+14).OrderByDescending(p=>p.X).ToList();
   Fill(front.Concat(wall).ToArray(),Ceramic(),"94A8D7");
   if(rear||(open<=.36&&up<=.5))Lid();
   if(c>.32){
    var led=Project(0,-13,22);var key=Project(0,-32,22);
    dc.DrawEllipse(B(phase==3?"12B599":"7799F5"),null,led,1.55*c,1.55);
    dc.DrawEllipse(Grad(90,"D1DDF5","FFFFFF"),new Pen(B("ACBFDF"),.85),key,7*c,7);
    if(phase==1){
     for(int j=0;j<2;j++){
      double p=(t+.5*j)%1;
      dc.PushOpacity(1-p);dc.DrawEllipse(null,new Pen(B("447AFF"),2.7),key,7+18*p,7+18*p);dc.Pop();
     }
    }
   }
   if(phase==3){
    dc.PushOpacity(up);dc.DrawEllipse(B("18AC90"),new Pen(Brushes.White,2),new Point(119,100),11,11);
    dc.DrawGeometry(null,new Pen(Brushes.White,2.5),Geometry.Parse("M113,100 L117,104 125,96"));dc.Pop();
   }
   if(phase==0){
    dc.PushOpacity(open);dc.DrawGeometry(B("7697FF"),null,Geometry.Parse("M12,55 Q20,55 20,46 Q20,55 28,55 Q20,55 20,64 Q20,55 12,55 M119,28 Q125,28 125,21 Q125,28 131,28 Q125,28 125,35 Q125,28 119,28"));dc.Pop();
   }
  }
  var bitmap=new RenderTargetBitmap(150,150,96,96,PixelFormats.Pbgra32);bitmap.Render(visual);
  var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));
  using(var stream=new MemoryStream()){png.Save(stream);return stream.ToArray();}
 }
}
