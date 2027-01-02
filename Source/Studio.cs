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
[assembly:AssemblyInformationalVersion("1.3")]
[assembly:AssemblyProduct("MiBuds Studio")]
[assembly:AssemblyFileVersion("1.3.0.0")]

internal partial class Studio {
#if TEST
 internal string folder=Manager.Folder;
#else
 static readonly string folder=Manager.Folder;
#endif
 internal readonly Window win;
 internal readonly TextBox model;
 internal readonly ListBox pods;
 internal Store store;
 internal byte[] gif;
 Detector det;
 bool opened;

 DispatcherTimer clock = new DispatcherTimer {Interval=TimeSpan.FromMilliseconds(200)};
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
  model=Get<TextBox>("Model");pods=Get<ListBox>("Pods");
  win.Width=994;win.Height=836;
  win.SourceInitialized+=(s,e)=>Fit(true);
  win.DpiChanged+=(s,e)=>win.Dispatcher.BeginInvoke(new Action(()=>Fit(false)),DispatcherPriority.Loaded);

  var scroll=Get<ScrollViewer>("Scroll");
  scroll.SizeChanged+=(s,e)=>Arrange(scroll.ActualWidth,scroll.ActualHeight);
  Bind("DismissApplied",DismissApplied);
  Bind("Scan",Scan);Bind("Refresh",HealthView);
  Bind("Apply",ReviewAdd);Bind("Remove",()=>Change(2));Bind("Clear",()=>Change(3));Bind("Undo",UndoUI);
  InitFlow();InitExtras();InitEditor();InitConnectionSettings();
  pods.SelectionChanged+=(s,e)=>Buttons();
  clock.Tick+=(s,e)=>UpdateScan();
  win.Closed+=(s,e)=>{clock.Stop();if(det!=null)det.Dispose();};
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
  win.Width=Math.Min(opening?994:win.Width,Math.Max(win.MinWidth,sz.Width-28));
  win.Height=Math.Min(opening?836:win.Height,Math.Max(win.MinHeight,sz.Height-24));
 }
 internal void Arrange(double width,double height){
  FlowSize(width,height);
  bool single=width<749, tight=height<745||(Shown("ConnectionNotice")&&height<850), small=width<548;
  var settingsPath=Label("ConnectionPath");
  Grid.SetRow(settingsPath,width>=860?0:2);
  settingsPath.HorizontalAlignment=width>=860?HorizontalAlignment.Right:HorizontalAlignment.Left;
  var page=Get<Grid>("Page");
  double edge=small?14:width<820?18:26;
  bool compact=!single&&Shown("ConnectionNotice")&&height<850;
  bool medium=height<822||compact;
  page.Margin=new Thickness(edge,medium?12:20,edge,medium?7:12);
  Get<Grid>("Header").Margin=new Thickness(0,0,0,medium?12:19);
  PlaceLinks(width);
  pods.Tag=width<575?"compact":null;
  var info=Get<Border>("Details");var assets=Get<Border>("Assets");
  Grid.SetColumnSpan(info,single?2:1);Grid.SetColumn(assets,single?0:1);Grid.SetColumnSpan(assets,single?2:1);Grid.SetRow(assets,single?1:0);
  int gap=medium?12:16;
  info.Margin=single?new Thickness(0,0,0,gap):new Thickness(0,0,gap,0);
  int pad=small?14:width<820?17:22;
  info.Padding=assets.Padding=new Thickness(pad,tight?14:19,pad,tight?14:21);
  if(compact){
   var steps=Get<Border>("Steps");
   steps.Margin=new Thickness(0,0,0,10);
   steps.Padding=new Thickness(13,6,13,6);
   info.Padding=assets.Padding=new Thickness(pad,12,pad,12);
  }
  foreach(var t in tiles)if(t!=null)t.img.Height=compact?82:tight?89:113;
  var lib=Get<Border>("Library");lib.Margin=new Thickness(0,gap,0,0);
  lib.Padding=new Thickness(pad,medium?8:13,pad,medium?8:14);
  var actions=Get<StackPanel>("Actions");
  Grid.SetRow(actions,width<575?1:0);
  actions.HorizontalAlignment=HorizontalAlignment.Right;
  var tools=Get<WrapPanel>("Tools");bool wrapTools=small||width<815;
  Grid.SetRow(tools,wrapTools?1:0);Grid.SetColumn(tools,wrapTools?0:1);Grid.SetColumnSpan(tools,wrapTools?2:1);
  tools.HorizontalAlignment=wrapTools?HorizontalAlignment.Left:HorizontalAlignment.Right;
  var area=Get<Grid>("Collection");
  area.MinHeight=medium?46:62;
  area.MaxHeight=single?185:Math.Max(area.MinHeight,Math.Min(420,height-(tight?610:674)-(Shown("ConnectionNotice")?62:0)));
  ResultsList.Height=tight?136:178;
  Get<Viewbox>("Welcome").Height=tight?96:129;
  Get<Border>("Formats").Padding=new Thickness(width<400?5:10,4,width<400?5:10,4);

 }
 void Buttons(){
  bool idle=det==null,ok=store!=null;
  Btn("Scan").IsEnabled=idle;
  Btn("ExportProfile").IsEnabled=Btn("ImportProfile").IsEnabled=idle;
  Btn("Locations").IsEnabled=Btn("Undo").IsEnabled=Btn("Refresh").IsEnabled=model.IsEnabled=idle;

  GuideState();UpdateDraftRow();
  Btn("Clear").IsEnabled=idle&&ok&&pods.Items.Count>0;
  Btn("Remove").IsEnabled=idle&&ok&&pods.SelectedItems.Count>0;
  Counts();
 }
 void Counts(){
  Label("Count").Text="共 "+pods.Items.Count+" 项  ·  已选 "+pods.SelectedItems.Count+" 项";
 }
 internal void ShowManagerVersion(string value){
  detected=value;RefreshConnectionSettings();Label("ManagerNumber").Text=detected;
  bool match=value==Manager.Target,missing=value=="未安装";
  var badge=Get<Border>("ManagerBadge");
  badge.Background=Ink(match?"#07976F":missing?"#D54B58":"#CF760D");
  Get<System.Windows.Shapes.Path>("ManagerMark").Data=Geometry.Parse(match?
   "M4,8.3 L7,11.3 L12.4,5.3":missing?"M5,5 L11,11 M11,5 L5,11":"M8,4 L8,8.5 M8,11.6 L8,11.8");
  string status=match?"已适配小米电脑管家 "+value:missing?"未检测到小米电脑管家":(Manager.Strict(value)==null?"无法确认版本":"版本不匹配")+"，当前适配 "+Manager.Target;
  Get<Border>("Version").ToolTip=status;
  System.Windows.Automation.AutomationProperties.SetName(badge,status);
  Visible("Environment",detected!=Manager.Target);
  Label("EnvironmentText").Text=detected=="未安装"?"未检测到小米电脑管家。请安装 "+Manager.Target+"，当前可搜索、预览和导出。":"检测结果为 "+detected+"，仅适配小米电脑管家 "+Manager.Target+"。已停用写入。";
  Label("ManagerNumber").Foreground=Ink(match?"#284FCE":missing?"#BE3748":"#B55823");
 }
 internal void Reload(bool manual){
  ShowManagerVersion(Manager.Detect());
  unavailable="";isFactory=false;store=null;pods.Items.Clear();Btn("Undo").Visibility=Visibility.Collapsed;
  try{
   Rules.Ok(detected!="未安装","未检测到小米电脑管家。请安装 "+Manager.Target+" 后再写入。");
   Rules.Ok(detected==Manager.Target,"当前适配 "+Manager.Target+"。检测到 "+detected+"，已停止写入，请等待适配。");
   isFactory=Rules.Sha(Rules.Read(Path.Combine(folder,"libMiPods.dll")))==Health.Original;
   if(isFactory){
    var check=new Health(folder);
    Rules.Ok(check.stock||check.ready,check.state);
   }
   var next=new Store(folder);
   Btn("Undo").Visibility=UIBack.Installed(folder)?Visibility.Visible:Visibility.Collapsed;
   if(isFactory)next.VerifyOrigin();
   store=next;
   foreach(var p in store.pods){p.Number=(pods.Items.Count+1).ToString("00");pods.Items.Add(p);}
  }catch(Exception e){unavailable=e.Message;}
  if(lastApplied!=null&&(store==null||!store.pods.Any(p=>p.Id==lastApplied.Id&&p.Name==lastApplied.Name)))DismissApplied();
  Collection();Buttons();
 }
 internal void Collection(){
  Counts();
  Label("EmptyText").Text=store==null?"暂时无法读取型号":"应用后的耳机会显示在这里";
  Get<StackPanel>("Empty").Visibility=pods.Items.Count==0?Visibility.Visible:Visibility.Collapsed;
  pods.Visibility=pods.Items.Count>0?Visibility.Visible:Visibility.Collapsed;
  UpdateBaseRow();
 }
 static string FileDrop(DragEventArgs e){
  string[] paths=e.Data.GetData(DataFormats.FileDrop) as string[];
  return paths!=null&&paths.Length==1&&File.Exists(paths[0])?paths[0]:null;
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
 void UndoUI(){
  try{
   Manager.RequireVersion();
   if(!Confirm("只撤销自动打开详情页，保留开盖弹窗和你添加的耳机。","还原管家界面","确认还原")||!PrepareWrite())return;
   Manager.RequireVersion();UIBack.Restore(folder);Reload(false);
   Inform("界面已恢复","原生设置按钮已恢复。请重新启动小米电脑管家。");
  }catch(Exception e){Inform("未完成还原",e.Message);}
 }
 Pod lastApplied;
 void DismissApplied(){
  lastApplied=null;
  Visible("AppliedNotice",false);
  Label("AppliedText").Text="";
 }
 internal void FinishApplied(Pod pod){
  var installed=store.pods.Single(q=>q.Id==pod.Id);
  var images=Profile.Installed(store,installed).Images;
  Rules.Ok(installed.Name==pod.Name&&images.Select(Rules.Sha).SequenceEqual(pieces.Select(Rules.Sha)),"名称或四段素材回读不一致，请检查备份。");
  if(PopupTitle.Custom(pod))Rules.Ok(PopupTitle.Matches(folder,store,Rules.Sha(Rules.Read(Path.Combine(folder,Snapshot.Ui)))),"弹窗名称同步校验失败。");
  pendingName=PrepModel.Text="";Hits.ItemsSource=null;
  Setup("","","");
  lastApplied=installed;
  Label("AppliedText").Text=installed.Name+" 配置已应用。可继续添加耳机，全部完成后重启小米电脑管家。";
  Visible("AppliedNotice",true);
  Get<ScrollViewer>("Scroll").ScrollToTop();
 }
 void Change(int op){
  try{
   if(store==null)return;
   Pod pod=null;string msg,retained=null;string[] ids=null;
   if(op==1){
    Rules.Ok(Complete&&!busy,"请先选择弹窗素材。");pod=new Pod(confirmed,model.Text);store.Preflight(pod);
    retained=store.Retained(pod);
    msg=(retained!=null||store.Native(pod.Id)||store.pods.Any(x=>x.Id==pod.Id)?"替换 ":"添加 ")+pod.Label+"\n"+(Same.IsChecked==true?"四段共用素材。":"写入发现、连接中、已连接和重置动画。");
    if(retained!=null)msg+="\n将替换上次恢复原厂时保留的同型号素材。";
   }else if(op==2){
    var chosenItems=pods.SelectedItems.Cast<Pod>().ToList();
    Rules.Ok(chosenItems.Count>0,"请先选中要移除的型号。");
    ids=chosenItems.Select(p=>p.Id).ToArray();
    msg="移除选中的 "+ids.Length+" 项配置\n"+String.Join("\n",chosenItems.Take(5).Select(p=>p.Label))+(ids.Length>5?"\n…":"");
   }else msg="移除本工具添加的全部型号，恢复应用前的配置。";
   Manager.RequireVersion();
   bool uiChange=(op==1&&PopupTitle.Custom(pod))||store.pods.Any(PopupTitle.Custom);
   string notice=uiChange?"自定义弹窗名称需要同步控制中心 PcControlCenter.dll。将自动保留原厂副本，Windows 蓝牙名称不变。":"";
   if(!Confirm(msg+(isFactory?"\n首次应用将自动备份原厂组件。":"")+"\n\n此非官方工具会修改 libMiPods.dll。"+notice+"修改件不再保留原厂有效签名。","确认本机操作",op==1?(msg.StartsWith("替换")?"确认替换":"确认添加"):"确认移除",op!=1)||!PrepareWrite())return;
   Manager.RequireVersion();string note="";
   if(op==1)store.Add(pod,pieces,retained);else note=store.RemoveMany(ids);
   ShowPage("");Reload(false);Rules.Ok(store!=null,"请检查当前版本和备份。");
   if(op==1)FinishApplied(pod);
   else Inform("操作完成","已移除。请重新启动管家。"+note);
  }catch(Exception ex){string message=ex.Message;Reload(false);Notice("未完成操作",message);}
 }
}
static class Program {
 [STAThread]static int Main(string[] args){
  EmbeddedLibrary.Init();
  try{
   try{Releases.RepairLegacyName();}
   catch(Exception ex){MessageBox.Show("未能将程序改名为 MiBudsStudio-v1.3.exe，已保留原文件。请检查同名文件和目录权限。\n"+ex.Message,"更新文件名");}
   var app=new Application();
   var studio=new Studio();
   EventHandler cleanup=null;
   cleanup=(s,e)=>{
    studio.win.ContentRendered-=cleanup;
    System.Threading.Tasks.Task.Run(()=>Releases.CleanupAfterStart(Releases.ProgramPath,Releases.Current));
   };
   studio.win.ContentRendered+=cleanup;
   StartupWindow.Arm(studio.win);
   return app.Run(studio.win);
  }catch(Exception e){MessageBox.Show(e.GetBaseException().Message,"启动失败");return 1;}
 }
}

