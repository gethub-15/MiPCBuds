using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

internal static class Releases {
 internal const string Repo="https://github.com/gethub-15/MiPCBuds";
 internal static readonly Version Current=Assembly.GetExecutingAssembly().GetName().Version;
 internal static string ProgramPath{get;private set;}
 static Releases(){ProgramPath=Assembly.GetExecutingAssembly().Location;}
 const string LegacyName="MiBudsStudio-v1.2.exe";
 const string FixedName="MiBudsStudio-v1.3.exe";
 // Published assets. Only these exact files qualify for cleanup of the old GUID-based swap.
 const string LegacyHash="B82DF3C30F720299B0F0CF27C57191F6D553C0BC5BCCF7D2E4851DA2945C1144";
 const string First13Hash="933871E4EBCA002E8A43DC7449A7114F06FC1F39F72F9F529707ABEA0B5B1F7F";
 internal sealed class Result {
  internal Version version;
  internal string label,url,asset,hash,route,detail;
  internal bool Newer{get{return version>Current;}}
 }
 internal static Result ParseTag(string tag){
  var m=Regex.Match(tag??"",@"\A(?:MiBudsStudio[- ]?)?v?(\d+\.\d+(?:\.\d+){0,2})\z",RegexOptions.IgnoreCase);
  Rules.Ok(m.Success,"无法识别 Release 版本号。");
  var v=new Version(m.Groups[1].Value);var ver=new Version(v.Major,v.Minor,Math.Max(0,v.Build),Math.Max(0,v.Revision));
  var res=new Result{version=ver,label="v"+m.Groups[1].Value,url=Repo+"/releases/tag/"+Uri.EscapeDataString(tag)};
  res.asset=Repo+"/releases/download/"+Uri.EscapeDataString(tag)+"/MiBudsStudio-"+res.label+".exe";
  return res;
 }
 internal static void Verify(Result r,byte[] bytes){
  Rules.Ok(r.Newer&&r.asset!=null&&Rules.Sha(bytes)==r.hash,"安装包版本或 SHA-256 校验未通过。");
 }
 internal static string Target(string live,Result r){
  return Path.Combine(Path.GetDirectoryName(live),"MiBudsStudio-"+r.label+".exe");
 }
 internal static void Swap(string live,string staged,string target,Action<string> launch){
  Rules.Ok(String.Equals(live,target,StringComparison.OrdinalIgnoreCase)||!File.Exists(target),
   "目录中已有 "+Path.GetFileName(target)+"，请先移走同名文件。");
  var backup=target+"."+Rules.Sha(Rules.Read(live))+".previous";
  File.Move(live,backup);
  bool replaced=false;
  try{
   File.Move(staged,target);replaced=true;launch(target);
  }catch{
   if(replaced)File.Move(target,staged);
   File.Move(backup,live);throw;
  }
 }
 // v1.2 launches the downloaded v1.3 under the old name. Assembly.Location
 // does not change after moving a running image, so keep the updated path.
 internal static void RepairLegacyName(){
  if(Current!=new Version(1,3,0,0)||!String.Equals(Path.GetFileName(ProgramPath),LegacyName,StringComparison.OrdinalIgnoreCase))return;
  Rules.Real(ProgramPath);
  string target=Path.Combine(Path.GetDirectoryName(ProgramPath),FixedName);
  File.Move(ProgramPath,target);
  ProgramPath=target;
 }
 static bool RemoveVerified(string file,string digest){
  // The previous process can still have its image mapped when the new window opens.
  for(int i=0;i<25&&File.Exists(file);i++){
   try{Rules.Check(file,digest);File.Delete(file);return true;}
   catch(IOException){}
   catch(UnauthorizedAccessException){}
   Thread.Sleep(200);
  }
  return !File.Exists(file);
 }
 internal static void CleanupAfterStart(string live,Version version){
  string dir=Path.GetDirectoryName(live),name=Path.GetFileName(live);
  try{
   Rules.Real(live);
   bool legacy=String.Equals(name,FixedName,StringComparison.OrdinalIgnoreCase)&&version==new Version(1,3,0,0);
   foreach(string file in Directory.EnumerateFiles(dir,"MiBudsStudio-*.exe.*.previous")){
    try{
     string leaf=Path.GetFileName(file);
     if(legacy&&Regex.IsMatch(leaf,@"\A"+Regex.Escape(LegacyName)+@"\.[a-f0-9]{32}\.previous\z",RegexOptions.IgnoreCase)){
      Rules.Check(file,LegacyHash);
      // A manual same-version replacement can leave the first v1.3 under the v1.2 name.
      string old=Path.Combine(dir,LegacyName);
      if(File.Exists(old)&&Rules.Sha(Rules.Read(old))==First13Hash&&!RemoveVerified(old,First13Hash))continue;
      RemoveVerified(file,LegacyHash);
      continue;
     }
     var m=Regex.Match(leaf,@"\A"+Regex.Escape(name)+@"\.([A-F0-9]{64})\.previous\z");
     if(!m.Success)continue;
     Rules.Check(file,m.Groups[1].Value);
     if(AssemblyName.GetAssemblyName(file).Version<version&&FileVersionInfo.GetVersionInfo(file).ProductName=="MiBuds Studio")
      RemoveVerified(file,m.Groups[1].Value);
    }catch(Exception ex){Trace.WriteLine(ex.Message);}
   }
  }catch(Exception ex){Trace.WriteLine(ex.Message);}
 }
 internal static void Install(Result r,byte[] bytes){
  Verify(r,bytes);
  string live=ProgramPath,dir=Path.GetDirectoryName(live);
  Rules.Real(live);
  string staged=Path.Combine(dir,"MiBudsStudio-"+Guid.NewGuid().ToString("N")+".exe");
  bool made=false;
  try{
   using(var file=new FileStream(staged,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
    made=true;file.Write(bytes,0,bytes.Length);file.Flush(true);
   }
   Verify(r,File.ReadAllBytes(staged));
   var a=AssemblyName.GetAssemblyName(staged);
   Rules.Ok(a.Version==r.version&&a.Name.StartsWith("MiBudsStudio",StringComparison.OrdinalIgnoreCase)&&FileVersionInfo.GetVersionInfo(staged).ProductName=="MiBuds Studio","不是匹配当前版本的单文件程序。");
   Swap(live,staged,Target(live,r),path=>{
    Verify(r,File.ReadAllBytes(path));
    using(var p=Process.Start(new ProcessStartInfo(path){WorkingDirectory=dir,UseShellExecute=false}))
     Rules.Ok(p!=null,"新版未启动。");
   });
  }finally{if(made&&File.Exists(staged))File.Delete(staged);}
 }
}
internal partial class Studio {
 bool checking,installing,closed,checkFailed;
 const string NetworkHint="检查更新失败。请更换网络环境或开启魔法，确认能访问 GitHub 后重试。";
 bool networkDismissed;
 Releases.Result latest;
 string checkMessage="启动时自动检查 GitHub 正式发布。";
 void InitUpdates(){
  Bind("RetryNetwork",CheckOnline);
  Bind("DismissNetwork",()=>{networkDismissed=true;Visible("NetworkNotice",false);});
  Bind("Repo",()=>ShowPage("RepoPanel"));Bind("StayLocal",LeaveFlow);
  Bind("BrowseRepo",()=>Browse(Releases.Repo));
  Bind("Updates",()=>{UpdateLabels();ShowPage("NetworkPanel");});
  Bind("CheckOnce",()=>{if(latest!=null&&latest.Newer)InstallUpdate();else CheckOnline();});Bind("Offline",LeaveFlow);
  Bind("OpenRelease",()=>Browse(latest==null?Releases.Repo+"/releases":latest.url));

  Get<Border>("VersionChip").MouseLeftButtonUp+=(s,e)=>{
   if(page=="Live")return;
   ShowPage("NetworkPanel");
   if(latest!=null&&latest.Newer)InstallUpdate();else CheckOnline();
  };
  win.Closed+=(s,e)=>closed=true;
#if !TEST
  win.Loaded+=(s,e)=>CheckOnline();
#endif
  UpdateLabels();
 }
 void Browse(string url){
  try{
   var u=new Uri(url);
   Rules.Ok(u.Scheme=="https"&&(u.Host=="github.com"||u.Host=="cdn.cnbj1.fds.api.mi-img.com"),"链接无效。");
   Process.Start(new ProcessStartInfo(u.AbsoluteUri){UseShellExecute=true});
  }catch{Notice("未能打开浏览器",url);}
 }
#if TEST
 internal void CheckUpdateState(bool failed,Releases.Result value){
  checkFailed=failed;latest=value;networkDismissed=false;checkMessage=failed?"系统网络 · 连接超时。":"启动时自动检查 GitHub 正式发布。";UpdateLabels();
 }
#endif
 void UpdateLabels(){
  bool newer=latest!=null&&latest.Newer;
  bool failed=checkFailed&&!checking;
  Label("NetworkAdvice").Text=NetworkHint;
  Visible("NetworkNotice",failed&&!networkDismissed);
  Btn("Updates").ToolTip=failed?NetworkHint:"检查正式版更新";
  Label("UpdateLabel").Text=checking?"检查中…":installing?"下载中…":newer?"发现新版":failed?"检查失败":"检查更新";
  Label("VersionText").Text=newer?"v1.3  ↑ 更新":"v1.3";
  Get<Border>("VersionChip").Background=Ink(newer?"#D2F7E9":"#E6ECFA");
  Get<Border>("VersionChip").ToolTip=newer?"更新至 "+latest.label:"检查正式版本";
  Label("OnlineState").Text="MiBuds Studio v1.3   ·   GitHub Releases";
  Label("OnlineDetail").Text=failed?NetworkHint+"\n"+checkMessage:checkMessage;
  Label("OnlineDetail").Foreground=Ink(failed?"#914507":"#516480");
  Label("InstallPath").Text="当前程序位置\n"+Releases.ProgramPath+"\n\n自动更新会在原目录使用新版文件名，重启助手后清理旧版。手动更新时请先退出助手，再将新版保存到原目录。";
  Btn("CheckOnce").Content=checking?"正在检测更新…":installing?"正在下载更新…":newer?"立即更新":checkFailed?"重新检测更新":latest==null?"检测更新":"再次检测更新";
  Btn("CheckOnce").IsEnabled=!checking&&!installing;
 }
 async void CheckOnline(){await CheckOnlineAsync(()=>ReleaseLookup.UsesProxy(),ReleaseLookup.Query);}
 internal async Task CheckOnlineAsync(Func<bool> proxy,Func<string,bool,Task<ReleaseLookup.Reply>> query){
  if(checking||installing)return;checking=true;networkDismissed=false;checkMessage="正在检查最新正式版…";UpdateLabels();
  try{
   var status=new Progress<string>(message=>{if(checking&&!closed){checkMessage=message;UpdateLabels();}});
   checkFailed=false;latest=await Task.Run(()=>ReleaseLookup.Check(query,proxy(),s=>((IProgress<string>)status).Report(s)));
   checkMessage=(latest.Newer?"发现正式版 "+latest.label+"，可直接更新。":
    latest.version==Releases.Current?"当前已是最新正式版。":"最新正式版为 "+latest.label+"，本机版本较新。")+
    "\n"+(latest.detail??"来源为 "+latest.route+"。");
  }catch(Exception e){
   latest=null;checkFailed=true;checkMessage=e.Message;
  }finally{checking=false;if(!closed)UpdateLabels();}
 }
 async void InstallUpdate(){
  var r=latest;
  if(checking||installing||r==null||!r.Newer||r.asset==null)return;
  if(!Confirm("将下载并校验 "+r.label+"，重启助手后清理旧版。请先导出未保存的编辑内容。\n\n更新后的位置\n"+Releases.Target(Releases.ProgramPath,r),"更新 MiBuds Studio","下载并更新"))return;
  installing=true;checkMessage="正在下载 "+r.label+"，超时后可手动下载。";UpdateLabels();
  try{
   var bytes=await ReleaseLookup.Package(r,Download.ReleaseAsset);
   if(closed)return;
   Releases.Install(r,bytes);win.Close();
  }catch(Exception e){
   checkMessage=(e is OperationCanceledException?"下载超时。":"更新未完成，"+e.Message)+" 请从 Releases 手动下载并安装到下方目录。";
  }finally{installing=false;if(!closed)UpdateLabels();}
 }
}
