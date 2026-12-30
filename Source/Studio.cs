using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
[assembly:System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]
[assembly:AssemblyProduct("Buds Studio")]
[assembly:AssemblyFileVersion("1.1.0.0")]

internal partial class Studio {
#if TEST
 internal string folder=Manager.Folder;
#else
 static readonly string folder=Manager.Folder;
#endif
 internal readonly Window win;
 internal readonly ComboBox model;
 internal readonly TextBox device;
 internal readonly ListBox pods;
 internal Store store;
 internal byte[] gif;
 Detector det;
 bool opened,selecting;

 DispatcherTimer clock = new DispatcherTimer {Interval=TimeSpan.FromMilliseconds(200)};
 DispatcherTimer motion = new DispatcherTimer();
 List<BitmapSource> frames=new List<BitmapSource>();
 List<int> delays=new List<int>();
 int frame;
 internal static object Load(string resource){
  using(Stream s=Assembly.GetExecutingAssembly().GetManifestResourceStream(resource))return XamlReader.Load(s);
 }
 internal T Get<T>(string name) where T:FrameworkElement {return (T)win.FindName(name);}
 Button Btn(string name){return Get<Button>(name);}
 TextBlock Label(string name){return Get<TextBlock>(name);}
 internal void SetPermissionStatus(bool admin){
  var status=Label("Status");
  status.Text=admin?"已通过管理员身份运行":"请通过管理员身份运行本软件";
  status.Foreground=Ink(admin?"#08745B":"#AD510A");
  Visible("PermissionCheck",admin);Visible("PermissionAlert",!admin);
 }
 void Hint(string text,bool highlight=false){
  Label("Hint").Text=text;
  Label("Hint").Foreground=(Brush)win.FindResource(highlight?"Blue":"Mute");
 }
 void Bind(string name,Action action){
  Btn(name).Click+=(s,e)=>action();
 }
 internal Studio(){
  win=(Window)Load("Studio.xaml");
  SetPermissionStatus(Rules.Admin());
  Get<ContentControl>("Logo").Content=Load("Mark.xaml");
  Get<ContentControl>("Placeholder").Content=Load("Art.xaml");
  model=Get<ComboBox>("Model");device=Get<TextBox>("Device");pods=Get<ListBox>("Pods");
  win.Width=904;win.Height=722;
  win.SourceInitialized+=(s,e)=>Fit(true);
  win.DpiChanged+=(s,e)=>win.Dispatcher.BeginInvoke(new Action(()=>Fit(false)),DispatcherPriority.Loaded);

  var scroll=Get<ScrollViewer>("Scroll");
  scroll.SizeChanged+=(s,e)=>Arrange(scroll.ActualWidth,scroll.ActualHeight);
  Bind("Choose",Choose);Bind("Scan",Scan);Bind("Refresh",HealthView);
  Bind("Apply",ReviewAdd);Bind("Remove",()=>Change(2));Bind("Clear",()=>Change(3));Bind("Undo",UndoUI);
  Btn("Choose").PreviewDragOver+=(s,e)=>{
    e.Effects=FileDrop(e)!=null?DragDropEffects.Copy:DragDropEffects.None;e.Handled=true;
  };
  Btn("Choose").Drop+=(s,e)=>{e.Handled=true;var f=FileDrop(e);if(f!=null)Import(f);};
  model.Items.Add("REDMI Clip Neo");model.Items.Add("Xiaomi Clip");model.Items.Add("其他型号（手动输入）");
  InitFlow();InitExtras();
  model.AddHandler(TextBoxBase.TextChangedEvent,new TextChangedEventHandler((sender,e)=>{
   if(!selecting)ModelChanged();
  }));
  model.SelectionChanged+=(sender,e)=>{
   if(model.SelectedIndex<0)return;
   int index=model.SelectedIndex;
   win.Dispatcher.BeginInvoke(new Action(()=>{
    if(model.SelectedIndex!=index)return;
    if(index==2){
     selecting=true;model.SelectedIndex=-1;model.Text="";selecting=false;
     ModelChanged();FocusModel();
    }else Lookup();
   }),DispatcherPriority.Input);
  };
  model.LostKeyboardFocus+=(sender,e)=>{if(!model.IsDropDownOpen)Lookup();};
  pods.SelectionChanged+=(s,e)=>Buttons();
  clock.Tick+=(s,e)=>UpdateScan();motion.Tick+=(s,e)=>ShowFrame((frame+1)%frames.Count);
  win.Closed+=(s,e)=>{clock.Stop();motion.Stop();if(det!=null)det.Dispose();};
  Reload(false);
 }
 [DllImport("user32.dll")]static extern IntPtr MonitorFromWindow(IntPtr hwnd,int flags);
 [DllImport("user32.dll")]static extern bool GetMonitorInfo(IntPtr mon,ref Info info);
 [DllImport("user32.dll")]static extern uint GetDpiForWindow(IntPtr hwnd);
 [StructLayout(LayoutKind.Sequential)]struct Info {public int size; public int l,t,r,b,x,y,right,bottom,flags;}
 Size Work(){
  var hwnd=new WindowInteropHelper(win).Handle;
  var m=new Info{size=Marshal.SizeOf(typeof(Info))};
  if(hwnd!=IntPtr.Zero&&GetMonitorInfo(MonitorFromWindow(hwnd,2),ref m)){
   double scale=GetDpiForWindow(hwnd)/96d;
   if(scale>0)return new Size((m.right-m.x)/scale,(m.bottom-m.y)/scale);
  }
  return SystemParameters.WorkArea.Size;
 }
 void Fit(bool opening){
  var sz=Work();
  win.MinWidth=Math.Min(396,Math.Max(0,sz.Width-14));
  win.MinHeight=Math.Min(390,Math.Max(0,sz.Height-14));
  if(win.WindowState!=WindowState.Normal)return;
  win.Width=Math.Min(opening?904:win.Width,Math.Max(win.MinWidth,sz.Width-28));
  win.Height=Math.Min(opening?722:win.Height,Math.Max(win.MinHeight,sz.Height-24));
 }
 internal void Arrange(double width,double height){
  FlowSize(width,height);
  bool single=width<749, tight=height<671, small=width<548;
  var page=Get<Grid>("Page");
  double edge=small?14:width<820?18:26;
  page.Margin=new Thickness(edge,tight?12:20,edge,tight?7:12);
  Get<Grid>("Header").Margin=new Thickness(0,0,0,tight?12:19);
  PlaceLinks(width);
  var info=Get<Border>("Details");var assets=Get<Border>("Assets");
  Grid.SetColumnSpan(info,single?2:1);Grid.SetColumn(assets,single?0:1);Grid.SetColumnSpan(assets,single?2:1);Grid.SetRow(assets,single?1:0);
  int gap=tight?12:16;
  info.Margin=single?new Thickness(0,0,0,gap):new Thickness(0,0,gap,0);
  int pad=small?14:width<820?17:22;
  info.Padding=assets.Padding=new Thickness(pad,tight?14:19,pad,tight?14:21);
  Get<Grid>("Artwork").Height=tight?122:146;
  var lib=Get<Border>("Library");lib.Margin=new Thickness(0,gap,0,0);
  lib.Padding=new Thickness(pad,tight?8:13,pad,tight?8:14);
  var actions=Get<StackPanel>("Actions");
  Grid.SetRow(actions,small?1:0);
  actions.HorizontalAlignment=small?HorizontalAlignment.Left:HorizontalAlignment.Right;
  var tools=Get<WrapPanel>("Tools");bool wrapTools=small||width<676;
  Grid.SetRow(tools,wrapTools?1:0);Grid.SetColumn(tools,wrapTools?0:1);Grid.SetColumnSpan(tools,wrapTools?2:1);
  tools.HorizontalAlignment=wrapTools?HorizontalAlignment.Left:HorizontalAlignment.Right;
  var area=Get<Grid>("Collection");
  area.MinHeight=tight?42:62;
  area.MaxHeight=single?185:Math.Max(area.MinHeight,Math.Min(420,height-(tight?610:674)));
  Label("Formats").Visibility=width<375?Visibility.Collapsed:Visibility.Visible;
  Label("DragLabel").Visibility=Rules.Admin()?Visibility.Collapsed:Visibility.Visible;
 }
 void Buttons(){
  bool idle=det==null,ok=store!=null;
  Btn("Scan").IsEnabled=ok||isFactory||!idle;
  Btn("ExportProfile").IsEnabled=Btn("ImportProfile").IsEnabled=idle;
  Btn("Locations").IsEnabled=Btn("Choose").IsEnabled=Btn("Undo").IsEnabled=Btn("Refresh").IsEnabled=model.IsEnabled=device.IsEnabled=idle;
  Btn("Apply").IsEnabled=idle&&ok&&confirmed!=""&&gif!=null;
  GuideState();UpdateDraftRow();
  Btn("Clear").IsEnabled=idle&&ok&&pods.Items.Count>0;
  Btn("Remove").IsEnabled=idle&&ok&&pods.SelectedIndex>=0;
 }
 internal void Reload(bool manual){
  detected=Manager.Detect();Label("ManagerNumber").Text=detected;
  Label("ManagerNumber").Foreground=Ink(detected==Manager.Target?"#284FCE":"#B55823");
  unavailable="";isFactory=false;store=null;pods.Items.Clear();Btn("Undo").Visibility=Visibility.Collapsed;
  try{
   Rules.Ok(detected==Manager.Target,"当前适配 "+Manager.Target+"。检测到 "+detected+"，已停止写入，请等待适配。");
   isFactory=Rules.Sha(Rules.Read(Path.Combine(folder,"libMiPods.dll")))==Health.Original;
   if(isFactory){
    added=false;
    var check=new Health(folder);

    if(!check.stock&&!check.ready)unavailable=check.state;
    Collection();Buttons();return;
   }
   var next=new Store(folder);
   Btn("Undo").Visibility=UIBack.Installed(folder)?Visibility.Visible:Visibility.Collapsed;
   store=next;
   foreach(var p in store.pods)pods.Items.Add(p);
  }catch(Exception e){unavailable=e.Message;}
  Collection();Buttons();
 }
 internal void Collection(){
  Label("Count").Text=store!=null?"已安装 "+(1+pods.Items.Count)+" 款":isFactory?"未安装":"—";
  Label("EmptyText").Text=store==null?"暂时无法读取型号":"暂未添加扩展型号";
  Get<StackPanel>("Empty").Visibility=pods.Items.Count==0?Visibility.Visible:Visibility.Collapsed;
  pods.Visibility=pods.Items.Count>0?Visibility.Visible:Visibility.Collapsed;
  UpdateBaseRow();
 }
 static string FileDrop(DragEventArgs e){
  string[] paths=e.Data.GetData(DataFormats.FileDrop) as string[];
  return paths!=null&&paths.Length==1&&File.Exists(paths[0])?paths[0]:null;
 }
 void Choose(){
  var dialog=new OpenFileDialog{Title="选择弹窗素材",Filter="耳机素材|*.png;*.jpg;*.jpeg;*.gif"};
  if(dialog.ShowDialog(win)==true)Import(dialog.FileName);
 }
 void ShowFrame(int i){
  frame=i;Get<Image>("Preview").Source=frames[i];
  if(frames.Count>1){motion.Interval=TimeSpan.FromMilliseconds(delays[i]);motion.Start();}
 }
 static void DecodePreview(byte[] bytes,out List<BitmapSource> images,out List<int> times){
   int n=Picture.ValidateGif(bytes);
   images=new List<BitmapSource>();times=new List<int>();
   using(var ms=new MemoryStream(bytes))using(var src=System.Drawing.Image.FromStream(ms,false,true)){
    byte[] time=null;
    if(src.PropertyIdList.Contains(0x5100))time=src.GetPropertyItem(0x5100).Value;
    for(int i=0;i<n;i++){
     src.SelectActiveFrame(System.Drawing.Imaging.FrameDimension.Time,i);
     using(var bmp=new System.Drawing.Bitmap(src,150,150)){
      var data=bmp.LockBits(new System.Drawing.Rectangle(0,0,150,150),System.Drawing.Imaging.ImageLockMode.ReadOnly,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
      try{
       var img=BitmapSource.Create(150,150,96,96,PixelFormats.Pbgra32,null,data.Scan0,data.Stride*150,data.Stride);img.Freeze();images.Add(img);
      }finally{bmp.UnlockBits(data);}
     }
     int delay=time!=null&&time.Length>=4*(i+1)?BitConverter.ToInt32(time,i*4):10;
     times.Add(delay<=1?100:Math.Min(65535,delay)*10);
    }
   }
 }
 internal void SetPreview(byte[] bytes){
   List<BitmapSource> images;List<int> times;
   DecodePreview(bytes,out images,out times);
   int n=images.Count;
   motion.Stop();frames=images;delays=times;gif=bytes;ShowFrame(0);
   Get<ContentControl>("Placeholder").Visibility=Visibility.Collapsed;
   Label("ChooseText").Text="更换素材";
   Label("Meta").Text="150 × 150 像素   ·   "+n+" 帧   ·   "+Math.Ceiling(bytes.Length/1024d)+" KB";
 }
 internal void Import(string file){
  try{
   Mouse.OverrideCursor=Cursors.Wait;
   var bytes=Picture.Prepare(file);
   SetPreview(bytes);
   Buttons();
  }catch(Exception ex){Inform("无法导入素材",ex.Message);}
  finally{Mouse.OverrideCursor=null;}
 }

 void UndoUI(){
  try{
   Manager.RequireVersion();
   if(!Confirm("只撤销自动打开详情页，保留开盖弹窗和你添加的耳机。","还原管家界面","确认还原")||!PrepareWrite())return;
   Manager.RequireVersion();UIBack.Restore(folder);Reload(false);
   Inform("界面已恢复","原生设置按钮已恢复。请重新启动小米电脑管家。");
  }catch(Exception e){Inform("未完成还原",e.Message);}
 }
 void Change(int op){
  try{
   if(store==null)return;
   Pod pod=null;string msg;
   if(op==1){
    Rules.Ok(gif!=null,"请先选择弹窗素材。");pod=new Pod(confirmed,model.Text);store.Preflight(pod);
    msg="添加 "+pod.Label+"\n四个弹窗状态将共用同一份素材。";
   }else if(op==2){
    pod=pods.SelectedItem as Pod;Rules.Ok(pod!=null,"请先选中要移除的型号。");msg="移除 "+pod.Label;
   }else msg="移除本工具添加的全部型号，保留基础适配。";
   Manager.RequireVersion();
   if(!Confirm(msg+"\n\n此非官方工具会修改 libMiPods.dll，不能保留原厂签名。不会更改管家界面。","确认本机操作",op==1?"确认添加":"确认移除",op!=1)||!PrepareWrite())return;
   Manager.RequireVersion();string note="";
   if(op==1){store.Add(pod,gif);confirmed="";device.Clear();preset="";added=true;}else note=store.Remove(op==2?pod.Id:null);
   ShowPage("");Reload(false);Rules.Ok(store!=null,"请检查当前版本和备份。");
   Inform("操作完成",(op==1?"已添加。请重新启动管家，合盖 20 秒后开盖实测。":"已移除。请重新启动管家。")+note);
  }catch(Exception ex){string message=ex.Message;Reload(false);Notice("未完成操作",message);}
 }
}
static class Program {
 [STAThread]static int Main(){
  try{
   var app=new Application();
   var studio=new Studio();
   StartupWindow.Arm(studio.win);
   return app.Run(studio.win);
  }catch(Exception e){MessageBox.Show(e.GetBaseException().Message,"启动失败");return 1;}
 }
}

