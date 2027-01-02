using System.Threading;
using System.Web.Script.Serialization;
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
using System.Threading.Tasks;
class Check {
 static void Assert(bool ok,string msg){if(!ok)throw new Exception(msg);}
 static IEnumerable<T> Walk<T>(DependencyObject node) where T:DependencyObject{
  for(int i=0;i<VisualTreeHelper.GetChildrenCount(node);i++){
   var item=VisualTreeHelper.GetChild(node,i);
   if(item is T)yield return (T)item;
   foreach(var leaf in Walk<T>(item))yield return leaf;
  }
 }
 static void Pump(){Dispatcher.CurrentDispatcher.Invoke(new Action(()=>{}),DispatcherPriority.ApplicationIdle);}
 static byte[] Render(FrameworkElement target,double scale){
  int w=(int)Math.Ceiling(target.ActualWidth*scale),h=(int)Math.Ceiling(target.ActualHeight*scale);
  var bmp=new RenderTargetBitmap(w,h,96*scale,96*scale,PixelFormats.Pbgra32);
  bmp.Render(target);
  var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));
  using(var ms=new MemoryStream()){enc.Save(ms);return ms.ToArray();}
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
  if(s.Get<Grid>("Home").Visibility==Visibility.Visible)Assert(!l.IntersectsWith(r),"card overlap");

  var ver=s.Get<Border>("Version");
  Assert(ver.ActualWidth>(w<505?170:209),"version");
  Console.WriteLine(name+" "+w+"x"+h+" scale "+scale+" content="+page.ActualHeight+" scroll="+root.ScrollableHeight+" id="+s.Get<TextBox>("Query").ActualWidth);
  if(name!="skip"){File.WriteAllBytes(@"QA\"+name+".png",Render(root,scale));}
 }

 // Render the actual hover setters in the off-screen test without moving the user's pointer.
 static void PreviewSearchHover(Studio s){
  var list=s.Get<ListBox>("SearchList");
  Layout(s,970,890,1,"skip");
  var row=(ListBoxItem)list.ItemContainerGenerator.ContainerFromIndex(1);
  var normal=(ListBoxItem)list.ItemContainerGenerator.ContainerFromIndex(0);
  var hover=row.Template.Triggers.OfType<Trigger>().Single(t=>t.Property==UIElement.IsMouseOverProperty);
  Assert((bool)hover.Value&&hover.Setters.Count==4,"search hover trigger");
  string markup;
  using(var reader=new StreamReader(typeof(Studio).Assembly.GetManifestResourceStream("Studio.xaml")))markup=reader.ReadToEnd();
  int start=markup.IndexOf("<ControlTemplate TargetType=\"ListBoxItem\">",markup.IndexOf("x:Key=\"SearchRow\""));
  int end=markup.IndexOf("</ControlTemplate>",start)+"</ControlTemplate>".Length;
  string template=markup.Substring(start,end-start).Replace("<ControlTemplate TargetType=","<ControlTemplate xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" TargetType=").Replace("Property=\"IsMouseOver\"","Property=\"IsEnabled\"");
  row.Template=(ControlTemplate)System.Windows.Markup.XamlReader.Parse(template);
  Layout(s,970,890,1,"latestHover");
  Assert(((Border)row.Template.FindName("SearchAccent",row)).Background!=null&&((Border)normal.Template.FindName("SearchAccent",normal)).Background==null,"single highlighted row");
  Assert(list.SelectedIndex==-1,"hover should not select a model");
  row.ClearValue(Control.TemplateProperty);
 }
 static string root=Path.GetFullPath(@"..\快连资源整理\小米耳机弹窗资源库");
 static byte[] Local(string path){return File.ReadAllBytes(Path.Combine(root,path));}
 static byte[][] samples;
 static void Same(byte[][] a,byte[][] b){Assert(a.Select(Rules.Sha).SequenceEqual(b.Select(Rules.Sha)),"All four images must match");}
 static void TestScanner(){
  DateTime t=new DateTime(2026,1,1,12,0,0);
  string path=Path.Combine("QA","events-"+Guid.NewGuid().ToString("N")+".txt");
  Func<int,int,int,int,string> log=(sec,major,minor,add)=>t.AddSeconds(sec).ToString("yyyy-MM-dd HH:mm:ss.fff",System.Globalization.CultureInfo.InvariantCulture)+
   " INFO [tws]mipods watcher notify observers info: major_id = ["+major+"], minor_id = ["+minor+"], discovery flag = [0], is add = ["+add+"]";
  try{
   File.WriteAllLines(path,new[]{log(-1,6,0,1),log(2,6,0,1),log(9,6,5,1),log(10,6,5,1),log(11,6,6,0),log(12,1,2,1),log(26,1,72,1),
    "2026-01-01 12:00:16.050 TRACE [tws]ParseDataSection: 2dfd01015000"+new string('0',40)+" type=0 dbm=-66"});
   var d=new Detector(null);d.error="DisabledByUser";d.CheckWatcher();Assert(d.Status.Contains("权限"),"permission error");d.Note("020101007D",-51,10);d.Note("020101007D",-47,12);
   var a=d.Resolve(path,t);
   var b=a.Single(h=>h.id=="01010605");
   Assert(a.Count==3&&b.post==2&&b.ManagerOnly,"V1 watcher not suppressed by V2; ignore stale, removal, ambiguous");
   Assert(a.Any(h=>h.id=="0201010050"&&h.peak==-66),"raw V2 log");
   var c=new Detector(null);c.Note("01010605",-52,10);
   Assert(c.Resolve(path,t).Single(h=>h.id=="01010605").post==2,"deduplicate sources");
   var shortV1=new byte[19];shortV1[0]=143;shortV1[1]=3;shortV1[2]=15;shortV1[3]=1;shortV1[4]=6;shortV1[5]=138;shortV1[13]=1;
   Assert(Detector.V1(shortV1)=="01010605","short V1 packet");
   shortV1[13]=0;Assert(Detector.V1(shortV1)==null,"incomplete V1");
   var v2=new byte[18];v2[0]=45;v2[1]=253;v2[2]=1;v2[3]=1;v2[4]=125;
   Assert(Detector.V2(v2)=="020101007D"&&Detector.PairId(1,125)=="020101007D","V2 byte order");
   Assert(Detector.PairId(1,2)==null&&Detector.PairId(6,5)=="01010605"&&Detector.PairId(6,6)=="01010606","unambiguous only");
   Assert(ModelEntry.All.All(m=>ModelEntry.ForId(m.id)==m&&ModelEntry.ForId(m.Code)==m),"catalog + aliases");
   Assert(ModelEntry.All.Count(m=>m.HasPopup)==184,"available materials");
   Assert(!ModelEntry.ForId("01011507").HasPopup&&ModelEntry.ForId("01013F00")==ModelEntry.ForId("020101007D"),"mapped resource");
   var s=new Studio();s.SetPermissionStatus(true);
   s.Get<TextBox>("PrepModel").Text="Redmi Bdus 3";s.TestResults(new List<Detector.Hit>{b},"");
   Assert(s.Hits.SelectedItem==null&&!s.Get<Button>("Accept").IsEnabled,"require manual selection");
   s.Hits.SelectedIndex=0;Pump();Layout(s,940,750,1,"scan-match");
   Assert(s.Get<TextBlock>("ScanMatch").Text.Contains("Redmi Buds 3")&&s.Get<CheckBox>("KeepScanName").IsChecked==false,"match despite typo");
   s.MaterialFetch=(url,max,token)=>Task.FromResult(Local(ModelEntry.ForId("01010605").files[0]));
   s.Get<Button>("Accept").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   for(int i=0;i<1300&&s.gif==null;i++){Pump();Thread.Sleep(10);}
   Assert(s.gif!=null&&s.model.Text=="Redmi Buds 3"&&s.pieces.All(p=>p!=null),"download matched catalog art");
   var keep=s.pieces.ToArray();
   s.Get<TextBox>("PrepModel").Text="我的耳机";s.TestResults(new List<Detector.Hit>{b},"");s.Hits.SelectedIndex=0;
   s.Get<CheckBox>("KeepScanName").IsChecked=true;Layout(s,440,660,1,"scan-narrow");
   s.MaterialFetch=(url,max,token)=>{throw new IOException("offline");};
   s.Get<Button>("Accept").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Pump();
   Assert(s.model.Text=="我的耳机","preserve name");Same(keep,s.pieces);
   s.Get<TextBox>("PrepModel").Text="";
   s.TestResults(new List<Detector.Hit>{new Detector.Hit{id="01011507",post=2,peak=-45},new Detector.Hit{id="020101007D",post=2,peak=-57},new Detector.Hit{id="0201FFAAAA",post=2,peak=-60}},"");
   s.Hits.SelectedIndex=0;Assert(s.Get<TextBlock>("ScanMatch").Text.Contains("暂缺"),"missing art not advertised");
   s.Hits.SelectedIndex=1;Assert(s.Get<TextBlock>("ScanMatch").Text.Contains("01013F00"),"mapped ID visible");
   Layout(s,940,760,1,"scan-multi");
   s.Hits.SelectedIndex=2;
   s.Get<Button>("Accept").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Assert(s.model.Text=="我的耳机"&&s.pieces.All(x=>x==null),"unknown ID gets editable name, no wrong art");
   s.TestResults(new List<Detector.Hit>(),"未收到蓝牙广播，请检查蓝牙开关与权限。");Layout(s,940,680,1,"scan-empty");
   s.Get<Button>("Retry").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   s.Get<Button>("BeginScan").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Pump();
   Assert(s.Get<FrameworkElement>("Live").Visibility==Visibility.Visible,"blank name scan");
   s.Get<Button>("CancelScan").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   s.win.Close();
   var wav=ScanChime.Wave;
   Assert(BitConverter.ToInt32(wav,40)==wav.Length-44&&BitConverter.ToInt32(wav,24)==44100,"chime PCM");
   File.WriteAllBytes(@"QA\MiBuds-Open.wav",wav);
   Console.WriteLine("PASS BLE frames / manager log / ID lookup / no name / typo / keep existing / WAV");
  }finally{if(File.Exists(path))File.Delete(path);}
 }
 static void FinishTask(Task task){
  var timer=System.Diagnostics.Stopwatch.StartNew();
  while(!task.IsCompleted&&timer.ElapsedMilliseconds<5000){Pump();Thread.Sleep(5);}
  Assert(task.IsCompleted,"update timeout");task.GetAwaiter().GetResult();Pump();
 }
 static void TestSettings(Studio s){
  Console.WriteLine("Startup: "+s.Get<TextBlock>("HealthConnectionTitle").Text);
  Assert(ConnectionSettings.Decode(0)==false&&ConnectionSettings.Decode(1)==true,"DWORD switch");
  Assert(ConnectionSettings.Decode(null)==null&&ConnectionSettings.Decode("0")==null&&ConnectionSettings.Decode(2)==null,"unknown switch");
  var options=new bool?[]{true,false,null};
  foreach(var off in options)foreach(var mode in options)
   foreach(var supply in new[]{PowerLineStatus.Online,PowerLineStatus.Offline,PowerLineStatus.Unknown}){
    var state=new ConnectionSettings(off,mode,supply);
    s.RenderConnectionSettings(state);
    Assert(state.Warning==(off!=false||mode!=false),"severity");
    Assert(state.Title.Contains("耳机快连"+(off==true?"已关闭":off==false?"已开启":"未确认")),"twsoff polarity");
    Assert(state.Title.Contains("互联节能模式"+(mode==true?"已开启":mode==false?"已关闭":"未确认")),"power switch");
    Assert(state.Advice.Contains(mode==true?"建议关闭":mode==false?"延长续航":"请核对"),"mode guidance");
    Assert(off!=true||state.Advice.Contains("请开启「耳机快连」"),"disabled fast connect");
    Assert((s.Get<TextBlock>("PrepSettings").Visibility==Visibility.Visible)==state.Warning,"scan help");
    Assert(s.Get<TextBlock>("HealthConnectionTitle").Text==state.Title,"health state");
   }
  var ac=new ConnectionSettings(false,true,PowerLineStatus.Online);
  var dc=new ConnectionSettings(false,true,PowerLineStatus.Offline);
  s.RenderConnectionSettings(ac);
  Assert(ac.Advice.Contains("拔掉电源后"),"AC warning");
  s.Get<Button>("DismissConnection").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  s.RenderConnectionSettings(ac);
  Assert(s.Get<Border>("ConnectionNotice").Visibility==Visibility.Collapsed,"remember dismissal");
  s.RenderConnectionSettings(dc);
  Assert(s.Get<Border>("ConnectionNotice").Visibility==Visibility.Visible&&dc.Advice.Contains("或接通电源"),"restore on power change");
  Assert(s.Get<Border>("QuickChip").Background.ToString()!=s.Get<Border>("SavingChip").Background.ToString()&&s.Get<Border>("SavingChip").Background.ToString()!=s.Get<Border>("PowerChip").Background.ToString(),"independent status colors");
  Layout(s,994,798,1,"battery");
  Layout(s,890,820,1,"camera-medium");
  s.RenderConnectionSettings(new ConnectionSettings(true,true,PowerLineStatus.Offline));
  int attempts=0;
  FinishTask(s.CheckOnlineAsync(()=>true,(url,proxy)=>{attempts++;throw new TaskCanceledException();}));
  Assert(attempts==2&&s.Get<Border>("NetworkNotice").Visibility==Visibility.Visible,"network banner after retries");
  Assert(s.Get<TextBlock>("OnlineDetail").Text.Contains("开启魔法")&&s.Get<TextBlock>("OnlineDetail").Text.Contains("连接超时"),"update help");
  Layout(s,970,800,1,"both-disabled-network");
  Layout(s,396,686,1,"settings-narrow");
  s.Get<Button>("DismissNetwork").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Assert(s.Get<Border>("NetworkNotice").Visibility==Visibility.Collapsed,"dismiss failure");
  s.Get<Button>("Updates").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Layout(s,970,770,1,"github-failure");
  FinishTask(s.CheckOnlineAsync(()=>false,(url,proxy)=>Task.FromResult(new ReleaseLookup.Reply{code=302,location="/gethub-15/MiPCBuds/releases/tag/v1.3"})));
  Assert(s.Get<TextBlock>("OnlineDetail").Text.Contains("最新正式版")&&!s.Get<TextBlock>("OnlineDetail").Text.Contains("魔法"),"successful retry");
  s.Get<Button>("Offline").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  s.CheckUpdateState(false,null);
  s.RenderConnectionSettings(null);
  Assert(s.Get<Border>("ConnectionNotice").Visibility==Visibility.Collapsed,"unsupported");
  s.Reload(false);
  Console.WriteLine("PASS 27 settings states / dismiss / power transition / timeout and retry");
 }
 static void TestEditorControls(){
  var s=new Studio();
  var clear=s.Get<Button>("ClearQuery");
  var combo=s.Get<ComboBox>("Refs");
  var installed=s.pods.Items.Cast<Pod>().ToArray();
  Action reset=()=>{
   Assert(clear.IsEnabled,"clear enabled");
   clear.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Pump();
   Assert(s.Query.Text==""&&!s.Query.IsReadOnly&&s.model.Text==""&&s.gif==null&&s.pieces.All(x=>x==null),"clear draft");
   Assert(combo.Items.Count==0&&combo.Visibility==Visibility.Collapsed&&s.Get<Border>("Drop").Visibility==Visibility.Collapsed,"clear choices");
   Assert(s.Get<Button>("Apply").Visibility==Visibility.Collapsed&&s.Get<Viewbox>("Welcome").Visibility==Visibility.Visible&&!clear.IsEnabled,"back to initial state");
   Assert(installed.SequenceEqual(s.pods.Items.Cast<Pod>()),"applied items preserved");
  };
  s.Query.Text="Redmi";
  reset();
  var row=ModelEntry.All.Single(x=>x.id=="01011B07");
  s.MaterialFetch=(url,max,token)=>{throw new IOException("测试离线");};
  s.SelectItem(row);
  for(int i=0;i<20;i++){Pump();Thread.Sleep(5);}
  Layout(s,994,860,1,"reference");
  Assert(combo.Items.Count==row.refs.Length+1&&combo.SelectedIndex==0,"reference options");
  var caption=(TextBlock)combo.Template.FindName("ReferenceText",combo);
  Assert(caption.Text=="选择参考动画","reference prompt");
  var menu=(Border)combo.Template.FindName("ReferenceMenu",combo);
  var borrowed=ModelEntry.All.Single(x=>x.id==row.refs[0]);
  s.MaterialFetch=(url,max,token)=>Task.FromResult(Local(borrowed.files[0]));
  s.model.Text="我的 Redmi Buds 6 Lite";
  combo.SelectedIndex=1;
  for(int i=0;i<800&&s.gif==null;i++){Pump();Thread.Sleep(10);}
  Pump();
  Assert(s.gif!=null&&caption.Text==borrowed.Title&&s.model.Text=="我的 Redmi Buds 6 Lite"&&s.Get<TextBlock>("Chosen").Text==row.Codes,"borrow animation only");
  Layout(s,994,847,1,"reference-selected");
  Action checkIcons=()=>{
   var pen=s.Get<Button>("EditName");
   var first=(Viewbox)clear.Content;var second=(Viewbox)pen.Content;
   var page=s.Get<Grid>("Page");
   Assert(first.RenderSize==second.RenderSize&&first.ActualWidth==17&&first.ActualHeight==17,"matching icon sizes");
   Assert(Math.Abs(first.TranslatePoint(new Point(),page).X-second.TranslatePoint(new Point(),page).X)<0.1,"aligned field actions");
   Assert(clear.RenderSize==pen.RenderSize&&!Walk<TextBlock>(clear).Any()&&((SolidColorBrush)clear.Background).Color.A==0,"clear icon only");
  };
  checkIcons();
  Action<string> renderMenu=name=>{
   var constraint=new Size(combo.ActualWidth,Double.PositiveInfinity);
   menu.Measure(constraint);menu.Arrange(new Rect(menu.DesiredSize));menu.UpdateLayout();Pump();
   Assert(Math.Abs(combo.ActualWidth-menu.ActualWidth)<2&&menu.ActualHeight>110,"reference popup size "+menu.RenderSize);
   Assert(Walk<ComboBoxItem>(menu).Count()==combo.Items.Count,"reference rows");
   Assert(Walk<TextBlock>(menu).Any(t=>t.Text==borrowed.Codes),"region and id");
   File.WriteAllBytes(@"QA\"+name+".png",Render(menu,1.5));
  };
  renderMenu("reference-menu");
  Layout(s,396,760,1,"reference-narrow");checkIcons();renderMenu("reference-menu-narrow");
  var share=s.Get<CheckBox>("ShareAll");share.IsChecked=true;share.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  reset();
  Assert(share.IsChecked==false,"clear shared mode");
  s.SelectItem(row,false);
  s.Query.RaiseEvent(new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice,0,System.Windows.Input.MouseButton.Left){RoutedEvent=UIElement.PreviewMouseLeftButtonDownEvent});
  reset();
  var started=new ManualResetEventSlim();
  var pending=new TaskCompletionSource<byte[]>();
  bool cancelled=false;
  s.MaterialFetch=(url,max,token)=>{token.Register(()=>cancelled=true);started.Set();return pending.Task;};
  s.SelectItem(borrowed);Assert(started.Wait(3000),"pending request");
  reset();
  pending.SetResult(Local(borrowed.files[0]));
  for(int i=0;i<30;i++){Pump();Thread.Sleep(5);}
  Assert(cancelled&&s.gif==null&&s.Get<TextBlock>("Transfer").Text=="","stale download after clear");
  Layout(s,994,798,1,"editor-cleared");
  // Exercise the real WPF template and both directions of its toggle binding in a transparent window.
  s.SelectItem(ModelEntry.All.OrderByDescending(x=>x.refs.Length).First(),false);
  s.win.Opacity=0;s.win.ShowInTaskbar=false;s.win.ShowActivated=false;
  var root=(ScrollViewer)s.win.Content;root.ClearValue(FrameworkElement.WidthProperty);root.ClearValue(FrameworkElement.HeightProperty);
  var popup=(System.Windows.Controls.Primitives.Popup)combo.Template.FindName("PART_Popup",combo);
  var toggle=(System.Windows.Controls.Primitives.ToggleButton)combo.Template.FindName("ReferenceToggle",combo);
  popup.PopupAnimation=System.Windows.Controls.Primitives.PopupAnimation.None;
  menu.Opacity=0;
  try{
   s.win.Show();Pump();
   toggle.SetCurrentValue(System.Windows.Controls.Primitives.ToggleButton.IsCheckedProperty,true);Pump();
   Assert(popup.IsOpen&&combo.IsDropDownOpen&&Math.Abs(menu.ActualWidth-combo.ActualWidth)<2,"reference menu opens full width");
   var scroll=Walk<ScrollViewer>(menu).First();
   Assert(scroll.ScrollableHeight>0&&scroll.ScrollableWidth<1,"long reference menu scrolls vertically");
   scroll.ScrollToBottom();Pump();
   Assert(scroll.VerticalOffset>0,"last reference reachable");
   combo.IsDropDownOpen=false;Pump();
   Assert(!popup.IsOpen&&toggle.IsChecked==false,"reference menu closes");
  }finally{s.win.Close();}
  Console.WriteLine("PASS clear / reselect / reference menu / original id and name / async cancellation");
 }
 static void TestCamera(){
  var empty=new string[0];
  var start="2027-01-02 13:08:13.8570 [1] INFO App-OnLaunched, createdNew: True ";
  var begin="2027-01-02 13:08:17,665 INFO 101 MultiCamera.cpp 695: [multicamera] GetlocalCamera begin";
  var success="2027-01-02 13:08:17.7310 [1] DEBUG SynergyUIService-MiSmartShareClrWrapper.ICameraCooperationWrapperUI.OnAddLocalCamera, OnAddLocalCamera:devicename:XiaoMi WebCam ";
  var fail="2027-01-02 13:08:17.7310 [1] DEBUG SynergyUIService-MiSmartShareClrWrapper.ICameraCooperationWrapperUI.ExceptionCallback, ExceptionCallback: kLOCAL_CAMERA_DISABLED";
  var other=fail.Replace("kLOCAL_CAMERA_DISABLED","kPERMISSION_PROMPT");
  var zero="2027-01-02 13:08:17,731 INFO 101 MultiCamera.cpp 75: [multicamera] GetLocalCameraResolution size:0";
  var native="2027-01-02 13:08:17,722 INFO 101 [multicamera] OnException, exception_id: 3";
  var failed=CameraReport.Parse(new[]{start,other,fail},empty,new[]{begin,zero});
  var passed=CameraReport.Parse(new[]{start,success,other},empty,new[]{begin,zero});
  Assert(failed.outcome==CameraReport.Outcome.Disabled&&passed.outcome==CameraReport.Outcome.Passed&&passed.device=="XiaoMi WebCam","camera events");
  Assert(CameraReport.Parse(new[]{start},new[]{native},new[]{begin}).outcome==CameraReport.Outcome.Disabled,"native error 3");
  Assert(CameraReport.Parse(new[]{start},empty,new[]{begin,zero,native+"0"}).outcome==CameraReport.Outcome.Unknown,"zero size and error 30");
  Assert(CameraReport.Parse(new[]{start,fail,start.Replace("13:08","13:09")},new[]{native},empty).outcome==CameraReport.Outcome.Unknown,"old launch");
  Assert(CameraReport.Parse(new[]{start,fail},empty,new[]{begin.Replace("13:08","13:09")}).outcome==CameraReport.Outcome.Unknown,"new scan");
  Assert(CameraReport.Parse(new[]{fail},empty,empty).outcome==CameraReport.Outcome.Unknown,"no launch");
  CameraFilter.CheckWrapper();
  string dir=Path.GetFullPath(Path.Combine("QA","sandbox","camera-"+Guid.NewGuid().ToString("N")));
  Directory.CreateDirectory(Path.Combine(dir,"Assets","earphone"));
  string ui=Path.Combine(dir,Snapshot.Ui),lib=Path.Combine(dir,Snapshot.Lib);
  File.WriteAllBytes(ui,PopupTitle.Stock(Manager.Folder));
  File.WriteAllBytes(lib,new Store(Manager.Folder).baseline);
  var initial=new Health(dir);
  Assert(initial.stock,"stock camera fixture");
  var window=new Studio();
  window.Get<Button>("CameraEntry").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Console.WriteLine("Camera local: "+window.Get<TextBlock>("CameraVerdict").Text+" "+window.Get<TextBlock>("CameraReason").Text);
  Layout(window,994,798,1,"camera-local");
  window.RenderCamera(failed,initial);
  var mode=window.Get<Border>("CameraModeCard");
  var verdict=window.Get<Border>("CameraResultCard");
  Assert(Grid.GetRow(verdict)==0&&Grid.GetRow(mode)==1&&window.Get<TextBlock>("CameraVerdict").Text=="检测未通过","initial detection first");
  Layout(window,994,798,1,"camera-failed");
  Assert(window.Get<Button>("FixCamera").IsEnabled&&!window.Get<Button>("UndoCamera").IsEnabled,"fix available");
  window.RenderCamera(new CameraReport(),initial);
  Assert(!window.Get<Button>("FixCamera").IsEnabled,"unconfirmed no patch");
  window.RenderCamera(passed,initial);
  Assert(!window.Get<Button>("FixCamera").IsEnabled,"passed no patch");
  PopupTitle.SimulateFailure=true;
  bool rolled=false;
  try{PopupTitle.SetCamera(dir,initial.identity,true);}catch(IOException){rolled=true;}finally{PopupTitle.SimulateFailure=false;}
  Assert(rolled&&new Health(dir).stock,"camera rollback");
  PopupTitle.SetCamera(dir,initial.identity,true);
  var muted=new Health(dir);
  Rules.Check(lib,Health.Original);Rules.Check(ui+PopupTitle.Suffix,UIBack.Stock);
  Assert(muted.camera&&!muted.aliases&&muted.ready,"camera only");
  window.RenderCamera(failed,muted);
  Assert(Grid.GetRow(mode)==0&&Grid.GetRow(verdict)==1&&window.Get<TextBlock>("CameraMode").Text.Contains("已隐藏"),"verified filter first");
  Assert(window.Get<TextBlock>("CameraVerdict").Text=="修改后检测已通过"&&window.Get<TextBlock>("CameraReason").Text.Contains("异常 3")&&
   verdict.Background.ToString()=="#FFDDF6EC"&&window.Get<TextBlock>("HealthCamera").Text.Contains("已通过"),"filter verified despite camera log");
  Assert(!window.Get<Button>("FixCamera").IsEnabled&&window.Get<Button>("UndoCamera").IsEnabled,"undo available");
  Layout(window,994,798,1,"camera-muted");
  Layout(window,396,740,1,"camera-narrow");
  var cameraOnly=Snapshot.Open(muted.Backup(Path.Combine(dir,"camera.zip")));
  Assert(cameraOnly.camera&&cameraOnly.component==null&&new SnapshotPlan(dir,cameraOnly).Identical,"camera only archive");
  PopupTitle.SetCamera(dir,muted.identity,false);
  Rules.Check(ui,UIBack.Stock);
  window.RenderCamera(failed,new Health(dir));
  Assert(Grid.GetRow(verdict)==0&&Grid.GetRow(mode)==1&&window.Get<TextBlock>("CameraVerdict").Text=="检测未通过"&&window.Get<Button>("FixCamera").IsEnabled,"camera undo restores verdict");
  new SnapshotPlan(dir,cameraOnly).Apply(null);
  var gifs=Snapshot.Pictures.Select(n=>File.ReadAllBytes(Path.Combine("Source","Demo",n))).ToArray();
  var pod=new Pod("01010605","自定义耳机");
  new Store(dir).Add(pod,gifs);
  var both=new Health(dir);
  Assert(both.camera&&both.aliases&&both.ready,"aliases retain camera");
  Assert(PopupTitle.Matches(dir,both.data,both.identity.Split(':')[1]),"combined title verification");
  var archive=Snapshot.Open(both.Backup(Path.Combine(dir,"both.zip")));
  Assert(archive.camera&&archive.personalized&&new SnapshotPlan(dir,archive).Identical,"archive both");
  window.folder=dir;
  window.Get<Button>("Refresh").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Assert(window.Get<TextBlock>("HealthCameraMode").Text.Contains("已隐藏")&&window.Get<Button>("RestoreStock").IsEnabled,"health camera");
  Layout(window,994,875,1,"camera-health");
  PopupTitle.SetCamera(dir,both.identity,false);
  Rules.Check(lib,both.identity.Split(':')[0]);
  var titles=new Health(dir);
  Assert(titles.aliases&&!titles.camera&&titles.ready,"camera undo preserves aliases");
  PopupTitle.SetCamera(dir,titles.identity,true);
  Assert(new Health(dir).identity==both.identity,"deterministic combined UI");
  new Store(dir).Remove(null);Assert(new Health(dir).identity==muted.identity,"remove preserves filter");
  new Health(dir).Restore();
  Assert(new Health(dir).stock,"camera full restore");
  new SnapshotPlan(dir,archive).Apply(null);
  var back=new Health(dir);Assert(back.camera&&back.aliases&&back.identity==both.identity,"combined reimport");
  back.Restore();
  Rules.Check(ui,UIBack.Stock);Rules.Check(lib,Health.Original);
  var broken=File.ReadAllBytes(ui);broken[400]^=1;File.WriteAllBytes(ui,broken);
  Assert(!new Health(dir).ready&&!new Health(dir).stock,"unknown changes");
  bool stopped=false;try{PopupTitle.SetCamera(dir,initial.identity,true);}catch(InvalidOperationException){stopped=true;}
  Assert(stopped&&broken.SequenceEqual(File.ReadAllBytes(ui)),"unknown UI refused");
  Console.WriteLine("PASS camera evidence / stock / combined / rollback / undo / backup / restore / unknown UI");
 }
 static void TestSwap(){
  var dir=Path.GetFullPath(Path.Combine("QA","sandbox","update-"+Guid.NewGuid().ToString("N")));
  Directory.CreateDirectory(dir);
  var probe=Path.Combine(dir,"Probe.exe");
  var target=Releases.Target(probe,Releases.ParseTag("v1.4"));
  File.Copy(Releases.ProgramPath,probe,false);
  using(var child=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(probe,"swap-child"){UseShellExecute=false,CreateNoWindow=true})){
   Assert(child.WaitForExit(12000)&&child.ExitCode==0,"live swap");
  }
  for(int i=0;i<100&&Directory.GetFiles(dir,"*.previous").Length!=0;i++)Thread.Sleep(100);
  Assert(Path.GetFileName(target)=="MiBudsStudio-v1.4.exe"&&File.Exists(target)&&Directory.GetFiles(dir).Length==1,"only new EXE after restart");
  var stage=Path.Combine(dir,"next");
  File.WriteAllText(probe,"old");File.WriteAllText(stage,"new");
  bool conflict=false;
  try{Releases.Swap(probe,stage,target,f=>{});}catch(InvalidOperationException){conflict=true;}
  Assert(conflict&&File.ReadAllText(probe)=="old"&&File.ReadAllText(stage)=="new","protect existing target");
  Rules.Check(target,Rules.Sha(Rules.Read(Releases.ProgramPath)));
  string next=Releases.Target(probe,Releases.ParseTag("v1.5"));
  try{Releases.Swap(probe,stage,next,f=>{throw new IOException();});}catch(IOException){}
  Assert(File.ReadAllText(probe)=="old"&&File.ReadAllText(stage)=="new"&&!File.Exists(next)&&Directory.GetFiles(dir,"*.previous").Length==0,"versioned rollback");
  string legacy=Path.Combine(dir,"MiBudsStudio-v1.2.exe");
  string unrelated=legacy+"."+Guid.NewGuid().ToString("N")+".previous";
  File.WriteAllText(unrelated,"unrelated");File.Copy(Releases.ProgramPath,legacy);
  using(var child=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(legacy,"legacy-restarted"){UseShellExecute=false,CreateNoWindow=true})){
   Assert(child.WaitForExit(12000)&&child.ExitCode==0,"old updater launches under v1.2 name");
  }
  Assert(!File.Exists(legacy)&&File.Exists(Path.Combine(dir,"MiBudsStudio-v1.3.exe"))&&File.ReadAllText(unrelated)=="unrelated","legacy rename preserves unrelated files");
  Console.WriteLine("PASS running EXE versioned swap / restart / cleanup / conflict / rollback");
 }
 [STAThread]static int Main(string[] args){
  EmbeddedLibrary.Init();
  try{
   if(args.Length==1&&args[0]=="swap"){TestSwap();return 0;}
   if(args.Length==1&&(args[0]=="swap-restarted"||args[0]=="legacy-restarted")){
    Assert(Releases.ProgramPath.StartsWith(Path.GetFullPath(@"QA\sandbox")+"\\",StringComparison.OrdinalIgnoreCase),"fixture only");
    Releases.RepairLegacyName();
    var v=args[0]=="swap-restarted"?new Version(1,4,0,0):Releases.Current;
    Assert(Path.GetFileName(Releases.ProgramPath)=="MiBudsStudio-v"+v.ToString(2)+".exe","restart name");
    Releases.CleanupAfterStart(Releases.ProgramPath,v);
    return 0;
   }
   if(args.Length==1&&args[0]=="swap-child"){
    string active=Releases.ProgramPath;
    Assert(Path.GetFileName(active)=="Probe.exe"&&active.StartsWith(Path.GetFullPath(@"QA\sandbox")+"\\",StringComparison.OrdinalIgnoreCase),"fixture only");
    string candidate=active+".next";
    File.Copy(active,candidate,false);
    Releases.Swap(active,candidate,Releases.Target(active,Releases.ParseTag("v1.4")),f=>{
     using(var child=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(f,"swap-restarted"){UseShellExecute=false,CreateNoWindow=true})){
      Assert(child!=null,"restart");
     }
    });
    return 0;
   }
   if(args.Length>0&&args[0]=="check-update"){
    try{
     var hit=ReleaseLookup.Check(ReleaseLookup.Query,ReleaseLookup.UsesProxy(),Console.WriteLine).GetAwaiter().GetResult();
     Console.WriteLine(hit.route+" "+hit.label+" "+hit.detail);return 0;
    }catch(Exception e){Console.WriteLine(e.Message);return 1;}
   }
   if(args.Length>0&&args[0]=="title"){
    var a=new Store(Manager.Folder);
    Assert(PopupTitle.CheckFixture(a),"getter test");
    var list=new[]{new Pod("01010605","自定义耳机"),new Pod("020101007D","自定义耳夹")};
    var one=PopupTitle.Build(Manager.Folder,a,list);
    var two=PopupTitle.Build(Manager.Folder,a,list.Reverse());
    Assert(one.SequenceEqual(two),"title reproducibility");Console.WriteLine("Title OK "+one.Length+" "+Rules.Sha(one));return 0;
   }
   if(args.Length>0&&args[0]=="net"){
    foreach(string url in new[]{ModelEntry.All.Single(x=>x.id=="01010605").urls[0],ModelEntry.All[0].Raw(0,false),ModelEntry.All[0].Raw(0,true)}){
     try{var bytes=Download.Read(url,Animation.Limit,CancellationToken.None).GetAwaiter().GetResult();Console.WriteLine(new Uri(url).Host+" "+bytes.Length);}
     catch(Exception e){Console.WriteLine(new Uri(url).Host+" "+e.GetBaseException().Message);}
    }return 0;
   }
   SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
   if(args.Length>0&&args[0]=="radio"){
    using(var radioProbe=new Detector(null)){
     radioProbe.Begin();Thread.Sleep(1000);radioProbe.CheckWatcher();Thread.Sleep(5000);Console.WriteLine(radioProbe.ScanStats);
     return radioProbe.error==""?0:1;
    }
   }
   if(args.Length>0&&args[0]=="replay"){
    var when=DateTime.ParseExact(args[1],"yyyyMMddHHmmss",System.Globalization.CultureInfo.InvariantCulture);
    var replay=new Detector(null).Resolve(Detector.LogPath,when);
    foreach(var h in replay)Console.WriteLine("ID "+h.id+" post="+h.post+" pre="+h.pre+" manager="+h.managerPost+" match="+(ModelEntry.ForId(h.id)==null?"unknown":ModelEntry.ForId(h.id).Title));
    return replay.Count==0?1:0;
   }
   if(args.Length==0||args[0]=="editor"){TestEditorControls();if(args.Length!=0)return 0;}
   if(args.Length==0||args[0]=="camera"){TestCamera();if(args.Length!=0)return 0;}
   if(args.Length>0&&args[0]=="settings"){var window=new Studio();TestSettings(window);Layout(window,994,798,1,"home");return 0;}
   if(args.Length>0&&args[0]=="scan"){TestScanner();return 0;}
   TestScanner();
   var s=new Studio();
   Assert(s.win.Title=="MiBuds Studio v1.3"&&Releases.Current==new Version(1,3,0,0),"assembly branding");
   Assert(!Releases.ParseTag("MiBudsStudio-v1.3").Newer,"same release");
   TestSettings(s);
   s.ShowManagerVersion("未安装");Layout(s,440,650,1,"missing");
   Assert(s.Get<Border>("ManagerBadge").Background.ToString()=="#FFD54B58","missing");
   s.ShowManagerVersion("6.0.0.0");Layout(s,970,770,1,"mismatch");
   Assert(s.Get<Border>("ManagerBadge").Background.ToString()=="#FFCF760D","mismatch");
   s.Reload(false);Layout(s,970,770,1,"home");
   Assert(s.Get<Border>("ManagerBadge").Background.ToString()=="#FF07976F","match");
   Assert(s.win.FindName("LoadZip")==null&&s.pieces.All(b=>b==null)&&s.gif==null,"demo cannot be applied");
   Assert(s.win.FindName("StateButtons")==null,"no phase buttons");
   var samplesPath=Path.GetFullPath(@"Source\Demo");
   var share=s.Get<CheckBox>("ShareAll");
   for(int i=0;i<4;i++){
    s.SetImages(new byte[4][]);
    s.ImportAt(Path.Combine(samplesPath,Snapshot.Pictures[i]),i);
    Assert(s.pieces.Count(a=>a!=null)==1&&s.pieces[i]!=null,"uploaded tile "+i);
    share.IsChecked=true;share.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    Assert(s.pieces.All(a=>a!=null&&a==s.pieces[i]),"share from "+i);
    share.IsChecked=false;share.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    Assert(s.pieces.Count(a=>a!=null)==1,"restore previous tiles");
   }
   s.SetImages(new byte[4][]);
   Console.WriteLine("PASS demo isolation / share from every tile");
   Assert(s.Get<Border>("Drop").Visibility==Visibility.Collapsed&&s.Get<Button>("Apply").Visibility==Visibility.Collapsed,"initial");
   Assert(!s.Get<Border>("Step3").IsHitTestVisible&&s.Get<TextBlock>("StepLabel3").Text=="应用配置"&&s.win.FindName("Tray")==null,"no background, read-only steps");
   s.Get<Button>("Updates").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Layout(s,970,770,1,"updates");
   s.CheckUpdateState(true,null);Assert((string)s.Get<Button>("CheckOnce").Content=="重新检测更新","retry");
   s.CheckUpdateState(false,Releases.ParseTag("v1.4"));Assert((string)s.Get<Button>("CheckOnce").Content=="立即更新","new");
   s.CheckUpdateState(false,Releases.ParseTag("v1.3"));Assert((string)s.Get<Button>("CheckOnce").Content=="再次检测更新","same");
   s.CheckUpdateState(false,null);
   s.Get<Button>("Offline").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   s.Query.Text="小 米";
   Layout(s,970,770,1,"dropdown");
   Assert(s.Get<Border>("Drop").Visibility==Visibility.Visible,"dropdown");
   Assert(ModelEntry.All.Length==234&&ModelEntry.All.Count(i=>i.refs.Length>0)==48,"index");
   Assert(ModelEntry.Search("小 米 b U d s 6").Any(x=>x.id=="01013900"),"xiaomi");
   Assert(ModelEntry.Search("红米BUDS 3").Any(x=>x.id=="01010605"),"redmi");
   Assert(ModelEntry.Search("02 01 01 007D").First().id=="01013F00","mapped");
   s.MaterialFetch=(url,max,token)=>{throw new IOException("测试离线");};
   s.Query.Text="01011B07";
   s.Get<ListBox>("SearchList").SelectedIndex=0;
   for(int i=0;i<15;i++){Pump();Thread.Sleep(10);}
   Layout(s,970,770,1,"reference");
   s.Get<Button>("ClearQuery").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   s.Query.Text="01010605";
   s.MaterialFetch=(url,max,token)=>Task.FromResult(Local(ModelEntry.All.Single(x=>x.id=="01010605").files[0]));
   s.Get<ListBox>("SearchList").SelectedIndex=0;
   for(int i=0;i<1100&&s.gif==null;i++){Pump();Thread.Sleep(10);}
   Layout(s,970,770,1,"downloaded");Assert(s.gif!=null,"download");
   Assert(s.Query.Text.Contains("Redmi Buds 3")&&s.Query.IsReadOnly&&s.Get<Button>("ClearQuery").ToolTip.ToString().Contains("清空"),"selection");
   Assert(s.Get<Button>("Apply").IsEnabled&&s.Get<TextBlock>("ApplyText").Text=="应用选定耳机配置","apply on factory");
   Assert(s.Get<TextBlock>("Transfer").Text=="小米原址下载成功 · 弹窗素材已准备好","transfer");
   samples=s.pieces.ToArray();
   s.ImportAt(Path.Combine(samplesPath,"find.gif"),0);Assert(s.Modified(0)&&!s.Modified(3),"one custom");
   Assert(s.Get<Button>("SyncConnected").Visibility==Visibility.Visible,"offer connected");
   s.Get<Button>("SyncConnected").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Assert(s.Modified(0)&&s.Modified(3)&&s.pieces[0]==s.pieces[3]&&!s.Modified(1)&&!s.Modified(2),"copy discovery");
   s.RestoreTile(3);Assert(!s.Modified(3)&&s.Modified(0),"independent restore");
   Layout(s,970,770,1,"revert");
   s.RestoreTile(0);s.ImportAt(Path.Combine(samplesPath,"find.gif"),0);
   Layout(s,970,770,1,"custom");
   s.RestoreTile(0);Same(s.pieces,samples);
   share.IsChecked=true;share.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   s.RestoreTile(3);Assert(share.IsChecked==false&&!s.Modified(3)&&s.Modified(2),"unshare single restore");
   s.SetImages(samples);
   bool blurred=false;
   s.Modal(()=>{blurred=((UIElement)s.win.Content).Effect is System.Windows.Media.Effects.BlurEffect;return true;});
   Assert(blurred&&((UIElement)s.win.Content).Effect==null,"modal blur");
   Console.WriteLine("PASS overlay / individual undo / connected copy / unshare / modal blur");
   s.SetImages(new byte[][]{null,samples[1],samples[2],null});
   Assert(s.gif==null&&s.Get<Button>("Apply").IsEnabled&&s.MissingMessage().Contains("发现」「已连接")&&!s.MissingMessage().Contains("重置"),"missing prompt");
   Layout(s,970,770,1,"partial");
   s.SetImages(samples);
   s.PreviewProfile(Profile.Four(new Pod("01010605","Redmi Buds 3"),samples),"Demo.buds");
   Layout(s,970,770,1,"details");Assert(s.Get<System.Windows.Controls.Primitives.UniformGrid>("InspectArt").Children.Count==4,"detail");
   s.Get<Button>("CancelBackup").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   var d=new Store(Manager.Folder);
   Assert(PopupTitle.CheckFixture(d),"paired rename");Console.WriteLine("PASS name after paired-device callback / all states / other devices");
   Console.WriteLine("Manager "+Manager.Detect()+" stock="+d.StockBase);
   var mouse=new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice,0,System.Windows.Input.MouseButton.Left){RoutedEvent=UIElement.PreviewMouseLeftButtonDownEvent};
   s.Query.RaiseEvent(mouse);
   Assert(!s.Query.IsReadOnly&&s.Get<Border>("Drop").Visibility==Visibility.Visible,"click to reselect");
   s.MaterialFetch=(url,max,token)=>{throw new IOException("offline");};
   s.SelectItem(ModelEntry.All.First(x=>x.Legacy));
   Pump();Layout(s,970,770,1,"legacy");Assert(s.Get<FrameworkElement>("ScanWarning").Visibility==Visibility.Visible,"warning");
   if(args.Length>0&&args[0]=="ui")return 0;
   var failed=new List<string>();
   foreach(var row in ModelEntry.All){
    if(!row.Legacy)try{d.Build(new[]{new Pod(row.Code,row.name)});}catch(Exception e){failed.Add(row.id+":"+e.Message);}
    for(int i=0;i<row.files.Length;i++){
     var f=Local(row.files[i]);Assert(Rules.Sha(f)==row.hashes[i],"hash "+row.id);
     if(row.files.Length==4)Picture.ValidateGif(f);
    }
   }
   Assert(failed.Count==3,"unexpected registration conflict");
   Console.WriteLine("Catalog restrictions "+String.Join(",",failed));
   var pod=new Pod("01010605","我的耳机");
   var profile=Profile.Four(pod,samples);var copy=Profile.Load(profile.Pack());Same(samples,copy.Images);
   var legacy=Profile.Load(new Profile(pod,samples[0]).Pack());Same(legacy.Images,Enumerable.Repeat(samples[0],4).ToArray());
   s.LoadProfile(copy);Layout(s,970,770,1,"filled");Layout(s,440,650,1,"small");
   s.model.Text="小米专属";Assert(s.gif!=null,"rename");
   var cb=s.Get<CheckBox>("ShareAll");cb.IsChecked=true;cb.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Assert(s.pieces.Distinct().Count()==1,"share");
   cb.IsChecked=false;cb.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Same(samples,s.pieces);
   s.Get<Button>("ClearQuery").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Assert(s.Get<Button>("Apply").Visibility==Visibility.Collapsed&&s.Get<Button>("Scan").Visibility==Visibility.Visible,"reset selection UI");
   s.Query.Text="红米 buds 3";Layout(s,970,770,1,"filter");
   var dir=Path.GetFullPath(Path.Combine("QA","sandbox",Guid.NewGuid().ToString("N")));
   Directory.CreateDirectory(Path.Combine(dir,"Assets","earphone"));
   File.WriteAllBytes(Path.Combine(dir,Snapshot.Lib),d.baseline);
   TestSwap();
   File.WriteAllBytes(Path.Combine(dir,Snapshot.Ui),PopupTitle.Stock(Manager.Folder));
   var store=new Store(dir);
   PopupTitle.SimulateFailure=true;bool rolledBack=false;
   try{store.Add(pod,samples);}catch(IOException){rolledBack=true;}finally{PopupTitle.SimulateFailure=false;}
   Assert(rolledBack&&!Directory.Exists(store.Dir(pod)),"failed add retained images");
   Rules.Check(Path.Combine(dir,Snapshot.Ui),UIBack.Stock);Rules.Check(Path.Combine(dir,Snapshot.Lib),Health.Original);
   s.folder=dir;s.Reload(false);s.LoadProfile(Profile.Four(pod,samples));
   share.IsChecked=true;share.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Assert(s.pieces.Distinct().Count()==1&&s.model.Text==pod.Name,"custom title shared");
   store.Add(pod,s.pieces);s.Reload(false);s.FinishApplied(pod);Pump();
   var banner=s.Get<Border>("AppliedNotice");var message=s.Get<TextBlock>("AppliedText");
   Assert(banner.Visibility==Visibility.Visible&&message.Text.StartsWith(pod.Name+" 配置已应用。"),"uses the custom name");
   Assert(share.IsChecked==false&&s.pieces.All(x=>x==null)&&s.model.Text==""&&s.Query.Text=="","shared custom apply reset");
   s.ImportAt(Path.Combine(samplesPath,Snapshot.Pictures[2]),2);
   Assert(s.pieces.Count(x=>x!=null)==1&&s.pieces[2]!=null,"next config independent");
   Console.WriteLine("PASS shared config, custom name and independent next draft");
   store=new Store(dir);store.Add(pod,samples);
   Assert(new Health(dir).ready,"custom title applied");
   var reloaded=new Store(dir);var p=reloaded.pods.Single();Same(samples,Profile.Installed(reloaded,p).Images);
   reloaded.Add(new Pod(p.Id,"Redmi Buds 3"),samples.Reverse().ToArray());
   reloaded=new Store(dir);Same(samples.Reverse().ToArray(),Profile.Installed(reloaded,reloaded.pods.Single()).Images);
   reloaded.Add(new Pod("020101007D","Clip Neo"),samples);
   Assert(new Store(dir).pods.Count==2,"native+extension");
   foreach(string name in new[]{Snapshot.Ui,Snapshot.Lib+".RB3-original.bak",Snapshot.Ui+".RB3-UI-original.bak"}){
    string src=Path.Combine(Manager.Folder,name);
    if(File.Exists(src)&&!File.Exists(Path.Combine(dir,name)))File.Copy(src,Path.Combine(dir,name));
   }
   string primary=Path.Combine(dir,"Assets","earphone","0605");Directory.CreateDirectory(primary);
   foreach(var n in Snapshot.Pictures)File.Copy(Path.Combine(d.assets,"0605",n),Path.Combine(primary,n));
   var health=new Health(dir);Console.WriteLine("Backup "+health.state);
   Assert(health.ready,"fixture must be recoverable");
   var archive=Snapshot.Open(health.Backup(Path.Combine(dir,"backup.zip")));
   Assert(new SnapshotPlan(dir,archive).Identical,"snapshot round trip");
   var recovered=archive.profiles.First(x=>x.Pod.Id==pod.Id);
   Same(samples.Reverse().ToArray(),recovered.Images);
   Console.WriteLine("PASS full backup");
   s.folder=dir;s.Reload(false);
   s.LoadProfile(Profile.Four(new Pod("01010605","Redmi Buds 3"),samples));
   Assert(s.pods.Items.Count==2,"applied count");
   s.pods.SelectAll();Pump();
   Assert(s.Get<TextBlock>("Count").Text=="共 2 项  ·  已选 2 项","multi-select count");
   s.pods.SelectedItems.RemoveAt(1);Pump();Layout(s,970,870,1,"applied");
   Assert(s.Get<TextBlock>("Count").Text=="共 2 项  ·  已选 1 项","unselect");
   var listItem=(ListBoxItem)s.pods.ItemContainerGenerator.ContainerFromIndex(0);
   var detail=Walk<Button>(listItem).First(x=>Object.Equals(x.Tag,"DeviceDetails"));
   detail.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Layout(s,970,770,1,"appliedDetails");
   Assert(s.Get<System.Windows.Controls.Primitives.UniformGrid>("InspectArt").Children.Count==4,"applied four");
   s.Get<Button>("EditInstalled").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Pump();Same(samples.Reverse().ToArray(),s.pieces);
   Assert(s.model.Text=="Redmi Buds 3","read installed name");
   var saved=(Pod)s.pods.Items[0];
   bool mismatch=false;
   try{s.FinishApplied(new Pod(saved.Id,"不一致的名称"));}catch(Exception){mismatch=true;}
   Assert(mismatch&&s.model.Text==saved.Name&&s.Query.IsReadOnly,"keep draft on failure");
   Same(samples.Reverse().ToArray(),s.pieces);
   var other=(Pod)s.pods.Items[1];
   s.LoadProfile(Profile.Installed(s.store,other));s.FinishApplied(other);Pump();
   Assert(message.Text.StartsWith(other.Name+" 配置已应用。"),"second model name");
   s.LoadProfile(Profile.Installed(s.store,saved));
   Assert(banner.Visibility==Visibility.Visible&&message.Text.StartsWith(other.Name+" 配置已应用。"),"notice persists through editing");
   s.Reload(false);s.FinishApplied(saved);Pump();
   Assert(banner.Visibility==Visibility.Visible&&message.Text==saved.Name+" 配置已应用。可继续添加耳机，全部完成后重启小米电脑管家。","only latest name");
   Assert(s.Query.Text==""&&!s.Query.IsReadOnly&&s.model.Text==""&&s.Get<Border>("Drop").Visibility==Visibility.Collapsed,"blank search");
   Assert(s.Get<Button>("Apply").Visibility==Visibility.Collapsed&&s.Get<Button>("Scan").Visibility==Visibility.Visible,"first step");
   Assert(s.pieces.All(x=>x==null)&&s.gif==null&&share.IsChecked==false&&s.pods.Items.Count==2,"cleared editor, retained rows");
   Layout(s,970,890,1,"afterApply");Layout(s,440,650,1,"compactRows");
   s.Get<ScrollViewer>("Scroll").ScrollToBottom();Pump();Layout(s,440,650,1,"smallRows");
   s.Get<ScrollViewer>("Scroll").ScrollToTop();Pump();
   s.Query.Text="红 米 Buds";PreviewSearchHover(s);
   Assert(banner.Visibility==Visibility.Visible,"search keeps notice");
   listItem=(ListBoxItem)s.pods.ItemContainerGenerator.ContainerFromIndex(0);
   var direct=Walk<Button>(listItem).First(x=>Object.Equals(x.Tag,"ReloadEditor"));
   direct.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Pump();
   Assert(s.model.Text==saved.Name&&s.Query.IsReadOnly&&s.pods.SelectedItems.Count==0&&banner.Visibility==Visibility.Visible,"edit from row");
   s.Get<Button>("DismissApplied").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Pump();
   Assert(banner.Visibility==Visibility.Collapsed&&message.Text==""&&s.pods.Items.Count==2&&s.model.Text==saved.Name,"dismiss preserves rows and draft");
   s.Reload(false);Assert(banner.Visibility==Visibility.Collapsed,"dismiss survives refresh");
   s.FinishApplied(saved);Assert(banner.Visibility==Visibility.Visible,"reapply after dismissal");
   s.Get<Button>("DismissApplied").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   s.LoadProfile(Profile.Installed(s.store,saved));Pump();
   Console.WriteLine("PASS search hover / latest named notice / dismiss and reapply");
   Same(samples.Reverse().ToArray(),s.pieces);
   Layout(s,970,835,1,"editFromRow");
   Console.WriteLine("PASS verified reset / failed reset / direct edit / version badges");
   var alternate=new Store(dir);alternate.Add(new Pod("020101004B","蓝色耳机"),samples);
   Assert(new Store(dir).pods.Any(x=>x.Id=="020101004B"),"native mapping");
   var opts=Store.Options(archive.component).Cast<Dictionary<string,object>>().Single(x=>(string)x["pod_code"]=="K76s");
   Assert((bool)opts["paired_flow"]&&(bool)opts["show_battery"]&&!(bool)opts["unpaired_flow"],"K76s native settings");
   var legacyFile=Directory.GetFiles(Environment.GetFolderPath(Environment.SpecialFolder.Desktop),"MiPCBuds-Local-*.zip").FirstOrDefault();
   if(legacyFile!=null){var old=Snapshot.Open(legacyFile);Assert(old.BasePod!=null,"legacy snapshot");
    var ld=Path.Combine(dir,"v11");Directory.CreateDirectory(Path.Combine(ld,"Assets","earphone"));
    var lf=Path.Combine(ld,Snapshot.Lib);
    File.WriteAllBytes(lf+".BudsStudio-Test03.bak",old.baseline);
    File.WriteAllBytes(lf+".RB3-original.bak",d.baseline);
    var edit=Store.FromBase(old.baseline).Rebuild(new[]{pod},false);
    File.WriteAllBytes(lf,edit);
    var imported=new Store(ld);Assert(!imported.StockBase&&imported.pods.Single().Name==pod.Name,"legacy edit");
    File.WriteAllBytes(lf,d.Build(new[]{pod}));
    Assert(new Store(ld).StockBase,"stock with legacy backup");
    Console.WriteLine("PASS legacy snapshot and edited 0605");}
   new Store(dir).Remove(null);
   Rules.Check(Path.Combine(dir,Snapshot.Lib),Health.Original);
   Rules.Check(Path.Combine(dir,Snapshot.Ui),UIBack.Stock);
   var factory=new Store(dir);Assert(factory.StockBase&&factory.pods.Count==0,"restore stock");
   var plan=new SnapshotPlan(dir,archive);
   plan.simulateFailureAt=3;try{plan.Apply(null);}catch(IOException){}
   Rules.Check(Path.Combine(dir,Snapshot.Lib),Health.Original);
   new SnapshotPlan(dir,archive).Apply(null);
   Assert(new Store(dir).pods.Count==2,"reapply backup");
   var keepDir=Path.Combine(dir,"retained");
   Directory.CreateDirectory(Path.Combine(keepDir,"Assets","earphone"));
   File.WriteAllBytes(Path.Combine(keepDir,Snapshot.Lib),d.baseline);
   File.WriteAllBytes(Path.Combine(keepDir,Snapshot.Ui),PopupTitle.Stock(Manager.Folder));
   new Store(keepDir).Add(pod,samples);
   File.WriteAllBytes(Path.Combine(keepDir,Snapshot.Ui),PopupTitle.Stock(Manager.Folder));
   File.WriteAllBytes(Path.Combine(keepDir,Snapshot.Lib),d.baseline);
   var restored=new Store(keepDir);bool guard=false;
   try{restored.Add(pod,samples);}catch(InvalidOperationException){guard=true;}
   Assert(guard&&Store.Own(restored.Dir(pod)),"retained art must be confirmed");
   restored.Add(pod,samples,restored.Retained(pod));
   Assert(new Store(keepDir).pods.Count==1,"reapply after restore");
   var official=factory.Build(new[]{new Pod("0201010050","我的小米")});
   Assert(official.Take(968416).SequenceEqual(factory.baseline.Take(968416)),"native profile preserves code");
   Console.WriteLine("PASS native options / rollback / stock / reapply");
   var verifyRestore=new Health(keepDir);
   Assert(verifyRestore.ready,"restorable title");verifyRestore.Restore();
   Rules.Check(Path.Combine(keepDir,Snapshot.Ui),UIBack.Stock);
   Rules.Check(Path.Combine(keepDir,Snapshot.Lib),Health.Original);
   Console.WriteLine("PASS full factory restore including title UI");
   var both=new Store(dir);both.RemoveMany(both.pods.Select(q=>q.Id).ToArray());
   Assert(new Store(dir).pods.Count==0,"bulk removal");
   var routes=new List<string>();
   var rel=ReleaseLookup.Check((url,proxy)=>{
    routes.Add(url);
    return Task.FromResult(proxy?new ReleaseLookup.Reply{code=403}:new ReleaseLookup.Reply{code=302,location="/gethub-15/MiPCBuds/releases/tag/v1.4"});
   },true,t=>{}).GetAwaiter().GetResult();
   Assert(rel.Newer&&rel.route.Contains("直连")&&routes.Count==2&&routes.All(url=>url==ReleaseLookup.Web),"Release page only");
   var pkg=ReleaseLookup.Package(rel,url=>{
    routes.Add(url);
    return Task.FromResult(url.EndsWith(".sha256")?System.Text.Encoding.ASCII.GetBytes(Rules.Sha(samples[0])+"  MiBudsStudio-v1.4.exe\r\n"):samples[0]);
   }).GetAwaiter().GetResult();
   Assert(pkg==samples[0]&&routes[2]==routes[3]+".sha256"&&routes[3]==Releases.Repo+"/releases/download/v1.4/MiBudsStudio-v1.4.exe","pinned direct download");
   var pagePackage=ReleaseLookup.Package(rel,url=>{
    if(url.EndsWith(".sha256"))throw new FileNotFoundException();
    if(url.Contains("/expanded_assets/"))return Task.FromResult(System.Text.Encoding.UTF8.GetBytes(
      "<li><a href=\"/gethub-15/MiPCBuds/releases/download/v1.4/MiBudsStudio-v1.4.exe\">exe</a><span>sha256:"+Rules.Sha(samples[0])+"</span></li>"));
    return Task.FromResult(samples[0]);
   }).GetAwaiter().GetResult();
   Assert(pagePackage==samples[0],"Release attachment without separate checksum");
   foreach(string invalid in new[]{"https://evil.example/gethub-15/MiPCBuds/releases/tag/v99.1",Releases.Repo+"/releases/tag/v4.0-beta",Releases.Repo+"/releases/tag/v2.1%2Ftest"}){
    bool block=false;try{ReleaseLookup.WebResult(new ReleaseLookup.Reply{code=302,location=invalid});}catch{block=true;}Assert(block,"bad redirect");
   }
   Console.WriteLine("PASS direct Releases / 403 fallback / tag pinning / SHA256");
   bool rejected=false;try{Releases.Verify(rel,samples[1]);}catch{rejected=true;}Assert(rejected,"digest");
   string live=Path.Combine(dir,"live"),next=Path.Combine(dir,"next");
   File.WriteAllText(live,"old");File.WriteAllText(next,"new");
   try{Releases.Swap(live,next,live,x=>{throw new IOException();});}catch(IOException){}
   Assert(File.ReadAllText(live)=="old","rollback");
   Releases.Swap(live,next,live,x=>{});Assert(File.ReadAllText(live)=="new","update");
   var model=ModelEntry.All.First(x=>x.files.Length==4&&x.urls.Length==1);
   var trace=new List<string>();
   var result=model.Get(CancellationToken.None,x=>{},(url,max,token)=>{
    trace.Add(new Uri(url).Host);
    if(!url.Contains("jsdelivr"))throw new IOException("offline");
    return Task.FromResult(Local(model.files[Array.FindIndex(model.files,f=>Uri.UnescapeDataString(url).EndsWith(f))]));
   }).GetAwaiter().GetResult();
   Assert(result!=null&&trace.Count==6&&trace[1]=="raw.githubusercontent.com"&&trace[2]=="cdn.jsdelivr.net","fallback");
   Same(model.Local(root,CancellationToken.None,t=>{}),result);
   var calls=0;var bad=model.Get(CancellationToken.None,x=>{},(url,max,token)=>{calls++;return Task.FromResult(new byte[12]);}).GetAwaiter().GetResult();
   Assert(bad==null&&calls==3,"all three fail safely");
   Console.WriteLine("PASS");return 0;
  }catch(Exception e){Console.WriteLine(e);return 1;}
 }
}
