using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Threading;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.IO;
using System.Windows.Interop;
using System.Runtime.InteropServices;
using System.Linq;
class Check {
 static void Assert(bool ok,string msg){if(!ok)throw new Exception(msg);}
 static void Pump(){Dispatcher.CurrentDispatcher.Invoke(new Action(()=>{}),DispatcherPriority.ApplicationIdle);}
 static byte[] Render(FrameworkElement target,double scale){
  int w=(int)Math.Ceiling(target.ActualWidth*scale),h=(int)Math.Ceiling(target.ActualHeight*scale);
  var bmp=new RenderTargetBitmap(w,h,96*scale,96*scale,PixelFormats.Pbgra32);
  bmp.Render(target);
  var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));
  using(var ms=new MemoryStream()){enc.Save(ms);return ms.ToArray();}
 }
 static void Icon(){
  using(var b=new BinaryWriter(File.Create(@"Source\App.ico"))){
   int[] sizes={16,20,24,32,40,48,64,96,128,256};
   b.Write((short)0);b.Write((short)1);b.Write((short)sizes.Length);
   int pos=6+16*sizes.Length;var data=new List<byte[]>();
   foreach(var n in sizes){
    var mark=(FrameworkElement)Studio.Load("Mark.xaml");
    mark.Measure(new Size(n,n));mark.Arrange(new Rect(0,0,n,n));mark.UpdateLayout();
    var png=Render(mark,1);data.Add(png);
    b.Write((byte)n);b.Write((byte)n);b.Write((short)0);b.Write((short)1);b.Write((short)32);b.Write(png.Length);b.Write(pos);pos+=png.Length;
   }
   foreach(var item in data)b.Write(item);
  }
 }
 static void Audit(DependencyObject target){
  for(int i=0;i<VisualTreeHelper.GetChildrenCount(target);i++){
   var v=VisualTreeHelper.GetChild(target,i);
   var el=v as FrameworkElement;
   if(el==null||el.Visibility!=Visibility.Visible)continue;
   if(el is TextBlock&&el.ActualWidth>0){
    var txt=(TextBlock)el;
    if(txt.TextTrimming==TextTrimming.None&&txt.Text.Length>0&&VisualTreeHelper.GetClip(txt)!=null)Console.WriteLine("CHECK CLIP "+txt.Text+" "+VisualTreeHelper.GetClip(txt));
   }
   Audit(el);
  }
 }
 static void Layout(Studio s,int w,int h,double scale,string name){
  var root=(ScrollViewer)s.win.Content;
  root.Width=w;root.Height=h;
  root.Measure(new Size(w,h));root.Arrange(new Rect(0,0,w,h));root.UpdateLayout();
  s.Arrange(w,h);
  root.Measure(new Size(w,h));root.Arrange(new Rect(0,0,w,h));root.UpdateLayout();
  Pump();
  var page=s.Get<Grid>("Page");
  var left=s.Get<Border>("Details");var right=s.Get<Border>("Assets");
  Assert(root.ScrollableWidth<1,"Horizontal overflow");
  var l=left.TransformToAncestor(page).TransformBounds(new Rect(left.RenderSize));var r=right.TransformToAncestor(page).TransformBounds(new Rect(right.RenderSize));
  Assert(!l.IntersectsWith(r),"card overlap");

  var ver=s.Get<Border>("Version");
  Assert(ver.ActualWidth>209,"version");
  Console.WriteLine(name+" "+w+"x"+h+" scale "+scale+" content="+page.ActualHeight+" scroll="+root.ScrollableHeight+" id="+s.Get<TextBox>("Device").ActualWidth);
  if(name!="skip"){File.WriteAllBytes(@"QA\"+name+".png",Render(root,scale));Audit(page);}
 }
 [DllImport("user32.dll")]static extern uint GetDpiForWindow(IntPtr hwnd);
 [DllImport("user32.dll")]static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int width,int height,uint flags);
 [DllImport("user32.dll")]static extern bool GetWindowRect(IntPtr hwnd,out RectI rect);
 public struct RectI{public int x,y,r,b;}
 static void Click(Studio s,string name){
  var btn=s.Get<Button>(name);
  Assert(btn.IsEnabled&&btn.Visibility==Visibility.Visible,"disabled "+name);
  btn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Pump();
 }
 static void Shot(Studio s,string name){
  s.win.UpdateLayout();Pump();var scroll=s.Get<ScrollViewer>("Scroll");
  Console.WriteLine(name+" scroll="+scroll.ScrollableHeight+" x="+scroll.ScrollableWidth);
  File.WriteAllBytes(@"QA\"+name+".png",Render(scroll,1));Audit(scroll);
 }
 [STAThread]static int Main(){
  try{
   var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};

   var s=new Studio();
   Console.WriteLine(s.Get<TextBlock>("Status").Text);
   Assert(s.store!=null,"store");
   Layout(s,888,665,1,"main");
   Layout(s,888,665,2,"large");
   Layout(s,648,525,1,"stack");
   Layout(s,371,436,1,"narrow");
   Layout(s,784,510,1.5,"compact");
   Layout(s,749,592,1.25,"threshold");
   Layout(s,820,605,1.75,"middle");
   Layout(s,548,410,1,"mid");
   Layout(s,888,665,1,"reset");
   s.model.SelectedIndex=1;Pump();
   Console.WriteLine("changed="+s.model.Text+" id="+s.device.Text);
   Assert(s.model.Text=="Xiaomi Clip"&&s.device.Text!="020101007D","model switch");
   s.model.SelectedIndex=2;Pump();Assert(s.model.Text==""&&s.device.Text=="","manual");
   s.model.SelectedIndex=0;Pump();Click(s,"Alternative");Assert(s.device.Text=="020101007D","preset");
   s.Import(Path.GetFullPath("QA/main.png"));
   Assert(s.gif!=null,"image");
   for(int i=0;i<16;i++)s.pods.Items.Add(new Pod("02012200FF","示例型号 "+i+" 长名称适配测试示例示例示例示例示例示例示例示例示例"));
   s.Collection();s.pods.SelectedIndex=0;s.Get<Button>("Undo").Visibility=Visibility.Visible;
   Layout(s,888,665,1,"filled");Layout(s,371,410,1,"narrowfull");
   var n=new Studio();n.win.ShowActivated=false;n.win.ShowInTaskbar=false;n.win.Opacity=0;n.win.Show();Pump();
   IntPtr hwnd=new WindowInteropHelper(n.win).Handle;
   for(int i=0;i<3;i++){
    if(i>0)SetWindowPos(hwnd,IntPtr.Zero,i==1?-2700:200,80,0,0,0x15);
    Pump();System.Threading.Thread.Sleep(130);Pump();
    RectI p;GetWindowRect(hwnd,out p);
    var scroll=n.Get<ScrollViewer>("Scroll");
    Console.WriteLine("native dpi="+GetDpiForWindow(hwnd)+" xy="+p.x+","+p.y+" size="+(p.r-p.x)+"x"+(p.b-p.y)+" logical="+scroll.ActualWidth+"x"+scroll.ActualHeight+" scroll="+scroll.ScrollableHeight);
    File.WriteAllBytes(@"QA\native"+i+".png",Render(scroll,GetDpiForWindow(hwnd)/96d));Audit(scroll);
   }
   n.model.IsDropDownOpen=true;Pump();Assert(n.model.IsDropDownOpen,"dropdown");n.model.IsDropDownOpen=false;Pump();
   Assert(n.Get<Border>("AdvancedBox").Visibility==Visibility.Collapsed,"advanced");
   Click(n,"Guide");Shot(n,"guide");Click(n,"BeginGuide");
   Click(n,"Scan");Shot(n,"prep");Click(n,"BeginScan");Assert(n.Get<TextBlock>("PrepError").Text!="","no name");
   n.Get<TextBox>("PrepModel").Text="REDMI Clip Neo";
   Click(n,"BeginScan");Shot(n,"closed");n.PaintTime(9.3);Shot(n,"open");
   n.win.Width=396;n.win.Height=390;Pump();Shot(n,"smallLive");Click(n,"CancelScan");
   Assert(n.device.Text=="","cancel");n.win.Width=904;n.win.Height=722;Pump();
   n.model.SelectedIndex=0;Pump();Shot(n,"preset");
   Click(n,"Scan");n.TestResults(new List<Detector.Hit>(),"");Shot(n,"zero");
   Click(n,"Retry");n.TestResults(new List<Detector.Hit>{new Detector.Hit{id="020101007D",peak=-41,post=30},new Detector.Hit{id="01010A01",peak=-67,post=5,pre=3}},"");
   Assert(!n.Get<Button>("Accept").IsEnabled,"no guessing");
   n.Hits.SelectedIndex=0;Shot(n,"pick");Click(n,"Accept");
   Assert(n.device.Text=="020101007D","pick");
   Shot(n,"chosen");
   Click(n,"Advanced");Shot(n,"adv");n.device.Text="XYZ";Click(n,"SaveCode");Assert(n.Get<TextBlock>("CodeError").Text!="","invalid");Click(n,"Advanced");
   n.model.Text="New Model";Pump();Assert(n.device.Text=="","stale");Click(n,"Advanced");n.device.Text="020101007D";Click(n,"SaveCode");
   Assert(n.device.Text=="020101007D","custom id");
   var gif=new GifBitmapEncoder();
   foreach(string name in new[]{"Mark.xaml","Art.xaml"}){
    var item=(FrameworkElement)Studio.Load(name);item.Measure(new Size(150,150));item.Arrange(new Rect(0,0,150,150));item.UpdateLayout();
    var b=new RenderTargetBitmap(150,150,96,96,PixelFormats.Pbgra32);b.Render(item);var metadata=new BitmapMetadata("gif");metadata.SetQuery("/grctlext/Delay",(ushort)10);gif.Frames.Add(BitmapFrame.Create(b,null,metadata,null));
   }
      using(var f=new MemoryStream()){
    gif.Save(f);var data=f.ToArray().ToList();
    int at=13+((data[10]&128)==0?0:3*(2<<(data[10]&7)));
    data.InsertRange(at,new byte[]{33,255,11,78,69,84,83,67,65,80,69,50,46,48,3,1,0,0,0});
    File.WriteAllBytes("QA/test.gif",data.ToArray());
    Console.WriteLine("test frames="+Picture.ValidateGif(data.ToArray()));
   }
   n.Import(Path.GetFullPath("QA/test.gif"));Pump();
   Assert(n.Get<TextBlock>("Meta").Text.Contains("2 帧"),"GIF preview");
   var before=n.Get<Image>("Preview").Source;System.Threading.Thread.Sleep(125);Pump();
   Assert(before!=n.Get<Image>("Preview").Source,"GIF advance");
   Assert(n.Get<Button>("Apply").IsEnabled&&n.Get<Button>("Apply").Visibility==Visibility.Visible,"final");
   Shot(n,"ready");Console.WriteLine("Controller tests OK");
   if(Environment.GetEnvironmentVariable("TIMED")=="1"){
    Click(n,"Alternative");Click(n,"BeginScan");
    var timer=System.Diagnostics.Stopwatch.StartNew();double transition=0;
    while(n.Get<StackPanel>("Live").Visibility==Visibility.Visible && timer.Elapsed.TotalSeconds<30){
     System.Threading.Thread.Sleep(35);Pump();
     if(n.Get<Canvas>("OpenCase").Visibility==Visibility.Visible&&transition==0)transition=timer.Elapsed.TotalSeconds;
    }
    Console.WriteLine("Open at "+transition+", results at "+timer.Elapsed.TotalSeconds+" seconds, count="+n.Hits.Items.Count);
    Assert(transition>=8.8&&transition<9.7&&timer.Elapsed.TotalSeconds>25.8&&timer.Elapsed.TotalSeconds<27.0,"timing");
    Assert(n.Hits.Items.Count==1&&n.Hits.SelectedIndex<0,"results");
   }
   n.win.Close();
   return 0;
  }catch(Exception e){Console.WriteLine(e);return 1;}
 }
}


