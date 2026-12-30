using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Web.Script.Serialization;

internal sealed class Profile {
 internal Pod Pod;
 internal byte[] Gif;
 internal const int Limit=8388608;
 internal Profile(Pod pod,byte[] gif){
  Pod=new Pod(pod.Id,pod.Name);
  Gif=gif;
  if(gif!=null)Picture.ValidateGif(gif);
 }
 internal static void Entry(ZipArchive z,string key,byte[] data){
  var e=z.CreateEntry(key,CompressionLevel.NoCompression);
  using(var s=e.Open())s.Write(data,0,data.Length);
 }
 internal static byte[] ReadEntry(ZipArchiveEntry e,int limit){
  Rules.Ok(e!=null&&e.Length>0&&e.Length<=limit,"配置文件缺失或大小超出限制。");
  var b=new byte[(int)e.Length];int n=0;
  using(var s=e.Open()){
   while(n<b.Length){
    int read=s.Read(b,n,b.Length-n);
    Rules.Ok(read>0,"压缩文件已截断。");n+=read;
   }
   Rules.Ok(s.ReadByte()==-1,"配置长度与文件不一致。");
  }
  return b;
 }
 internal byte[] Pack(){
  var json=new JavaScriptSerializer().Serialize(new {format="MiPCBuds",version=1,model=Pod.Name,deviceId=Pod.Id,imageSHA256=Gif==null?"":Rules.Sha(Gif)});
  using(var b=new MemoryStream()){
   using(var zip=new ZipArchive(b,ZipArchiveMode.Create,true)){
    Entry(zip,"profile.json",Encoding.UTF8.GetBytes(json));
    if(Gif!=null)Entry(zip,"popup.gif",Gif);
   }
   return b.ToArray();
  }
 }
 internal static Profile Load(byte[] b){
  Rules.Ok(b!=null&&b.Length>0&&b.Length<=Limit+16384,"配置包大小不正确。");
  using(var z=new ZipArchive(new MemoryStream(b,false),ZipArchiveMode.Read)){
   Rules.Ok(z.Entries.Count>=1&&z.Entries.Count<=2&&z.Entries.All(e=>e.FullName=="profile.json"||e.FullName=="popup.gif"),"仅可导入单个 .buds 配置，不接受程序、路径或组件备份。");
   var meta=ReadEntry(z.GetEntry("profile.json"),4096);
   var js=new JavaScriptSerializer{MaxJsonLength=4096,RecursionLimit=4};
   var d=js.DeserializeObject(new UTF8Encoding(false,true).GetString(meta)) as Dictionary<string,object>;
   Rules.Ok(d!=null&&d.Count==5&&new[]{"format","version","model","deviceId","imageSHA256"}.All(d.ContainsKey)
    &&Object.Equals(d["format"],"MiPCBuds")&&Object.Equals(d["version"],1),"配置格式或版本不支持。");
   var pod=new Pod(d["deviceId"] as string??"",d["model"] as string??"");
   var pic=z.Entries.Count==2?ReadEntry(z.GetEntry("popup.gif"),Limit):null;
   Rules.Ok((d["imageSHA256"] as string)==(pic==null?"":Rules.Sha(pic)),"图片校验失败，配置可能已损坏。");
   return new Profile(pod,pic);
  }
 }
 internal static Profile Open(string path){
  Rules.Real(path);
  Rules.Ok(new FileInfo(path).Length<=Limit+16384,"配置过大。");
  return Load(File.ReadAllBytes(path));
 }
 internal static Profile Installed(Store store,Pod p){
  var dir=store.Dir(p);
  Rules.Ok(Store.Own(dir),"素材目录与初次添加时不一致，可以选择仅导出型号及编号。");
  return new Profile(p,Rules.Read(Path.Combine(dir,"find.gif")));
 }
 internal static void SaveNew(string path,byte[] b){
  Rules.Real(Path.GetDirectoryName(Path.GetFullPath(path)));
  using(var f=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None)){f.Write(b,0,b.Length);f.Flush(true);}
  Rules.Ok(Rules.Sha(File.ReadAllBytes(path))==Rules.Sha(b),"保存后验证失败。");
 }
}