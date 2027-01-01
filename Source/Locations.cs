using System;
using System.IO;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

// Retained local files are distinct from the user's exported ZIP.
// Build the list from known, local destinations only. No paths come from imports or UI text.
internal sealed class Retained {
 const string KnownPicture="0C7422F314CC8D705A968DD3B180AD63D876FD96C77DC2021D7A5E517FA3F71D";
 internal readonly string title,path,detail;
 internal readonly bool original;
 internal readonly Dictionary<string,string> hashes=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
 internal bool Verified {get{return hashes.Count>0;}}
 internal string Folder {get{return original?Path.GetDirectoryName(path):path;}}
 Retained(string name,string location,string description,bool backup){
  title=name;path=location;detail=description;original=backup;
 }
 static Retained Pictures(string dir,bool basic){
  string name=basic?"弹窗素材":"扩展素材  ·  "+Path.GetFileName(dir);
  var item=new Retained(name,dir,"开盖、连接等状态下显示的 4 张图片或动画。",false);
  try{
   Rules.Real(dir);
   if(basic){
    foreach(string leaf in Snapshot.Pictures){
     string p=Path.Combine(dir,leaf);Rules.Check(p,KnownPicture);item.hashes.Add(p,KnownPicture);
    }
   }else{
    Rules.Ok(Store.Own(dir),"无法核实素材");
    string marker=Path.Combine(dir,"BudsStudio.sha256");
    byte[] mark=Rules.Read(marker);
    
    foreach(string leaf in Snapshot.Pictures){
     string p=Path.Combine(dir,leaf);string expected=Rules.Sha(Rules.Read(p));item.hashes.Add(p,expected);
    }
    item.hashes.Add(marker,Rules.Sha(mark));
   }
   return item;
  }catch{return new Retained(name,dir,"素材不完整或已被改动，只能查看。",false);}
 }
 internal static List<Retained> List(string root){
  Rules.Real(root);
  var result=new List<Retained>();
  string assets=Path.Combine(root,"Assets","earphone");
  if(Directory.Exists(assets)){
   Rules.Real(assets);
   string primary=Path.Combine(assets,"0605");
   if(Directory.Exists(primary)){
    Rules.Real(primary);
    if(Snapshot.Pictures.Any(x=>File.Exists(Path.Combine(primary,x))))result.Add(Pictures(primary,true));
   }
   foreach(var dir in Directory.GetDirectories(assets).OrderBy(x=>x,StringComparer.OrdinalIgnoreCase)){
    if(!Regex.IsMatch(Path.GetFileName(dir),@"\A(?:[0-9A-F]{4}|[0-9A-F]{6}|BS[0-9A-F]{8,10})\z")||String.Equals(dir,primary,StringComparison.OrdinalIgnoreCase))continue;
    if((File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)continue;
    if(File.Exists(Path.Combine(dir,"BudsStudio.sha256")))result.Add(Pictures(dir,false));
   }
  }
  if(result.Count==0)result.Add(new Retained("弹窗素材",assets,"未找到助手保留的弹窗图片或动画。",false));
  foreach(bool ui in new[]{false,true}){
   string path=Path.Combine(root,ui?"PcControlCenter.dll.RB3-UI-original.bak":"libMiPods.dll.RB3-original.bak");
   if(!File.Exists(path))continue;
   string expected=ui?UIBack.Stock:Health.Original;
   var item=new Retained(ui?"控制中心原厂副本":"耳机组件原厂副本",path,"修改前保存的原始组件，用于恢复原厂。",true);
   try{
    Rules.Check(path,expected);
    Rules.Ok(Trust.Verify(path)==0,"签名未通过");
    item.hashes.Add(path,expected);
   }catch{item=new Retained(item.title,path,"副本未通过校验，只能查看。",true);}
   result.Add(item);
  }
  if(!result.Any(x=>x.original))result.Add(new Retained("原厂副本",root,"未找到助手保留的原厂组件副本。",true));
  return result;
 }
 internal static bool Stock(string root){
  try{
   Rules.Check(Path.Combine(root,Snapshot.Lib),Health.Original);
   Rules.Check(Path.Combine(root,Snapshot.Ui),UIBack.Stock);
   return Trust.Verify(Path.Combine(root,Snapshot.Lib))==0;
  }catch{return false;}
 }
 internal string Warning(){
  return (original?"只删除下列原厂副本，正在使用的管家组件会保留。":"只删除这组弹窗图片或动画"+(hashes.Count>4?"及助手的校验文件":"")+"。")+
   "\n\n"+(original?path:path+"\n"+String.Join("、",hashes.Keys.Select(p=>Path.GetFileName(p))))+
   "\n\n永久删除后无法撤销。另存的 ZIP 和单型号配置不受影响。";
 }
 internal void Delete(string root){
#if TEST
  Rules.Ok(Path.GetFullPath(root).StartsWith(Path.GetFullPath("QA\\sandbox")+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase),"测试仅允许操作隔离副本。");
#else
  Rules.Ok(root==Manager.Folder,"安装目录不匹配。");Manager.RequireVersion();Rules.NeedExit();
#endif
  Rules.Ok(Verified&&Stock(root),"未确认管家已恢复原厂，不能删除。");
  var current=List(root).SingleOrDefault(v=>v.path==path&&v.original==original);
  Rules.Ok(current!=null&&current.Verified&&current.hashes.Count==hashes.Count&&
   current.hashes.All(k=>hashes.ContainsKey(k.Key)&&hashes[k.Key]==k.Value),"文件在确认期间发生变化，已停止删除。");
  // Check every member first, including locked files. Never recurse into a directory.
  var opened=new List<FileStream>();
  int count=0;
  try{
   foreach(var pair in current.hashes){
    Rules.Real(pair.Key);
    Rules.Ok((File.GetAttributes(pair.Key)&FileAttributes.ReadOnly)==0,"存在只读文件，已停止删除。");
    var stream=new FileStream(pair.Key,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete);
    opened.Add(stream);
    Rules.Check(pair.Key,pair.Value);
   }
   Rules.Ok(Stock(root),"组件状态已改变。");
   foreach(var pair in current.hashes.OrderBy(x=>x.Key.EndsWith(".sha256",StringComparison.OrdinalIgnoreCase))){
    Rules.Check(pair.Key,pair.Value);
    File.Delete(pair.Key);count++;
   }
  }catch(Exception e){
   throw new IOException((count==0?"未删除文件。":"已删除 "+count+" 个文件，剩余文件请重新核对。")+e.Message,e);
  }finally{foreach(var openedFile in opened)openedFile.Dispose();}
  if(!original&&current.hashes.Count==5){
   try{Rules.Real(path);Directory.Delete(path,false);}catch(IOException){}catch(UnauthorizedAccessException){}
  }
 }
}

internal partial class Studio {
 bool locationFailed;
 internal bool allowCleanup;
 void InitLocations(){
  Bind("Locations",()=>ShowLocations(null,null,false));
  Bind("RefreshFiles",()=>{Label("CleanResult").Text="";RefreshLocations();});
  Bind("LocationBack",LeaveFlow);
 }
 internal void ShowRestoreResult(bool success,string problem,string saved){
  Reload(false);
  string detail=success?"原厂组件已通过校验，请重新启动小米电脑管家。":problem;
  if(saved!=null)detail+="\n已保存的完整备份  "+saved;
  else detail+=success?"本次未另存 ZIP。":"\n本次没有通过校验的新备份。";
  ShowLocations(success?"已恢复原厂组件":"恢复原厂组件失败",detail,!success);
 }
 void ShowLocations(string title,string detail,bool failed){
  locationFailed=failed;
  Visible("RestoreBanner",title!=null);
  Get<Border>("RestoreBanner").Background=Ink(failed?"#FFF0EC":"#E7F7F1");
  Label("RestoreOutcome").Text=title??"";
  Label("RestoreOutcome").Foreground=Ink(failed?"#B03926":"#08765C");
  Label("OutcomeDetail").Text=detail??"";
  Label("OutcomeDetail").Foreground=Ink(failed?"#85402D":"#285A4B");
  Label("CleanResult").Text="";
  RefreshLocations();
  ShowPage("LocationsPanel");
 }
 internal void RefreshLocations(){
  var rows=Get<StackPanel>("LocationRows");rows.Children.Clear();
  allowCleanup=false;
  try{
   Manager.RequireVersion();
   var list=Retained.List(folder);
   allowCleanup=!locationFailed&&Retained.Stock(folder);
   Label("LocationNote").Text=locationFailed?"恢复未完成，已保护现有文件。请先检查管家与原厂副本。":
    allowCleanup?"以下文件保存在管家目录中。删除不会影响已另存的 ZIP 或正在使用的组件。":
    "当前组件尚未确认恢复原厂。可查看文件，恢复原厂后才能删除。";
   foreach(var item in list.OrderBy(x=>x.original?1:x.hashes.Count==5?2:0))rows.Children.Add(FileCard(item));
  }catch(Exception e){allowCleanup=false;Label("LocationNote").Text="无法核对保存位置。"+e.Message;}
 }
 Border FileCard(Retained file){
  var card=new Border{Background=Ink("#F3F6FD"),Padding=new Thickness(14,11,14,10),CornerRadius=new CornerRadius(12),Margin=new Thickness(0,0,0,10)};
  var grid=new Grid();card.Child=grid;
  grid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});grid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
  grid.ColumnDefinitions.Add(new ColumnDefinition());grid.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
  var stack=new StackPanel();grid.Children.Add(stack);
  var heading=DialogText(file.title,16,"#1B305F",true);
  stack.Children.Add(heading);
  stack.Children.Add(DialogText(file.detail,13,"#50617C",false));
  var path=DialogText(file.path,13,"#2A4EAB",false);
  path.Margin=new Thickness(0,3,0,0);path.ToolTip=file.path;stack.Children.Add(path);
  var buttons=new WrapPanel();
  var open=new Button{Content="打开文件夹",Style=(Style)win.FindResource("Btn"),Padding=new Thickness(12,4,12,4),MinHeight=31,FontSize=13,Background=Brushes.White};
  var remove=new Button{Content="删除",Style=(Style)win.FindResource("Quiet"),Padding=new Thickness(12,4,12,4),MinHeight=31,Foreground=Ink("#BE3D46"),Margin=new Thickness(6,0,0,0)};
  System.Windows.Automation.AutomationProperties.SetName(open,"打开文件夹 · "+file.title);
  System.Windows.Automation.AutomationProperties.SetName(remove,"删除 · "+file.title);
  open.IsEnabled=Directory.Exists(file.Folder);
  remove.IsEnabled=allowCleanup&&file.Verified;
  open.Click+=(s,e)=>OpenLocation(file);
  remove.Click+=(s,e)=>RemoveRetained(file);
  buttons.Children.Add(open);buttons.Children.Add(remove);
  grid.Children.Add(buttons);
  buttons.VerticalAlignment=VerticalAlignment.Center;
  Action<double> fit=w=>{
   bool compact=w<526;
   Grid.SetColumnSpan(stack,compact?2:1);
   Grid.SetRow(buttons,compact?1:0);Grid.SetColumn(buttons,compact?0:1);
   Grid.SetColumnSpan(buttons,compact?2:1);
   buttons.Margin=compact?new Thickness(0,7,0,0):new Thickness(12,0,0,0);
  };
  fit(win.ActualWidth-134);
  grid.SizeChanged+=(s,e)=>{if(e.WidthChanged)fit(e.NewSize.Width);};
  return card;
 }
 internal static string ExplorerArgs(Retained item){
  Rules.Real(item.Folder);
  Rules.Ok(Directory.Exists(item.Folder),"文件夹不存在，请刷新。");
  if(item.original&&File.Exists(item.path)){
   Rules.Real(item.path);return "/select,\""+item.path+"\"";
  }
  return "\""+item.Folder+"\"";
 }
 void OpenLocation(Retained item){
  try{
   Manager.RequireVersion();
   string args=ExplorerArgs(item);
   string explorer=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe");
   using(Process.Start(new ProcessStartInfo(explorer,args){UseShellExecute=false})){}
  }catch(Exception e){Inform("无法打开文件夹",e.Message);}
 }
 void RemoveRetained(Retained item){
  if(!allowCleanup||!item.Verified)return;
  if(!Confirm(item.Warning(),"删除"+item.title+"？","永久删除",true))return;
  try{
   if(!PrepareWrite())return;
   item.Delete(folder);
   Label("CleanResult").Foreground=Ink("#08765C");
   Label("CleanResult").Text="已删除"+item.title+"。";
  }catch(Exception e){
   Label("CleanResult").Foreground=Ink("#B03926");Label("CleanResult").Text=e.Message;
   Inform("删除未完成",e.Message);
  }
  RefreshLocations();
 }
}
