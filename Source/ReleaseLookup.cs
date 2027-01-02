using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

// Check only the official latest Release redirect. No REST API, token or third-party feed.
internal static class ReleaseLookup {
 internal const string Web=Releases.Repo+"/releases/latest";
 internal sealed class Reply {internal int code;internal string location;}
 internal static async Task<Reply> Query(string url,bool system){
  Rules.Ok(url==Web,"无效的更新地址。");
  using(var h=new HttpClientHandler{UseProxy=system,UseCookies=false,UseDefaultCredentials=false,AllowAutoRedirect=false})
  using(var http=new HttpClient(h)){
   http.Timeout=TimeSpan.FromSeconds(7);
   http.DefaultRequestHeaders.UserAgent.ParseAdd("MiBudsStudio/1.3");
   using(var response=await http.GetAsync(url,HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false)){
    return new Reply{code=(int)response.StatusCode,location=response.Headers.Location==null?null:response.Headers.Location.ToString()};
   }
  }
 }
 internal static Releases.Result WebResult(Reply r){
  Rules.Ok(new[]{301,302,303,307,308}.Contains(r.code)&&!String.IsNullOrEmpty(r.location),"发布页未返回正式版本。");
  var link=new Uri(new Uri(Web),r.location);
  string prefix=Releases.Repo+"/releases/tag/";
  Rules.Ok(link.AbsoluteUri.StartsWith(prefix,StringComparison.Ordinal)&&link.Query==""&&link.Fragment=="","未找到此仓库的正式发布。");
  return Releases.ParseTag(Uri.UnescapeDataString(link.AbsoluteUri.Substring(prefix.Length)));
 }
 internal static async Task<Releases.Result> Check(Func<string,bool,Task<Reply>> query,bool proxy,Action<string> progress){
  string first=null;
  foreach(bool system in proxy?new[]{true,false}:new[]{true}){
   string route=proxy?(system?"系统网络":"直连"):"系统网络";
   progress((first==null?"":first+"，")+"正在通过"+route+"检查 GitHub Releases…");
   string error;
   try{
    var r=await query(Web,system).ConfigureAwait(false);
    if(r.code==404)error="未找到正式发布";
    else if(r.code==403)error="发布页拒绝访问（403）";
    else if(r.code>=400)error="发布页 HTTP "+r.code;
    else{
     var result=WebResult(r);result.route="GitHub Releases（"+route+"）";
     if(first!=null)result.detail=first+"，已通过直连读取正式版。";
     return result;
    }
   }catch(OperationCanceledException){error="连接超时";}
    catch(HttpRequestException){error="网络连接失败";}
    catch(Exception){error="发布页未返回可识别的版本号";}
   error=route+" · "+error;
   if(first!=null)throw new InvalidOperationException(first+"。"+error+"。");
   first=error;
  }
  throw new InvalidOperationException(first+"。");
 }
 internal static bool UsesProxy(){
  try{var proxy=WebRequest.DefaultWebProxy;return proxy!=null&&!proxy.IsBypassed(new Uri(Web));}catch{return false;}
 }
 // GitHub also exposes the SHA-256 in the HTML asset list of a Release.
 // Accept a digest only from the list item containing the exact pinned filename.
 internal static string AssetDigest(byte[] html,string asset){
  Rules.Ok(html.Length<=1048576,"附件列表过大。");
  var page=Encoding.UTF8.GetString(html);
  string relative=new Uri(asset).AbsolutePath;
  foreach(string item in page.Split(new[]{"</li>"},StringSplitOptions.None)){
   if(!item.Contains("href=\""+relative+"\"")&&!item.Contains("href=\""+asset+"\""))continue;
   var values=Regex.Matches(item,@"sha256:\s*([0-9a-fA-F]{64})(?![0-9a-fA-F])")
    .Cast<Match>().Select(m=>m.Groups[1].Value.ToUpperInvariant()).Distinct().ToArray();
   Rules.Ok(values.Length==1,"无法核实发布附件的校验值。");
   return values[0];
  }
  throw new InvalidOperationException("未找到可验证的正式版附件。");
 }
 internal static async Task<byte[]> Package(Releases.Result release,Func<string,Task<byte[]>> fetch){
  Rules.Ok(release.Newer&&release.asset!=null,"没有可安装的新版本。");
  release.hash=null;
  string name=Path.GetFileName(release.asset);
  try{
   var digest=await fetch(release.asset+".sha256").ConfigureAwait(false);
   Rules.Ok(digest.Length<=1024,"校验文件过大。");
   var m=Regex.Match(Encoding.UTF8.GetString(digest).Trim().TrimStart('\uFEFF'),@"\A([A-Fa-f0-9]{64})(?:[ \t]+\*?"+Regex.Escape(name)+@")?\z");
   Rules.Ok(m.Success,"发布附件缺少有效的 SHA-256 校验值。");
   release.hash=m.Groups[1].Value.ToUpperInvariant();
  }catch(FileNotFoundException){ /* Older releases may only expose a web digest. */ }
  if(release.hash==null){
   var html=await fetch(release.url.Replace("/releases/tag/","/releases/expanded_assets/")).ConfigureAwait(false);
   release.hash=AssetDigest(html,release.asset);
  }
  var bytes=await fetch(release.asset).ConfigureAwait(false);
  Releases.Verify(release,bytes);return bytes;
 }
}
