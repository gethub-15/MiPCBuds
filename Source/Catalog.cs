using System;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Reflection;
using System.Web.Script.Serialization;

internal sealed class ModelEntry {
 public string id {get;set;}
 public string mapped {get;set;}
 public string name {get;set;}
 public string color {get;set;}
 public string region {get;set;}
 public string aliases {get;set;}
 public string note {get;set;}
 public string kind {get;set;}
 public string[] urls {get;set;}
 public string[] files {get;set;}
 public string[] hashes {get;set;}
 public string[] refs {get;set;}
 internal string Code{get{return mapped.Length==0?id:mapped;}}
 internal bool Legacy{get{return Code.StartsWith("0000");}}
 public string Title{get{return name+"   "+(kind==""?color:kind=="缺四段"?"缺四段":"待核实");}}
 public string Codes{get{return region+"   ·   "+id+(mapped==""?"":"  /  "+mapped);}}
 public override string ToString(){return Title+"   "+id;}
 internal static readonly ModelEntry[] All=Read();
 internal static ModelEntry ForId(string id){
  if(String.IsNullOrEmpty(id))return null;
  return All.FirstOrDefault(x=>x.Code.Equals(id,StringComparison.OrdinalIgnoreCase))??
         All.FirstOrDefault(x=>x.id.Equals(id,StringComparison.OrdinalIgnoreCase));
 }
 internal bool HasPopup{get{return files.Length>0;}}
 static ModelEntry[] Read(){
  using(var r=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("Catalog.json")))
   return new JavaScriptSerializer().Deserialize<ModelEntry[]>(r.ReadToEnd());
 }
 internal static string Fold(string q){return Regex.Replace(q.ToLowerInvariant(),@"[\s\-._·]","").Replace("小米","xiaomi").Replace("红米","redmi");}
 internal static IEnumerable<ModelEntry> Search(string text){
  string q=Fold(text);
  return All.Where(i=>Fold(i.name+i.color+i.region+" "+i.aliases+" "+(i.name.Contains("Clip Neo")?"红米耳夹式耳机":"")+(i.name.Contains("耳夹")?"Xiaomi Clip":"")).Contains(q)
   ||i.id.ToLowerInvariant().Contains(q)||i.mapped.ToLowerInvariant().Contains(q)
   ||(q.Length>=2&&q.Any(char.IsLetter)&&Ordered(Fold(i.name+i.color),q)))
   .OrderByDescending(i=>i.Code.ToLowerInvariant()==q||i.id.ToLowerInvariant()==q)
   .ThenByDescending(i=>Fold(i.name)==q).ThenBy(i=>i.kind!="");
 }
 static bool Ordered(string s,string q){
  int k=0;foreach(char c in s)if(c==q[k]&&++k==q.Length)return true;
  return false;
 }
 const string Root="gethub-15/MiBuds";
 static string PathFor(string file){return String.Join("/",("小米耳机弹窗资源库/"+file).Split('/').Select(Uri.EscapeDataString));}
 internal string Github{get{return files.Length==0?"https://github.com/"+Root:"https://github.com/"+Root+(files.Length==1?"/blob/main/"+PathFor(files[0]):"/tree/main/"+PathFor(files[0].Substring(0,files[0].LastIndexOf('/'))));}}
 internal string Raw(int index,bool mirror){
  return (mirror?"https://cdn.jsdelivr.net/gh/"+Root+"@main/":"https://raw.githubusercontent.com/"+Root+"/main/")+PathFor(files[index]);
 }
 internal byte[][] Local(string root,CancellationToken token,Action<string> log){
  if(Directory.Exists(Path.Combine(root,"小米耳机弹窗资源库")))root=Path.Combine(root,"小米耳机弹窗资源库");
  Rules.Ok(files.Length>0,"请先选择参考素材。");
  var items=new List<byte[]>();
  for(int i=0;i<files.Length;i++){
   token.ThrowIfCancellationRequested();
   string path=Path.Combine(root,files[i]);
   Rules.Ok(File.Exists(path),"未在此目录找到对应素材，请选择小米耳机弹窗资源库根目录。");
   Rules.Real(path);Rules.Ok(new FileInfo(path).Length<=Animation.Limit,"文件超限。");
   var data=File.ReadAllBytes(path);Rules.Ok(Rules.Sha(data)==hashes[i],"本地素材与清单不符。请通过导入 ZIP 或上传素材自定义。");
   if(files.Length>1)Picture.ValidateGif(data);
   items.Add(data);
  }
  var result=items.Count==1?Animation.ConvertZip(items[0],token,log):items.ToArray();
  log("本地资源库  ·  已校验四段素材");return result;
 }
 internal async Task<byte[][]> Get(CancellationToken token,Action<string> log,Func<string,int,CancellationToken,Task<byte[]>> fetch){
  string prior="";
  Action<string> status=s=>{token.ThrowIfCancellationRequested();log(prior+s);};

  for(int step=0;step<urls.Length+(files.Length==0?0:2);step++){
   token.ThrowIfCancellationRequested();
   bool original=step<urls.Length,mirror=step>urls.Length;
   string label=original?(step==0?"小米原址":"小米映射地址"):mirror?"jsDelivr 镜像":"GitHub";
   status(label+"素材下载中…");
   try{
    var parts=new List<byte[]>();
    for(int i=0;i<(original?1:files.Length);i++){
     if(!original&&files.Length>1)status(label+"素材下载中  "+(i+1)+" / 4");
     var bytes=await fetch(original?urls[step]:Raw(i,mirror),!original&&files.Length>1?Profile.Limit:Animation.Limit,token).ConfigureAwait(false);
     if(!original||files.Length==1)Rules.Ok(Rules.Sha(bytes)==hashes[i],"文件校验不一致");
     parts.Add(bytes);
    }
    prior="";byte[][] data;
    if(parts.Count==1)data=Animation.ConvertZip(parts[0],token,s=>status(label+"下载成功 · 正在"+s));
    else{data=parts.ToArray();foreach(var b in data)Picture.ValidateGif(b);}
    status(label+"下载成功 · 弹窗素材已准备好");return data;
   }catch(Exception e){
    token.ThrowIfCancellationRequested();
    if(e.Message.Contains("WebP 图像扩展")){prior="";status(e.Message);return null;}
    prior=label+(e is OperationCanceledException?"下载超时":"下载失败")+"，";
   }
  }
  prior="";status(files.Length==0?(refs.Length>0?"本款原包暂不可用，请选择参考动画或自定义。":"暂无完整四段素材，请自行上传。"):"自动获取失败，请手动下载或自定义素材。");
  return null;
 }
}
internal static class Download {
 internal static Task<byte[]> Read(string url,int max,CancellationToken token){return ReadRoute(url,max,token,true);}
 internal static async Task<byte[]> ReleaseAsset(string url){
  bool checksum=url.EndsWith(".sha256",StringComparison.Ordinal);
  int limit=checksum||url.Contains("/releases/expanded_assets/")?1048576:32*1024*1024;
  using(var deadline=new CancellationTokenSource(TimeSpan.FromSeconds(checksum?16:40))){
   bool proxy=ReleaseLookup.UsesProxy();
   using(var primary=CancellationTokenSource.CreateLinkedTokenSource(deadline.Token)){
    if(proxy)primary.CancelAfter(TimeSpan.FromSeconds(checksum?8:21));
    try{return await ReadRoute(url,limit,primary.Token,true).ConfigureAwait(false);}
    catch(FileNotFoundException){throw;}
    catch(Exception){if(!proxy||deadline.IsCancellationRequested)throw;}
   }
   return await ReadRoute(url,limit,deadline.Token,false).ConfigureAwait(false);
  }
 }
 static async Task<byte[]> ReadRoute(string url,int max,CancellationToken token,bool system){
  using(var timer=CancellationTokenSource.CreateLinkedTokenSource(token))
  using(var http=new HttpClient(new HttpClientHandler{UseProxy=system,UseCookies=false,UseDefaultCredentials=false,AllowAutoRedirect=false})){
   timer.CancelAfter(TimeSpan.FromSeconds(max>Animation.Limit?40:12));
   http.MaxResponseContentBufferSize=max;http.DefaultRequestHeaders.UserAgent.ParseAdd("MiBudsStudio/1.2");
   for(int hop=0;hop<5;hop++){
    var uri=new Uri(url);Rules.Ok(uri.Scheme=="https"&&uri.IsDefaultPort&&uri.UserInfo==""&&
     new[]{"cdn.cnbj1.fds.api.mi-img.com","raw.githubusercontent.com","cdn.jsdelivr.net","github.com","release-assets.githubusercontent.com","objects.githubusercontent.com"}.Contains(uri.Host),"下载地址未通过检查");
    using(var response=await http.GetAsync(uri,timer.Token).ConfigureAwait(false)){
     int code=(int)response.StatusCode;
     if(code>=300&&code<400&&response.Headers.Location!=null){url=new Uri(uri,response.Headers.Location).AbsoluteUri;continue;}
     if(code==404&&url.EndsWith(".sha256",StringComparison.Ordinal))throw new FileNotFoundException("未提供单独的校验文件。");
     Rules.Ok(code==200,code==404?"未找到文件 (404)":"HTTP "+code);
     return await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
    }
   }
   throw new IOException("跳转次数超限");
  }
 }
}
