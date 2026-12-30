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
  Assert(ver.ActualWidth>(w<505?170:209),"version");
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
 static Button DeviceButton(DependencyObject root){
  var b=root as Button;
  if(b!=null&&b.Tag as string=="DeviceDetails")return b;
  for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){
   var child=DeviceButton(VisualTreeHelper.GetChild(root,i));if(child!=null)return child;
  }
  return null;
 }
 static void CheckAnimation(Studio app){
  var image=app.Get<Image>("InspectImage");
  var first=image.Source;
  System.Threading.Thread.Sleep(125);Pump();
  Assert(first!=image.Source,"inspector animation advanced");
  Click(app,"Playback");var paused=image.Source;
  System.Threading.Thread.Sleep(130);Pump();
  Assert(paused==image.Source,"playback paused");
  Click(app,"Playback");Assert(paused!=image.Source,"playback resumed");
 }
 static void Shot(Studio s,string name){
  s.win.UpdateLayout();Pump();var scroll=s.Get<ScrollViewer>("Scroll");
  Console.WriteLine(name+" scroll="+scroll.ScrollableHeight+" x="+scroll.ScrollableWidth);
  File.WriteAllBytes(@"QA\"+name+".png",Render(scroll,1));Audit(scroll);
 }
 static string fixture;
 static string GetFixture(){
  string file=Environment.GetEnvironmentVariable("BUDS_QA_ARCHIVE");
  if(String.IsNullOrEmpty(file)){
   Assert(new Health(Manager.Folder).ready,"Use a verified base-only backup via BUDS_QA_ARCHIVE");
   return Manager.Folder;
  }
  var archive=Snapshot.Open(file);
  Assert(archive.component!=null&&archive.profiles.Count==0&&archive.control==null,"base-only fixture");
  string root=Path.GetFullPath(Path.Combine("QA","sandbox",Guid.NewGuid().ToString("N")));
  Directory.CreateDirectory(Path.Combine(root,"Assets","earphone"));
  foreach(string name in new[]{"libMiPods.dll","PcControlCenter.dll"}){
   var p=Path.Combine(Manager.Folder,name);
   if(name=="libMiPods.dll"&&Rules.Sha(Rules.Read(p))!=Health.Original)p+=".RB3-original.bak";
   File.Copy(p,Path.Combine(root,name));
  }
  Assert(new Health(root).stock,"factory fixture");
  new SnapshotPlan(root,archive).Apply(null);
  Assert(new SnapshotPlan(root,archive).Identical,"actual imported ZIP + assets");
  Console.WriteLine("OK: local archive opened and restored in isolation");
  return root;
 }
 static void TestDialog(Studio app,string title,string message,string button,bool warn,string file,bool accept){
  var w=app.MakeDialog(title,message,button,warn,false);
  w.ShowActivated=false;w.Opacity=0;
  w.Loaded+=(s,e)=>w.Dispatcher.BeginInvoke(new Action(()=>{
   w.UpdateLayout();
   var card=(Border)w.Content;
   var root=(Grid)card.Child;
   var scroll=(ScrollViewer)root.Children[1];
   var actions=(Grid)root.Children[2];
   File.WriteAllBytes(@"QA\"+file+".png",Render((FrameworkElement)VisualTreeHelper.GetParent(card),1.5));
   Assert(scroll.ActualHeight>0&&scroll.ScrollableWidth<1&&actions.ActualHeight>=35,"dialog sizing");Audit(card);
   ((Button)actions.Children[accept?1:0]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  }),DispatcherPriority.ApplicationIdle);
  Assert((w.ShowDialog()==true)==accept,"confirmation behavior");
 }
 static void DialogTests(Studio app){
  TestDialog(app,"恢复原厂组件",Studio.RestoreText(null),"恢复原厂",true,"warning",false);
  TestDialog(app,"恢复原厂组件",Studio.RestoreText(@"MiPCBuds-Local-20000101-120000.zip"),"恢复原厂",false,"saved",true);
  TestDialog(app,"是否退出小米电脑管家？",Studio.ExitPrompt,"退出并继续",false,"exit",false);
  app.win.Width=396;app.win.Height=390;Pump();
  TestDialog(app,"请手动退出管家",Studio.ManualExit+"\n\n仍在运行  XiaomiPcManager、PcControlCenter","重新检查",false,"manual",false);
  TestDialog(app,"恢复原厂组件",Studio.RestoreText(new String('a',600)),"恢复原厂",false,"longPath",false);
  app.win.Width=904;app.win.Height=722;Pump();
  Assert(app.WaitForExit(()=>new string[0]),"waiting dialog exits after simulated shutdown");
  var one=new ManagerExit.Target("XiaomiPcManager",14528,5,null);
  var targets=new[]{one};
  var forceDialog=app.ExitOptions(targets,x=>{});
  forceDialog.ShowActivated=false;forceDialog.Opacity=0;
  forceDialog.Loaded+=(s,e)=>forceDialog.Dispatcher.BeginInvoke(new Action(()=>{
   forceDialog.UpdateLayout();
   var card=(Border)forceDialog.Content;
   File.WriteAllBytes(@"QA\confirmExit.png",Render((FrameworkElement)VisualTreeHelper.GetParent(card),1.5));
   var actions=(Grid)((Grid)card.Child).Children[2];
   Assert(actions.Children.Count==3,"manual fallback present");
   ((Button)actions.Children[0]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  }),DispatcherPriority.ApplicationIdle);
  Assert(forceDialog.ShowDialog()!=true,"force cancel");
  int calls=0;
  var empty=new ManagerExit.Target[0];
  Func<ManagerExit.Target[]> scan=()=>targets;
  Action<ManagerExit.Target[]> end=x=>{calls++;targets=empty;};
  Assert(!Studio.CheckExit(scan,()=>false,t=>true,t=>Studio.Choice.End,end,()=>true,n=>true)&&calls==0,"cancel exit");
  Assert(!Studio.CheckExit(scan,()=>true,t=>false,t=>Studio.Choice.End,end,()=>true,n=>true)&&calls==0,"cancel wait");
  Assert(!Studio.CheckExit(scan,()=>true,t=>true,t=>Studio.Choice.Cancel,end,()=>true,n=>true)&&calls==0,"refuse force");
  Assert(Studio.CheckExit(scan,()=>true,t=>true,t=>Studio.Choice.Manual,end,()=>true,n=>{targets=empty;return true;})&&calls==0,"manual exit");
  Assert(Studio.CheckExit(scan,()=>false,t=>false,t=>Studio.Choice.End,end,()=>false,n=>false)&&calls==0,"already exited");
  targets=new[]{one};
  Assert(Studio.CheckExit(scan,()=>true,t=>{targets=empty;return true;},t=>Studio.Choice.End,end,()=>false,n=>false)&&calls==0,"normal exit");
  targets=new[]{one};
  Assert(!Studio.CheckExit(scan,()=>true,t=>true,t=>{targets=new[]{new ManagerExit.Target(one.name,one.id,6,null)};return Studio.Choice.End;},end,()=>true,n=>true)&&calls==0,"restarted before confirm");
  targets=new[]{new ManagerExit.Target(one.name,one.id,0,"unknown")};
  Assert(!Studio.CheckExit(scan,()=>true,t=>true,t=>Studio.Choice.End,end,()=>true,n=>false)&&calls==0,"unknown process never killed");
  targets=new[]{one};
  Assert(Studio.CheckExit(scan,()=>true,t=>true,t=>Studio.Choice.End,end,()=>true,n=>false)&&calls==1,"explicit end");
  targets=new[]{one};
  Assert(!Studio.CheckExit(scan,()=>true,t=>true,t=>Studio.Choice.End,t=>{},()=>true,n=>false),"still running blocks writes");
  Assert(TrayExit.IconName("小米电脑管家")&&!TrayExit.IconName("其他小米电脑管家")&&TrayExit.ExitName("退出")&&!TrayExit.ExitName("退出登录"),"tray filter");
  Console.WriteLine("OK: consent, cancel, manual, normal, forced, restart and verification guards");
 }
 static void ChildTest(){
  var dir=Path.GetFullPath(Path.Combine("QA","sandbox",Guid.NewGuid().ToString("N")));
  Directory.CreateDirectory(dir);ManagerExit.TestRoot=dir;
  var file=Path.Combine(dir,"XiaomiPcManager.exe");
  File.Copy(System.Reflection.Assembly.GetExecutingAssembly().Location,file);
  var start=new System.Diagnostics.ProcessStartInfo(file,"--fixture"){UseShellExecute=false,CreateNoWindow=true,WindowStyle=System.Diagnostics.ProcessWindowStyle.Hidden};
  using(var child=System.Diagnostics.Process.Start(start)){
   System.Threading.Thread.Sleep(310);
   var t=ManagerExit.Scan().Single(x=>x.id==child.Id);
   Assert(t.Verified,"isolated process verified");
   ManagerExit.Normal(new[]{t},System.Threading.CancellationToken.None);
   Assert(!child.HasExited,"background fixture persists after ordinary close");
   ManagerExit.EndConfirmed(new[]{new ManagerExit.Target(t.name,t.id,t.start+1,null)});
   Assert(!child.HasExited,"stale identity rejected");
   Assert(Studio.CheckExit(ManagerExit.Scan,()=>true,items=>true,items=>Studio.Choice.End,ManagerExit.EndConfirmed,()=>child.WaitForExit(2400),names=>false),"isolated process stopped");
   Assert(child.HasExited&&ManagerExit.Pending().Length==0,"re-scan empty");
  }
  Console.WriteLine("OK: isolated verified background process stopped only after explicit confirmation");
 }
 sealed class SimulatedGitHub:System.Net.Http.HttpMessageHandler {
  internal string dist,sum;
  internal bool limited;
  internal int count;
  protected override Task<System.Net.Http.HttpResponseMessage> SendAsync(System.Net.Http.HttpRequestMessage r,System.Threading.CancellationToken token){
   count++;
   string url=r.RequestUri.AbsoluteUri;
   Assert(r.Headers.UserAgent.ToString()=="MiPCBuds/1.1","client version");
   if(url=="https://raw.githubusercontent.com/gethub-15/MiPCBuds/main/dist/SHA256SUMS.txt")
    return Task.FromResult(new System.Net.Http.HttpResponseMessage(System.Net.HttpStatusCode.OK){Content=new System.Net.Http.StringContent(sum)});
   Assert(url.StartsWith("https://api.github.com/repos/gethub-15/MiPCBuds/"),"API host");
   if(limited){
    var capped=new System.Net.Http.HttpResponseMessage(System.Net.HttpStatusCode.Forbidden);
    capped.Headers.Add("X-RateLimit-Remaining","0");
    return Task.FromResult(capped);
   }
   if(url.EndsWith("/releases/latest"))return Task.FromResult(new System.Net.Http.HttpResponseMessage(System.Net.HttpStatusCode.NotFound));
   Assert(url.EndsWith("/contents/dist"),"directory path");
   return Task.FromResult(new System.Net.Http.HttpResponseMessage(System.Net.HttpStatusCode.OK){Content=new System.Net.Http.StringContent(dist)});
  }
 }
 static void UpdateCases(Studio app){
  string dist=File.Exists("QA/live-dist.json")?File.ReadAllText("QA/live-dist.json"):@"[{""name"":""BudsStudio-v1.0.zip"",""type"":""file""}]";
  string sum=File.Exists("QA/live-sums.txt")?File.ReadAllText("QA/live-sums.txt"):new String('0',64)+"  BudsStudio-v1.0.zip";
  Func<Func<string,string>,Releases.Result> run=read=>Releases.Check(p=>Task.FromResult(read(p))).GetAwaiter().GetResult();
  var github=new SimulatedGitHub{dist=dist,sum=sum};
  var normal=Releases.Fetch(github).GetAwaiter().GetResult();
  Assert(github.count==2,"normal requests");
  var cap=new SimulatedGitHub{dist=dist,sum=sum,limited=true};
  var fromRaw=Releases.Fetch(cap).GetAwaiter().GetResult();
  Assert(cap.count==3&&fromRaw.label=="v1.0"&&fromRaw.note.Contains("上限"),"HTTP 403 rate limit and raw response");
  Console.WriteLine("OK: HTTP 404 + directory, HTTP 403 + public manifest");
  Assert(normal.label=="v1.0"&&normal.Summary().Contains("dist"),"dist without release");
  Click(app,"Updates");app.Get<TextBlock>("OnlineDetail").Text=normal.Summary();Shot(app,"checkResult");Click(app,"Offline");
  var partial=run(p=>{if(p==Releases.ReleasePath)throw new TaskCanceledException();return dist;});
  Assert(partial.label=="v1.0"&&partial.note.Contains("超时"),"partial API failure");
  var raw=run(p=>{if(p!=Releases.ChecksumPath)throw new TaskCanceledException();return sum;});
  Assert(raw.label=="v1.0"&&raw.note.Contains("清单"),"raw fallback");
  var stable=run(p=>p==Releases.ReleasePath?@"{""tag_name"":""v1.5"",""draft"":false,""prerelease"":false}":"not json");
  Assert(stable.label=="v1.5"&&stable.note.Contains("异常"),"release survives bad dist response");
  var unavailable=run(p=>{throw new TaskCanceledException();});
  Assert(unavailable.version==null&&unavailable.note.Contains("超时")&&!unavailable.Summary().Contains("无需更新"),"both requests failed");
  Assert(run(p=>null).Summary().Contains("暂未找到"),"empty repo");
  Console.WriteLine("OK: no Release, timeout, bad API data, all failed, manifest fallback, empty repository");
 }
 static void CheckLocations(Studio app,string root,string full){
  string dll=Path.Combine(root,Snapshot.Lib);
  string dir=Path.Combine(root,"Assets","earphone","0605");
  string copy=dll+".RB3-original.bak";
  string keep=Path.Combine(dir,"my-notes.txt");
  File.WriteAllText(keep,"unrelated");
  var zipHash=Rules.Sha(File.ReadAllBytes(full));
  var active=Retained.List(root);
  bool denied=false;
  try{active.First(x=>x.original).Delete(root);}catch{denied=true;}
  Assert(denied&&File.Exists(copy),"active original copy protected");
  app.folder=root;app.Reload(false);Click(app,"Locations");
  Assert(!app.allowCleanup,"active cleanup disabled");Shot(app,"filesActive");Click(app,"LocationBack");
  var current=new Health(root);current.Restore();
  app.ShowRestoreResult(false,"原厂副本无法校验。",null);Pump();
  Assert(!app.allowCleanup&&app.Get<TextBlock>("RestoreOutcome").Text.Contains("失败"),"failure page protected");
  Shot(app,"filesFailed");Click(app,"LocationBack");
  app.ShowRestoreResult(true,null,null);Pump();
  Assert(app.allowCleanup&&app.Get<TextBlock>("OutcomeDetail").Text.Contains("未另存"),"successful restore");
  Assert(app.Get<StackPanel>("LocationRows").Children.Count>=2,"files visible");
  Shot(app,"filesQA");
  // For UI previews only, render the normal installation path in place of the isolated test root.
  foreach(Border row in app.Get<StackPanel>("LocationRows").Children){
   var label=(TextBlock)((StackPanel)((Grid)row.Child).Children[0]).Children[2];
   label.Text=label.Text.Replace(root,Manager.Folder);
  }
  Shot(app,"filesMany");app.win.Width=396;app.win.Height=410;Pump();Shot(app,"filesSmall");
  Assert(app.Get<ScrollViewer>("Scroll").ScrollableWidth<1,"location overflow");
  app.win.Width=904;app.win.Height=722;Pump();Click(app,"LocationBack");
  Click(app,"Locations");Assert(app.allowCleanup&&!app.Get<Border>("RestoreBanner").IsVisible,"home file button");
  Click(app,"RefreshFiles");Click(app,"Back");
  var list=Retained.List(root);
  var original=list.Single(i=>i.original);
  var basePics=list.Single(i=>i.path==dir);
  Assert(Studio.ExplorerArgs(original)=="/select,\""+copy+"\""&&Studio.ExplorerArgs(basePics)=="\""+dir+"\"","Explorer paths");
  var gif=Path.Combine(dir,"linkon.gif");
  var before=File.ReadAllBytes(gif);
  File.WriteAllText(gif,"different");
  denied=false;try{basePics.Delete(root);}catch{denied=true;}
  Assert(denied&&File.Exists(Path.Combine(dir,"find.gif")),"changed file refused before cleanup");
  File.WriteAllBytes(gif,before);
  using(var locked=File.Open(gif,FileMode.Open,FileAccess.Read,FileShare.None)){
   denied=false;try{basePics.Delete(root);}catch{denied=true;}
   Assert(denied&&File.Exists(Path.Combine(dir,"find.gif")),"locked file protected");
  }
  var stock=File.ReadAllBytes(copy);
  File.WriteAllText(copy,"invalid");
  denied=false;try{original.Delete(root);}catch{denied=true;}
  Assert(denied&&File.Exists(copy),"changed backup protected");
  File.WriteAllBytes(copy,stock);
  foreach(var item in list.Where(i=>!i.original)){
   Assert(item.Verified,"verified managed picture");
   item.Delete(root);
   Assert(item.hashes.Keys.All(f=>!File.Exists(f)),"target files gone");
  }
  Assert(File.Exists(copy)&&File.Exists(keep)&&Retained.Stock(root),"only managed pictures removed");
  original.Delete(root);
  Assert(!File.Exists(copy)&&File.Exists(keep)&&Retained.Stock(root)&&Rules.Sha(File.ReadAllBytes(full))==zipHash,"ZIP/current components and unrelated files preserved");
  Assert(!Retained.List(root).Any(i=>i.Verified),"nothing remains to clean");
  new SnapshotPlan(root,Snapshot.Open(full)).Apply(null);
  Assert(new SnapshotPlan(root,Snapshot.Open(full)).Identical&&File.Exists(copy)&&File.Exists(keep),"full backup usable after cleanup");
  app.folder=fixture;app.Reload(false);
  Console.WriteLine("OK: home entry, restore results, graceful failure, protected deletion, complete re-import");
 }
 static void FeatureChecks(Studio app){
  var pod=new Pod("020101007D","REDMI Clip Neo");
  var gif=File.ReadAllBytes("QA/test.gif");
  var config=new Profile(pod,gif);var b=config.Pack();
  var back=Profile.Load(b);Assert(back.Pod.Id==pod.Id&&back.Pod.Name==pod.Name&&back.Gif.SequenceEqual(gif),"profile import");
  app.PreviewProfile(back,"REDMI Clip Neo.buds");Pump();Shot(app,"single");
  Assert(app.Get<TextBlock>("ImportTitle").Text=="导入耳机信息"&&app.Get<Image>("InspectImage").Source!=null,"single preview");
  CheckAnimation(app);Click(app,"ApplyBackup");Click(app,"DraftDetails");Assert(app.Get<TextBlock>("InspectTitle").Text==pod.Name,"draft details");Click(app,"Back");
  Assert(app.model.Text==pod.Name&&app.device.Text==pod.Id&&app.gif.SequenceEqual(gif),"UI import");
  Shot(app,"loaded");
  app.PreviewProfile(Profile.Load(new Profile(pod,null).Pack()),"noimage.buds");Pump();Assert(app.Get<Image>("InspectImage").Source==null,"image-free preview");Click(app,"ApplyBackup");Assert(app.gif==null&&app.device.Text==pod.Id&&app.Get<Button>("NextAsset").IsVisible,"ID-only");
  app.LoadProfile(back);Pump();
  bool failed=false;
  try{Profile.Load(b.Take(80).ToArray());}catch{failed=true;}Assert(failed,"truncation");
  using(var stream=new MemoryStream()){
   using(var z=new System.IO.Compression.ZipArchive(stream,System.IO.Compression.ZipArchiveMode.Create,true)){
    Profile.Entry(z,"../source.dll",gif);
   }
   failed=false;try{Profile.Load(stream.ToArray());}catch{failed=true;}Assert(failed,"invalid entry");
  }
  var result=Releases.Parse(@"{""tag_name"":""v1.3"",""draft"":false,""prerelease"":false}",@"[{""type"":""file"",""name"":""BudsStudio-v1.10.zip""},{""type"":""file"",""name"":""BudsStudio-v1.11-preview.zip""}]");
  Assert(result.label=="v1.10"&&result.url==Releases.Repo+"/tree/main/dist","update dist");
  Assert(Releases.Parse(@"{""tag_name"":""v2.0"",""draft"":false,""prerelease"":true}",null).version==null,"prerelease");
  Assert(Releases.Parse(null,@"[{""name"":""BudsStudio-v1.0.zip"",""type"":""file""}]").version<Releases.Current,"repository version");
  Assert(Releases.Parse(@"{""tag_name"":""v1.1.1"",""draft"":false,""prerelease"":false}",null).version>Releases.Current,"stable");
  Console.WriteLine("OK: profile data, images, invalid archives, release and dist version comparisons");
  var box=Path.GetFullPath(Path.Combine("QA","sandbox",Guid.NewGuid().ToString("N")));
  var assets=Path.Combine(box,"Assets","earphone");
  Directory.CreateDirectory(Path.Combine(assets,"0605"));
  File.WriteAllText(Path.Combine(box,".run"),"{\"version\":\"6.0.0.39\"}");
  Assert(Manager.FromRun(box)=="6.0.0.39"&&Manager.Strict("..\\5.8.1.140")==null,"version marker");
  string dll=Path.Combine(box,"libMiPods.dll");
  foreach(string file in new[]{"libMiPods.dll","PcControlCenter.dll","libMiPods.dll.RB3-original.bak"})
   File.Copy(Path.Combine(fixture,file),Path.Combine(box,file));
  string[] parts={"find.gif","linking.gif","linkon.gif","reset.gif"};
  foreach(var p in parts)File.WriteAllBytes(Path.Combine(assets,"0605",p),gif);
  var draft=new Store(box);var ext=draft.Dir(pod);
  Directory.CreateDirectory(ext);
  foreach(var p in parts)File.WriteAllBytes(Path.Combine(ext,p),gif);
  File.WriteAllText(Path.Combine(ext,"BudsStudio.sha256"),Rules.Sha(gif),System.Text.Encoding.ASCII);
  File.Copy(dll,dll+".BudsStudio-Test03.bak");
  File.WriteAllBytes(dll,draft.Build(new[]{pod}));
  var audit=new Health(box);
  Assert(audit.ready&&audit.data.pods.Count==1,"recognize extensions");
  var snapshot=audit.Backup(Path.Combine(box,"rollback.zip"));
  using(var z=new System.IO.Compression.ZipArchive(File.OpenRead(snapshot))){
   var saved=Profile.Load(Profile.ReadEntry(z.GetEntry("profiles/"+pod.Id+".buds"),8404992));
   Assert(saved.Pod.Id==pod.Id&&saved.Gif.SequenceEqual(gif),"profile backup");
  }
  var official=File.ReadAllBytes(dll+".RB3-original.bak");var corrupt=(byte[])official.Clone();corrupt[96]^=1;
  File.WriteAllBytes(dll+".RB3-original.bak",corrupt);
  Assert(!new Health(box).ready,"changed backup");
  failed=false;try{audit.Restore();}catch{failed=true;}Assert(failed,"restore stale backup");
  File.WriteAllBytes(dll+".RB3-original.bak",official);
  audit.Restore();
  Assert(Trust.Verify(dll)==0&&new Health(box).stock&&File.ReadAllBytes(dll).SequenceEqual(official),"restore on isolated copy");
  Assert(!new Health(box).ready,"nothing to do");
  var extArchive=Snapshot.Open(snapshot);
  Directory.Move(ext,ext+"-held");
  File.Move(dll+".BudsStudio-Test03.bak",dll+".previous");
  var extPlan=new SnapshotPlan(box,extArchive);
  Assert(!extPlan.Identical&&!extPlan.NeedsBackup,"extension import plan");
  extPlan.simulateFailureAt=7;
  failed=false;try{extPlan.Apply(null);}catch(IOException e){failed=e.Message.Contains("simulated write failure");}
  Assert(failed&&new Health(box).stock&&!Directory.Exists(ext)&&!File.Exists(dll+".BudsStudio-Test03.bak"),"rollback after final DLL swap");
  new SnapshotPlan(box,extArchive).Apply(null);
  Assert(new Health(box).identity==audit.identity&&new Store(box).pods.Count==1&&Store.Own(ext),"full extension restore");
  app.PreviewSnapshot(snapshot);
  var picker=app.Get<ListBox>("InspectPicker");Assert(picker.Items.Count==2,"both base and extension");
  picker.SelectedIndex=1;Pump();Shot(app,"snapshot");
  Assert(app.Get<TextBlock>("InspectTitle").Text==pod.Name&&app.Get<Image>("InspectImage").Source!=null,"extension preview");Click(app,"Back");
  app.folder=box;app.Reload(false);Pump();Shot(app,"installedModels");
  Assert(!app.Get<Border>("DraftRow").IsVisible,"no duplicate pending entry");
  Click(app,"Apply");Assert(app.Get<TextBlock>("InspectTitle").Text==pod.Name,"already installed routes to details");Click(app,"Back");
  var details=DeviceButton(app.pods);Assert(details!=null&&details.IsVisible,"extension details button");
  details.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Pump();
  Assert(app.Get<TextBlock>("InspectTitle").Text==pod.Name,"extension detail pod");
  CheckAnimation(app);Click(app,"Back");Assert(app.Get<Image>("InspectImage").Source==null,"dispose inspection");
  app.folder=fixture;app.Reload(false);Pump();
  Console.WriteLine("OK: simulated interrupted write and extension DLL + assets round trip");
  var second=Path.GetFullPath(Path.Combine("QA","sandbox",Guid.NewGuid().ToString("N")));
  string baseAssets=Path.Combine(second,"Assets","earphone","0605");
  Directory.CreateDirectory(baseAssets);
  foreach(string file in new[]{"libMiPods.dll","PcControlCenter.dll","libMiPods.dll.RB3-original.bak"})
   File.Copy(Path.Combine(fixture,file),Path.Combine(second,file));
  foreach(string f in parts)File.Copy(Path.Combine(fixture,"Assets","earphone","0605",f),Path.Combine(baseAssets,f));
  var active=new Health(second);
  string full=active.Backup(Path.Combine(second,"new.zip"));
  Assert(!Snapshot.Open(full).legacy&&new SnapshotPlan(second,Snapshot.Open(full)).Identical,"verified export with zero extensions");
  string path11=Path.Combine(second,"MiPCBuds-Local-v1.1.zip");
  var oldExe=Path.GetFullPath(@"..\MiPCBuds-v1.1\dist\BudsStudio-v1.1.exe");
  if(File.Exists(oldExe)&&Rules.Sha(File.ReadAllBytes(oldExe))=="8A75CE7088466CDDFDAAA1CAD2299904413B153DD3AD293D108FE77E62391773"){
   var type11=System.Reflection.Assembly.Load(File.ReadAllBytes(oldExe)).GetType("Health",true);
   var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
   var instance=Activator.CreateInstance(type11,flags,null,new object[]{second},null);
   type11.GetMethod("Backup",flags).Invoke(instance,new object[]{path11});
   Console.WriteLine("OK: produced ZIP with pinned original v1.1 release code");
  }else{
   File.Copy(full,path11);
   using(var z=new System.IO.Compression.ZipArchive(File.Open(path11,FileMode.Open,FileAccess.ReadWrite),System.IO.Compression.ZipArchiveMode.Update))z.GetEntry("checksums.txt").Delete();
  }
  var legacy=Snapshot.Open(path11);
  Assert(legacy.legacy&&legacy.profiles.Count==0&&legacy.pics.Count==4,"legacy import");
  app.PreviewSnapshot(path11);Shot(app,"legacy");Click(app,"Back");
  active.Restore();
  Assert(new Health(second).stock,"base-only factory restore");
  app.folder=second;app.ShowRestoreResult(true,null,null);Pump();
  foreach(Border row in app.Get<StackPanel>("LocationRows").Children){
   var label=(TextBlock)((StackPanel)((Grid)row.Child).Children[0]).Children[2];
   label.Text=label.Text.Replace(second,Manager.Folder);
  }
  Shot(app,"files");Click(app,"LocationBack");Click(app,"Refresh");Click(app,"Back");Shot(app,"factoryDraft");
  Assert(app.Get<Button>("ExportDraft").IsVisible,"draft still available");
  Click(app,"ExportDraft");Shot(app,"exportStock");Click(app,"Back");
  app.model.Text="";Pump();Shot(app,"factory");
  var fresh=new Studio();fresh.folder=second;fresh.Reload(false);Layout(fresh,891,686,1,"stockHome");
  Assert(app.Get<Button>("ImportProfile").IsVisible&&app.Get<Button>("Scan").IsVisible&&app.Get<Grid>("Editor").IsVisible,"stock home");
  Click(app,"Scan");app.Get<TextBox>("PrepModel").Text="Test";Click(app,"BeginScan");Click(app,"CancelScan");
  Assert(app.Get<Grid>("Home").IsVisible,"home after scan");
  app.win.Width=396;app.win.Height=410;Pump();Shot(app,"factorySmall");
  app.win.Width=904;app.win.Height=722;Pump();app.PreviewSnapshot(Environment.GetEnvironmentVariable("BUDS_QA_ARCHIVE")??path11);Shot(app,"toBuds");
  Assert(app.Get<TextBlock>("InspectTitle").Text=="Redmi Buds 3"&&app.Get<TextBlock>("InspectCode").Text.Contains("01010605"),"base import");
  Assert(app.Get<Image>("InspectImage").Source!=null&&app.Get<TextBlock>("ImportTitle").Text=="导入完整配置","ZIP content");
  app.win.Width=396;app.win.Height=410;Pump();Shot(app,"smallImport");Assert(app.Get<ScrollViewer>("Scroll").ScrollableWidth==0,"small import width");app.win.Width=904;app.win.Height=722;Pump();Click(app,"CancelBackup");
  app.folder=fixture;app.Reload(false);
  File.Move(Path.Combine(baseAssets,"linkon.gif"),Path.Combine(second,"linkon.held"));
  File.Move(Path.Combine(second,"libMiPods.dll.RB3-original.bak"),Path.Combine(second,"original.held"));
  new SnapshotPlan(second,legacy).Apply(null);
  Assert(new Health(second).identity==active.identity&&new Store(second).original.Contains("01010605")&&new SnapshotPlan(second,Snapshot.Open(full)).Identical,"legacy backup -> exact baseline and assets");
  var keepPlan=new SnapshotPlan(second,extArchive);
  Assert(keepPlan.NeedsBackup,"pre-switch backup required");
  failed=false;try{keepPlan.Apply(null);}catch{failed=true;}
  Assert(failed&&new Health(second).identity==active.identity,"refuse unprotected overwrite");
  keepPlan.Apply(full);
  Assert(new Health(second).identity==audit.identity,"preserve current config then import extension");
  var backToBase=new SnapshotPlan(second,legacy);
  backToBase.Apply(snapshot);
  Assert(new SnapshotPlan(second,legacy).Identical&&new Store(second).pods.Count==0,"switch extension to base");
  new Health(second).Restore();
  Assert(new Health(second).stock&&Trust.Verify(Path.Combine(second,Snapshot.Lib))==0,"second stock restore");
  new SnapshotPlan(second,Snapshot.Open(full)).Apply(null);
  Assert(new SnapshotPlan(second,legacy).Identical,"v1.1 ZIP restores base again");
  foreach(string key in new[]{"components/base.dll","components/libMiPods.dll","version.txt","../outside","checksums.txt"}){
   var sample=Path.Combine(second,Guid.NewGuid().ToString("N")+".zip");
   File.Copy(key=="checksums.txt"?full:path11,sample);
   using(var z=new System.IO.Compression.ZipArchive(File.Open(sample,FileMode.Open,FileAccess.ReadWrite),System.IO.Compression.ZipArchiveMode.Update)){
    using(var st=(z.GetEntry(key)??z.CreateEntry(key)).Open()){int first=st.ReadByte();st.Position=0;st.WriteByte((byte)(first^1));}
   }
   failed=false;try{Snapshot.Open(sample);}catch{failed=true;}Assert(failed,"corrupt or unknown entry "+key);
  }
  CheckLocations(app,second,full);
  Console.WriteLine("OK: zero extensions early + current v1.1, stock -> base, required backup, rejected five corrupt archives");
  Console.WriteLine("OK: isolated changed DLL, archive verification, refusal on invalid backup and original signed DLL restored");
 }
 [STAThread]static int Main(string[] args){
  if(args.Length==1&&args[0]=="--fixture"){System.Threading.Thread.Sleep(12000);return 0;}
  try{
   var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
   var first=new Window{ShowInTaskbar=false,Opacity=0,Width=60,Height=60};
   StartupWindow.Arm(first);Assert(first.Topmost&&first.ShowActivated,"raise on startup");
   first.Show();Pump();System.Threading.Thread.Sleep(100);Pump();
   Assert(!first.Topmost,"startup lift released");first.Close();
   Console.WriteLine("OK: initial front request released after rendering");

   fixture=GetFixture();var s=new Studio();s.folder=fixture;s.Reload(false);
   var status=s.Get<TextBlock>("Status");
   string initial=Rules.Admin()?"已通过管理员身份运行":"请通过管理员身份运行本软件";
   Assert(status.Text==initial,"process permission");
   foreach(bool admin in new[]{true,false}){
    s.SetPermissionStatus(admin);
    Assert(status.Text==(admin?"已通过管理员身份运行":"请通过管理员身份运行本软件"),"permission text");
    Assert((s.Get<FrameworkElement>("PermissionCheck").Visibility==Visibility.Visible)==admin&&
      (s.Get<FrameworkElement>("PermissionAlert").Visibility==Visibility.Visible)!=admin,"matching shield");
    Layout(s,888,665,1,admin?"adminFooter":"userFooter");
    Layout(s,371,436,1,"skip");
   }
   s.SetPermissionStatus(Rules.Admin());
   Assert(s.store!=null,"store");
   Layout(s,888,665,1,"main");
   Layout(s,888,665,2,"large");
   Layout(s,648,525,1,"stack");
   Layout(s,371,436,1,"narrow");
   Layout(s,784,510,1.5,"compact");
   Layout(s,749,592,1.25,"threshold");
   Layout(s,820,605,1.75,"middle");
   Layout(s,548,410,1,"mid");Layout(s,480,510,1,"mid2");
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
   var n=new Studio();n.folder=fixture;n.Reload(false);n.win.ShowActivated=false;n.win.ShowInTaskbar=false;n.win.Opacity=0;n.win.Show();Pump();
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
   DialogTests(n);ChildTest();UpdateCases(n);
   Click(n,"Locations");Assert(!n.allowCleanup,"protected");Click(n,"Back");
   Assert(n.Get<TextBlock>("BaseTitle").Text=="Redmi Buds 3"&&n.Get<TextBlock>("Count").Text=="已安装 1 款","baseline on home");
   Click(n,"BaseDetails");Shot(n,"device");
   foreach(Button tab in n.Get<WrapPanel>("StateButtons").Children){
    tab.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Pump();
    Assert(n.Get<Image>("InspectImage").Source!=null,"base preview: "+tab.Content);
   }
   Click(n,"Back");
   Click(n,"BaseAction");Shot(n,"noExtensions");Click(n,"Back");
   Click(n,"Updates");Shot(n,"update");Click(n,"Offline");
   Click(n,"Repo");Shot(n,"repo");Click(n,"StayLocal");
   Click(n,"Refresh");Shot(n,"health");Click(n,"RestoreStock");Shot(n,"backup");Click(n,"AbortRestore");Click(n,"Back");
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
   double prior=n.Get<Border>("Details").ActualWidth;
   Click(n,"Advanced");Shot(n,"adv");
   Assert(Math.Abs(prior-n.Get<Border>("Details").ActualWidth)<0.1,"horizontal shift");
   n.Get<ScrollViewer>("Scroll").ScrollToBottom();Pump();Shot(n,"advBottom");n.device.Text="XYZ";Click(n,"SaveCode");Assert(n.Get<TextBlock>("CodeError").Text!="","invalid");Click(n,"Advanced");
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
   Shot(n,"ready");Click(n,"ExportProfile");Shot(n,"export");Click(n,"Back");Console.WriteLine("Controller tests OK");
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
   FeatureChecks(n);Assert(n.Get<TextBlock>("Status").Text==initial,"permission after actions");n.win.Close();
   return 0;
  }catch(Exception e){Console.WriteLine(e);return 1;}
 }
}


