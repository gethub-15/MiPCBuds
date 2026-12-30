using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Dict=System.Collections.Generic.Dictionary<string,object>;

internal static class Releases {
 internal const string Repo="https://github.com/gethub-15/MiPCBuds";
 const string Api="https://api.github.com/repos/gethub-15/MiPCBuds/";
 internal static readonly Version Current=new Version(1,1,0,0);
 internal sealed class Result {
  internal Version version;
  internal string label,url;
  internal string note="";
  internal string Summary(){
   string prefix=version==null?"":version>Current?"发现新版 "+label+"，可前往 GitHub 查看。":
    version==Current?"当前版本与已查到的最新版本 "+label+" 一致。":"仓库中查到的版本为 "+label+"，低于本机 v1.1。";
   return prefix+(prefix.Length>0&&note.Length>0?"\n":"")+note;
  }
  internal void Take(string text,bool zip){
   var m=Regex.Match(text??"",zip?@"\ABudsStudio-v(\d+\.\d+(?:\.\d+){0,2})\.(?:zip|exe)\z":@"\A(?:BudsStudio[- ]?)?v?(\d+\.\d+(?:\.\d+){0,2})\z",RegexOptions.IgnoreCase);
   Version v;if(!m.Success||!Version.TryParse(m.Groups[1].Value,out v))return;
   v=new Version(v.Major,v.Minor,Math.Max(0,v.Build),Math.Max(0,v.Revision));
   if(version!=null&&v<=version)return;
   version=v;label="v"+m.Groups[1].Value;url=Repo+(zip?"/tree/main/dist":"/releases/tag/"+Uri.EscapeDataString(text));
  }
 }
 internal static Result Parse(string release,string dist){
  var js=new JavaScriptSerializer{MaxJsonLength=1048576,RecursionLimit=32};
  var result=new Result();
  if(release!=null){
   var r=js.DeserializeObject(release) as Dict;
   if(r!=null&&r.ContainsKey("tag_name")&&r.ContainsKey("draft")&&r.ContainsKey("prerelease")&&Object.Equals(r["draft"],false)&&Object.Equals(r["prerelease"],false))
    result.Take(r["tag_name"] as string,false);
  }
  if(dist!=null){
   var d=js.DeserializeObject(dist) as object[];
   if(d!=null)foreach(var item in d.OfType<Dict>())if(item.ContainsKey("type")&&item.ContainsKey("name")&&Object.Equals(item["type"],"file"))result.Take(item["name"] as string,true);
  }
  return result;
 }
 internal const string ReleasePath="releases/latest",DirectoryPath="contents/dist",ChecksumPath="dist/SHA256SUMS.txt";
 const string Raw="https://raw.githubusercontent.com/gethub-15/MiPCBuds/main/";
 sealed class QueryError:Exception {internal QueryError(string message):base(message){}}
 static async Task<string> Read(HttpClient http,string endpoint){
  using(var response=await http.GetAsync(endpoint==ChecksumPath?Raw+endpoint:Api+endpoint).ConfigureAwait(false)){
   if(response.StatusCode==HttpStatusCode.NotFound)return null;
   int code=(int)response.StatusCode;
   if(!response.IsSuccessStatusCode){
    IEnumerable<string> remaining;
    bool limited=code==429||(code==403&&(response.Headers.RetryAfter!=null||
     response.Headers.TryGetValues("X-RateLimit-Remaining",out remaining)&&remaining.Contains("0")));
    if(limited)throw new QueryError("GitHub 请求次数已达上限，请稍后再试");
    if(code==407)throw new QueryError("系统代理需要认证");
    throw new QueryError("HTTP "+code);
   }
   return await response.Content.ReadAsStringAsync().ConfigureAwait(false);
  }
 }
 static string Reason(Exception error){
  for(var e=error;e!=null;e=e.InnerException){
   if(e is QueryError)return e.Message;
   if(e is OperationCanceledException)return "请求超时";
   if(e is System.Security.Authentication.AuthenticationException)return "安全连接验证失败";
   var web=e as WebException;
   if(web!=null)switch(web.Status){
    case WebExceptionStatus.Timeout:return "请求超时";
    case WebExceptionStatus.NameResolutionFailure:return "域名解析失败";
    case WebExceptionStatus.ProxyNameResolutionFailure:return "代理地址解析失败";
    case WebExceptionStatus.TrustFailure:case WebExceptionStatus.SecureChannelFailure:return "安全连接验证失败";
    case WebExceptionStatus.ConnectFailure:return "无法连接，请检查网络或系统代理";
   }
  }
  return error is HttpRequestException?"网络请求失败，请检查系统代理或网络":"响应格式异常";
 }
 sealed class Reply {
  internal Result item;internal string error;internal bool missing;
 }
 static async Task<Reply> Query(Func<string,Task<string>> get,string path){
  try{
   var text=await get(path).ConfigureAwait(false);
   if(text==null)return new Reply{missing=true};
   Result found;
   if(path==ChecksumPath){
    found=new Result();
    foreach(var line in text.Split('\n')){
     var m=Regex.Match(line.Trim(),@"\A[0-9A-Fa-f]{64}\s+\*?([^\s/\\]+)\z");
     if(m.Success)found.Take(m.Groups[1].Value,true);
    }
    if(found.version==null)return new Reply{error="未识别版本清单"};
   }else{
    bool release=path==ReleasePath;
    if(!text.TrimStart().StartsWith(release?"{":"[",StringComparison.Ordinal))return new Reply{error="响应格式异常"};
    found=release?Parse(text,null):Parse(null,text);
   }
   return new Reply{item=found};
  }catch(Exception e){return new Reply{error=Reason(e)};}
 }
 internal static async Task<Result> Check(Func<string,Task<string>> get){
  // Collect failures per endpoint: a missing Release is normal for a dist-only repository.
  var replies=await Task.WhenAll(Query(get,ReleasePath),Query(get,DirectoryPath)).ConfigureAwait(false);
  var release=replies[0];var dist=replies[1];
  Reply manifest=null;
  if((dist.item==null||dist.item.version==null)&&(dist.error!=null||release.item==null||release.item.version==null))
   manifest=await Query(get,ChecksumPath).ConfigureAwait(false);
  var best=new[]{release,dist,manifest}.Where(q=>q!=null&&q.item!=null&&q.item.version!=null)
    .Select(q=>q.item).OrderByDescending(i=>i.version).FirstOrDefault()??new Result();
  var messages=new List<string>();
  if(release.error!=null)messages.Add("正式发布查询失败（"+release.error+"）。");
  if(dist.error!=null)messages.Add("程序目录查询失败（"+dist.error+"）。");
  if(manifest!=null&&manifest.item!=null&&manifest.item.version!=null)messages.Add("已读取仓库中的版本清单。");
  if(best.version==null){
   if(manifest!=null&&manifest.error!=null)messages.Add("版本清单查询失败（"+manifest.error+"）。");
   if(messages.Count==0)messages.Add("仓库中暂未找到正式版或符合命名规则的程序包。");
   else messages.Add("暂时无法确认最新版本，离线功能可正常使用。");
  }else if(release.missing&&dist.item!=null&&dist.item.version!=null)messages.Add("仓库暂无正式发布，已从 dist 目录读取版本。");
  best.note=String.Join(" ",messages);return best;
 }
 internal static Task<Result> Latest(){
  return Fetch(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false,UseDefaultCredentials=false});
 }
 internal static async Task<Result> Fetch(HttpMessageHandler transport){
  using(var client=new HttpClient(transport)){
   client.Timeout=TimeSpan.FromSeconds(8);client.MaxResponseContentBufferSize=1048576;
   client.DefaultRequestHeaders.UserAgent.ParseAdd("MiPCBuds/1.1");
   return await Check(path=>Read(client,path)).ConfigureAwait(false);
  }
 }
}

internal partial class Studio {
 static string PrefFile{get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"MiPCBuds","update-consent-v1.txt");}}
 bool checking,auto,closed;
 Releases.Result latest;
 string checkMessage="尚未检查。默认离线，只有得到允许才会向 GitHub 查询版本。";
 void InitUpdates(){
#if !TEST
  try{auto=File.Exists(PrefFile)&&File.ReadAllText(PrefFile)=="allow-github-on-launch-v1";}catch{auto=false;}
#endif
  Bind("Repo",()=>ShowPage("RepoPanel"));Bind("StayLocal",LeaveFlow);
  Bind("BrowseRepo",()=>Browse(Releases.Repo));
  Bind("Updates",()=>{UpdateLabels();ShowPage("NetworkPanel");});
  Bind("CheckOnce",()=>CheckOnline());
  Bind("Offline",LeaveFlow);
  Bind("OpenRelease",()=>{if(latest!=null&&latest.version>Releases.Current)Browse(latest.url);});
  Bind("SwitchAuto",()=>{
   try{
    if(auto){Rules.Real(Path.GetDirectoryName(PrefFile));if(File.Exists(PrefFile))Rules.Real(PrefFile);File.Delete(PrefFile);auto=false;checkMessage="已关闭启动检查。下次打开将保持离线。";UpdateLabels();}
    else {
     string dir=Path.GetDirectoryName(PrefFile);Directory.CreateDirectory(dir);Rules.Real(dir);
     if(File.Exists(PrefFile))Rules.Real(PrefFile);
     File.WriteAllText(PrefFile,"allow-github-on-launch-v1");auto=true;CheckOnline();
    }
   }catch{checkMessage="无法保存联网偏好，请检查本机用户目录权限。";UpdateLabels();}
  });
  win.Closed+=(s,e)=>closed=true;
  win.Loaded+=(s,e)=>{if(auto)CheckOnline();};
  UpdateLabels();
 }
 void Browse(string url){
  if(!url.StartsWith(Releases.Repo+"/",StringComparison.Ordinal)&&url!=Releases.Repo)return;
  try{Process.Start(new ProcessStartInfo(url){UseShellExecute=true});}catch{Notice("未能打开浏览器",url);}
 }
 void UpdateLabels(){
  bool newer=latest!=null&&latest.version!=null&&latest.version>Releases.Current;
  Label("UpdateLabel").Text=checking?"检查中…":newer?"发现新版":"检查更新";
  Btn("Updates").Foreground=Ink(newer?"#175AE2":"#445675");
  Btn("Updates").Background=Ink(newer?"#E2EBFF":"#00FFFFFF");
  Label("OnlineState").Text="当前版本 v1.1   ·   "+(auto?"已开启启动检查":"启动时离线");
  Label("OnlineDetail").Text=checking?"正在向 GitHub 查询可用版本…":checkMessage;
  Visible("OpenRelease",newer&&!checking);
  Btn("CheckOnce").Content=auto?"立即检查":"同意联网，仅检查一次";
  Btn("SwitchAuto").Content=auto?"关闭启动检查":"允许每次启动时联网检查";
  Btn("SwitchAuto").IsEnabled=Btn("CheckOnce").IsEnabled=!checking;
  Btn("Offline").Content=auto||checking?"返回主界面":"暂不联网，返回";
 }
 async void CheckOnline(){
  if(checking)return;checking=true;UpdateLabels();
  try{
   latest=await Releases.Latest();
   checkMessage=latest.Summary();
  }catch(Exception e){latest=null;checkMessage="更新检查未完成（"+e.GetType().Name+"）。离线功能可正常使用。";}
  finally{checking=false;if(!closed)UpdateLabels();}
 }
}
