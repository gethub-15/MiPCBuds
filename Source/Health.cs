using System;
using System.Linq;
using System.IO;
using System.IO.Compression;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Diagnostics;
using Microsoft.Win32;

internal static class Trust {
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
 struct FileInfoW {public uint size;[MarshalAs(UnmanagedType.LPWStr)] public string path;public IntPtr h,subj;}
 [StructLayout(LayoutKind.Sequential)]
 struct Data {
  public uint size;public IntPtr callback,client;
  public uint ui,revoke,choice;public IntPtr file;
  public uint action;public IntPtr state,url;
  public uint flags,ctx;public IntPtr settings;
 }
 [DllImport("wintrust.dll",ExactSpelling=true)]
 static extern int WinVerifyTrust(IntPtr hwnd,ref Guid action,ref Data data);
 internal static int Verify(string file){
  Rules.Real(file);
  var guid=new Guid("00AAC56B-CD44-11D0-8CC2-00C04FC295EE");
  var fi=new FileInfoW{size=(uint)Marshal.SizeOf(typeof(FileInfoW)),path=file};
  var data=new Data{size=(uint)Marshal.SizeOf(typeof(Data)),ui=2,choice=1,flags=0x1000,action=1};
  data.file=Marshal.AllocHGlobal((int)fi.size);
  try{
   Marshal.StructureToPtr(fi,data.file,false);
   try{return WinVerifyTrust(new IntPtr(-1),ref guid,ref data);}
   finally{data.action=2;WinVerifyTrust(new IntPtr(-1),ref guid,ref data);}
  }finally{Marshal.DestroyStructure(data.file,typeof(FileInfoW));Marshal.FreeHGlobal(data.file);}
 }
 internal static string Report(string file){
  try{
   if(!File.Exists(file))return "未找到";
   int code=Verify(file);
   if(code==0)return "签名有效";
   if((uint)code==0x80096010)return "签名不匹配";
   if((uint)code==0x800B0100)return "未找到签名";
   return "未能验证  0x"+code.ToString("X8");
  }catch{return "读取失败";}
 }
}
internal static class Manager {
 public const string Target="5.8.1.140";
 public static readonly string Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),@"MI\XiaomiPCManager");
 public static readonly string Folder=Path.Combine(Root,Target);
 internal static string Strict(string text){
  return text!=null&&Regex.IsMatch(text,@"\A[0-9]{1,5}(\.[0-9]{1,5}){3}\z")?text:null;
 }
 static string RegistryVersion(){
  foreach(var view in new[]{RegistryView.Registry64,RegistryView.Registry32}){
   try{
    using(var root=RegistryKey.OpenBaseKey(RegistryHive.LocalMachine,view))
    using(var k=root.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\XiaomiPCManager")){
     if(k!=null){var v=Strict(k.GetValue("DisplayVersion") as string);if(v!=null)return v;}
    }
   }catch{}
  }
  return null;
 }
 internal static string FromRun(string root){
  try{
   string marker=Path.Combine(root,".run");
   if(!File.Exists(marker)||new FileInfo(marker).Length>2048)return null;
   var m=Regex.Match(File.ReadAllText(marker),@"""version""\s*:\s*""([^""]+)""");
   return Strict(m.Groups[1].Value);
  }catch{return null;}
 }
 internal static string Detect(){
  try{
   string ver=FromRun(Root);if(ver==null&&File.Exists(Path.Combine(Root,".run")))return "版本异常";
   var installed=RegistryVersion();
   if(installed!=null&&ver!=null&&installed!=ver)return "版本不一致";
   ver=ver??installed;
   if(ver==null)return !Directory.Exists(Root)||!Directory.EnumerateDirectories(Root).Any(d=>File.Exists(Path.Combine(d,"XiaomiPcManager.exe")))?"未安装":"未识别";
   string path=Path.Combine(Root,ver,"XiaomiPcManager.exe");
   if(!File.Exists(path))return "未安装";
   Rules.Real(path);
   if(Strict(FileVersionInfo.GetVersionInfo(path).FileVersion)!=ver)return "版本不一致";
   return ver;
  }catch{return "读取失败";}
 }
 internal static void RequireVersion(){
  Rules.Ok(Detect()==Target,"管家版本已变化或无法核对。当前仅适配 "+Target+"，请等待重新适配，勿跨版本写入。");
 }
}
internal sealed class Health {
 internal const string Original="D5D575DDE8797F4A20BAF878E92334EFE74169FFC4680D8738BC113CC1B942A4";
 internal readonly string root;
 internal readonly List<Part> changes=new List<Part>();
 internal sealed class Part {
  internal string file,bak,hash,target;
  public void Check(){
   Rules.Check(file,hash);Rules.Check(bak,target);
   Rules.Ok(Trust.Verify(bak)==0,"原厂备份签名核验失败，已停止。");
  }
 }
 internal Store data;
 internal string state,identity;
 internal bool ready,stock,camera,aliases,legacyUi;
 static readonly string[] names={"find.gif","reset.gif","linking.gif","linkon.gif"};
 internal Health(string folder){
  root=folder;
  try{
   string lib=Path.Combine(root,"libMiPods.dll"),ui=Path.Combine(root,"PcControlCenter.dll");
   string live=Rules.Sha(Rules.Read(lib)),currentUI=Rules.Sha(Rules.Read(ui));
   identity=live+":"+currentUI;
   if(live!=Original){
    data=new Store(root);
    changes.Add(new Part{file=lib,bak=lib+".RB3-original.bak",hash=live,target=Original});
   }
   if(currentUI!=UIBack.Stock){
    legacyUi=currentUI==UIBack.Enhanced;
    Rules.Ok(legacyUi||PopupTitle.Identify(root,data,data==null?new List<Pod>():data.pods,currentUI,out camera,out aliases)!=null,"控制中心存在未知改动，已停止自动恢复。");
    changes.Add(new Part{file=ui,bak=ui+".RB3-UI-original.bak",hash=currentUI,target=UIBack.Stock});
   }
   stock=changes.Count==0;
   if(stock){state="两个组件都与已核对的原厂文件一致，无需恢复。";return;}
   state=(data==null?"":"已启用耳机弹窗，包含 "+data.pods.Count+" 个扩展型号。")+
     (legacyUi?"控制中心已修改。":aliases?"已启用弹窗自定义名称。":"")+(camera?"已隐藏摄像头状态弹窗（异常 3）。":"");
   foreach(var item in changes)item.Check();
   state+="原厂备份的哈希和签名已通过校验。";
   ready=true;
  }catch(Exception e){state="暂不可恢复。"+e.Message;}
 }
 internal string Backup(string path){
  Rules.Ok(ready,"无法验证待备份组件。");
  var checks=new Dictionary<string,string>();
  Rules.Real(Path.GetDirectoryName(Path.GetFullPath(path)));
  using(var s=new FileStream(path,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None)){
   using(var z=new ZipArchive(s,ZipArchiveMode.Create,true)){
    Action<string,byte[]> put=(key,bytes)=>{Profile.Entry(z,key,bytes);checks.Add(key,Rules.Sha(bytes));};
    foreach(var item in changes){
     item.Check();
     var b=Rules.Read(item.file);Rules.Ok(Rules.Sha(b)==item.hash,"快照期间组件已变化。");
     put("components/"+Path.GetFileName(item.file),b);
    }
    if(data!=null){
     put("components/base.dll",data.baseline);
     foreach(var p in data.pods){
      var profile=Profile.Installed(data,p);
      put("profiles/"+p.Id+".buds",profile.Pack());
     }
     if(data.BasePod!=null)foreach(string n in names){
      string file=Path.Combine(data.assets,"0605",n);
      var pic=Rules.Read(file);Picture.ValidateGif(pic);put("Assets/earphone/0605/"+n,pic);
     }
    }
    put("version.txt",Encoding.UTF8.GetBytes(Manager.Target+"\r\n"+identity));
    put("checksums.txt",Snapshot.Manifest(checks));
   }
   s.Flush(true);s.Position=0;
   using(var z=new ZipArchive(s,ZipArchiveMode.Read,true)){
    Rules.Ok(z.Entries.Count==checks.Count,"备份不完整。");
    foreach(var pair in checks)Rules.Ok(Rules.Sha(Profile.ReadEntry(z.GetEntry(pair.Key),Profile.MaxSize))==pair.Value,"备份校验失败。");
   }
  }
  Snapshot.Open(path);return path;
 }
 internal void Restore(){
  Rules.Ok(ready,"原厂备份不可用。");
#if TEST
  Rules.Ok(Path.GetFullPath(root).StartsWith(Path.GetFullPath("QA\\sandbox") + Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase),"测试只允许操作隔离副本。");
#else
  Rules.Ok(root==Manager.Folder,"安装目录不匹配。");Manager.RequireVersion();Rules.NeedExit();
#endif
  var latest=new Health(root);
  Rules.Ok(latest.ready&&latest.identity==identity,"组件在确认后发生变化，已取消恢复。");
  var done=new List<KeyValuePair<Part,string>>();
  try{
   foreach(var p in changes){
    string tmp=Path.Combine(root,"Buds-"+Guid.NewGuid().ToString("N")+".tmp"),prev=tmp+".prev";
    p.Check();File.Copy(p.bak,tmp,false);
    try{
     Rules.Check(tmp,p.target);p.Check();
     File.Replace(tmp,p.file,prev);done.Add(new KeyValuePair<Part,string>(p,prev));
     Rules.Check(prev,p.hash);Rules.Check(p.file,p.target);
     Rules.Ok(Trust.Verify(p.file)==0,"恢复后签名验证失败。");
    }finally{if(File.Exists(tmp))File.Delete(tmp);}
   }
  }catch{
   foreach(var pair in done.AsEnumerable().Reverse()){
    Rules.Check(pair.Value,pair.Key.hash);Rules.Check(pair.Key.file,pair.Key.target);
    File.Replace(pair.Value,pair.Key.file,null);Rules.Check(pair.Key.file,pair.Key.hash);
   }
   throw;
  }
  foreach(var pair in done)try{File.Delete(pair.Value);}catch{}
 }
}
