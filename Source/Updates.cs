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
 internal static string ProgramPath{get{return Assembly.GetExecutingAssembly().Location;}}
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
 internal static void Swap(string live,string staged,Action<string> launch){
  var backup=live+"."+Guid.NewGuid().ToString("N")+".previous";
  File.Move(live,backup);
  bool replaced=false;
  try{
   File.Move(staged,live);replaced=true;launch(live);
  }catch{
   if(replaced)File.Move(live,staged);
   File.Move(backup,live);throw;
  }
  // Windows releases the executable after shutdown. Keep the prior version for rollback.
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
   Swap(live,staged,path=>{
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
  Label("InstallPath").Text="当前程序位置\n"+Releases.ProgramPath+"\n\n自动更新会直接替换此文件并重启助手。手动更新时请先退出助手，将新程序保存到同一位置并替换原文件。";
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
  if(!Confirm("将下载 "+r.label+" 并校验后覆盖当前程序。请先导出未保存的编辑内容。\n\n"+Releases.ProgramPath,"更新 MiBuds Studio","下载并更新"))return;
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
