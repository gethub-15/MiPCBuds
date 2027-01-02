using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

// Fixed-format snapshots only. Never extract ZIP paths or load a DLL from a ZIP.
internal sealed class Snapshot {
 internal static readonly string[] Pictures={"find.gif","reset.gif","linking.gif","linkon.gif"};
 internal const string Lib="libMiPods.dll",Ui="PcControlCenter.dll";
 internal Pod BasePod {get;private set;}
 internal const string PicRoot="Assets/earphone/0605/";
 internal string identity,digest;
 internal bool legacy,personalized,camera;
 internal byte[] baseline,component,control;
 internal readonly List<Profile> profiles=new List<Profile>();
 internal readonly Dictionary<string,byte[]> pics=new Dictionary<string,byte[]>();
 internal static byte[] Manifest(Dictionary<string,string> entries){
  return Encoding.UTF8.GetBytes(String.Join("\n",entries.OrderBy(k=>k.Key,StringComparer.Ordinal).Select(k=>k.Value+"  "+k.Key)));
 }
 static int Bound(string n){
  if(n=="version.txt")return 256;
  if(n=="checksums.txt")return 8192;
  if(n=="components/base.dll"||n=="components/"+Lib||n=="components/"+Ui)return Profile.Limit;
  if(Pictures.Any(f=>n==PicRoot+f))return Profile.Limit;
  if(Regex.IsMatch(n,@"\Aprofiles/(?:0201[0-9A-F]{6}|0101[0-9A-F]{4})\.buds\z"))return Profile.MaxSize;
  return 0;
 }
 internal static Snapshot Open(string path){
  Rules.Real(path);
  var snap=new Snapshot();
  using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read)){
   Rules.Ok(f.Length>0&&f.Length<=192L*1024*1024,"文件为空或超过完整备份的大小限制。");
   using(var z=new ZipArchive(f,ZipArchiveMode.Read))snap.Validate(z);
  }
  return snap;
 }
 void Validate(ZipArchive z){
  Rules.Ok(z.Entries.Count>0&&z.Entries.Count<=25,"备份文件数量不符合要求。");
  var files=new Dictionary<string,byte[]>(StringComparer.Ordinal);
  var hashes=new Dictionary<string,string>(StringComparer.Ordinal);
  foreach(var e in z.Entries){
   string n=e.FullName;int limit=Bound(n);
   Rules.Ok(limit!=0&&!files.ContainsKey(n),"存在未知文件、路径或重复条目。请使用 MiBuds Studio 的完整备份 ZIP，程序安装包不能用于恢复。");
   var bytes=Profile.ReadEntry(e,limit);files.Add(n,bytes);
   if(n!="checksums.txt")hashes.Add(n,Rules.Sha(bytes));
  }
  legacy=!files.ContainsKey("checksums.txt");
  byte[] manifest=Manifest(hashes);
  Rules.Ok(legacy||manifest.SequenceEqual(files["checksums.txt"]),"备份内容发生变化，文件校验失败。");
  digest=Rules.Sha(manifest);
  Rules.Ok(files.ContainsKey("version.txt"),"没有找到完整备份的版本信息。");
  var lines=Encoding.UTF8.GetString(files["version.txt"]).Replace("\r","").Split('\n');
  Rules.Ok(lines.Length==2&&lines[0]==Manager.Target,"仅支持小米电脑管家 "+Manager.Target+" 的备份。");
  identity=lines[1];
  var parts=identity.Split(':');Rules.Ok(parts.Length==2,"组件清单不完整。");
  bool rebuild=parts[1]!=UIBack.Stock&&parts[1]!=UIBack.Enhanced;
  Store validated=null;
  if(parts[1]==UIBack.Enhanced){
   Rules.Ok(files.TryGetValue("components/"+Ui,out control)&&Rules.Sha(control)==UIBack.Enhanced,"控制中心文件与已核对的版本不一致。");
  }else if(!rebuild)Rules.Ok(!files.ContainsKey("components/"+Ui),"存在清单外的控制中心文件。");
  if(parts[0]!=Health.Original){
   Rules.Ok(files.TryGetValue("components/base.dll",out baseline),"缺少耳机基础组件。");
   validated=Store.FromBase(baseline);BasePod=validated.BasePod;
   foreach(var pair in files.Where(e=>e.Key.StartsWith("profiles/",StringComparison.Ordinal))){
    var profile=Profile.Load(pair.Value);
    Rules.Ok(profile.Gif!=null&&pair.Key=="profiles/"+profile.Pod.Id+".buds","扩展编号或素材不完整。");
    profiles.Add(profile);
   }
   // Compare the entire saved component with the deterministic output; use only the reconstruction.
   component=validated.Build(profiles.Select(p=>p.Pod));
   byte[] recorded;
   Rules.Ok(files.TryGetValue("components/"+Lib,out recorded)&&Rules.Sha(recorded)==parts[0],"快连组件校验失败。");
   if(!component.SequenceEqual(recorded)&&!validated.StockBase)component=validated.Rebuild(profiles.Select(p=>p.Pod),false);
   Rules.Ok(component.SequenceEqual(recorded),"快连组件与基础适配及扩展配置不一致。");
   if(BasePod==null)Rules.Ok(!files.Keys.Any(k=>k.StartsWith(PicRoot)),"备份含无关素材。");
   else foreach(var n in Pictures){
    byte[] picture;
    Rules.Ok(files.TryGetValue(PicRoot+n,out picture),"备份缺少 耳机素材 "+n+"，请从原配置重新导出。");
    Picture.ValidateGif(picture);pics.Add(n,picture);
   }
  }
  if(rebuild){
   byte[] recordedUI;
   control=PopupTitle.Identify(Manager.Folder,validated,profiles.Select(x=>x.Pod),parts[1],out camera,out personalized);
   Rules.Ok(control!=null&&files.TryGetValue("components/"+Ui,out recordedUI)&&control.SequenceEqual(recordedUI),"无法复现控制中心设置，请检查耳机名称和摄像头提示配置。");
  }
  if(parts[0]==Health.Original){
   Rules.Ok(control!=null&&files.Keys.All(k=>k=="checksums.txt"||k=="version.txt"||k=="components/"+Ui),"备份中没有可恢复的适配，或包含未声明的项目。");
  }
 }
 internal string Description(){
  var title=BasePod!=null?BasePod.Label+"   ·   基础适配":profiles.Count>0?"耳机弹窗配置":"仅包含控制中心配置";
  if(profiles.Count>0)title+="\n"+String.Join("\n",profiles.Select(p=>p.Pod.Label));
  if(personalized)title+="\n控制中心  自定义弹窗名称";
  if(camera)title+="\n隐藏摄像头状态弹窗（异常 3），包括真正禁用摄像头时的同类提示。";
  if(control!=null&&!camera&&!personalized)title+="\n控制中心  自动打开详情页";
  return title;
 }
}

internal sealed class SnapshotPlan {
 readonly Snapshot snap;
 readonly string folder;
 internal readonly Health before;
 internal bool NeedsBackup {get{return before.ready&&changes.Count!=0;}}
 internal bool Identical {get{return changes.Count==0;}}
 internal string Fingerprint {get{return before.identity+"|"+snap.digest+"|"+String.Join("|",checks.Select(p=>p.Key+"="+p.Value).OrderBy(x=>x,StringComparer.Ordinal));}}
 sealed class Write {
  internal string path,after,prior,undo;
  internal byte[] bytes;
 }
 readonly List<Write> changes=new List<Write>();
 readonly Dictionary<string,string> checks=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
 readonly List<string> newDirs=new List<string>();
 readonly List<Write> done=new List<Write>();
 static string HashAt(string path){
  Rules.Ok(!Directory.Exists(path),"文件与目录同名，已停止。");
  if(File.Exists(path))return Rules.Sha(Rules.Read(path));
  string closest=Path.GetDirectoryName(path);
  while(!Directory.Exists(closest)){
   Rules.Ok(closest!=null&&!File.Exists(closest),"素材路径不可用。");closest=Path.GetDirectoryName(closest);
  }
  Rules.Real(closest);return null;
 }
 void Plan(string path,byte[] bytes,bool replace){
  var prior=HashAt(path);var expected=Rules.Sha(bytes);
  checks.Add(path,prior);
  if(prior==expected)return;
  Rules.Ok(replace||prior==null,"已有不同的文件，为保护本机数据未覆盖 "+Path.GetFileName(path)+"。");
  changes.Add(new Write{path=path,prior=prior,after=expected,bytes=bytes});
 }
 void Original(string name,string suffix,string wanted){
  string live=Path.Combine(folder,name),bak=live+suffix;
  string source=File.Exists(bak)?bak:live;
  Rules.Check(source,wanted);
  Rules.Ok(Trust.Verify(source)==0,"原厂文件签名验证失败，不能保证可恢复。");
  Plan(bak,Rules.Read(source),false);
 }
 internal SnapshotPlan(string root,Snapshot snapshot){
  snap=snapshot;folder=root;Rules.Real(root);
  before=new Health(root);Rules.Ok(before.ready||before.stock,before.state);
  string lib=Path.Combine(root,Snapshot.Lib),ui=Path.Combine(root,Snapshot.Ui);
  string[] old=before.identity.Split(':');
  if(snap.component!=null){
   Original(Snapshot.Lib,".RB3-original.bak",Health.Original);
   string baseline=lib+".BudsStudio-Test03.bak";
   if(Rules.Sha(snap.baseline)==Store.BaseHash&&(snap.profiles.Count>0||File.Exists(baseline)))Plan(baseline,snap.baseline,false);
   string assets=Path.Combine(root,"Assets","earphone");
   Rules.Real(assets);
   foreach(var kv in snap.pics){
    string path=Path.Combine(assets,"0605",kv.Key);
    // Retained 0605 files may be reused. Unknown inactive files are never overwritten.
    bool known=before.data!=null||HashAt(path)=="0C7422F314CC8D705A968DD3B180AD63D876FD96C77DC2021D7A5E517FA3F71D";
    Plan(path,kv.Value,known);
   }
   var template=Store.FromBase(snap.baseline);
   foreach(var p in snap.profiles){
    string dir=Path.Combine(assets,p.Pod.ManagedKey(template.Native(p.Pod.Id)));
    bool managed=Directory.Exists(dir)&&Store.Own(dir);
    if(Directory.Exists(dir))Rules.Ok(managed,"素材目录 "+p.Pod.Key+" 已有其他文件，无法安全替换。");
    bool replace=managed&&before.data!=null&&before.data.pods.Any(x=>x.Id==p.Pod.Id);
    for(int i=0;i<4;i++)Plan(Path.Combine(dir,Snapshot.Pictures[i]),p.Images[i],replace);
    Plan(Path.Combine(dir,"BudsStudio.sha256"),Encoding.ASCII.GetBytes(Store.Manifest(p.Images)),replace);
   }
  }
  if(snap.control!=null)Original(Snapshot.Ui,".RB3-UI-original.bak",UIBack.Stock);
  // If this archive records a stock component, restore it only from the verified local backup.
  if(snap.control!=null)Plan(ui,snap.control,true);
  else if(old[1]!=UIBack.Stock)Plan(ui,Rules.Read(ui+".RB3-UI-original.bak"),true);
  if(snap.component!=null)Plan(lib,snap.component,true);
  else if(old[0]!=Health.Original)Plan(lib,Rules.Read(lib+".RB3-original.bak"),true);
 }
 void Commit(Write w){
  string dir=Path.GetDirectoryName(w.path);
  if(!Directory.Exists(dir)){
   Rules.Real(Path.GetDirectoryName(dir));Directory.CreateDirectory(dir);newDirs.Add(dir);
  }
  Rules.Real(dir);
  string tmp=Path.Combine(dir,"Buds-"+Guid.NewGuid().ToString("N")+".tmp");
  bool made=false;
  try{
   using(var file=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
    made=true;file.Write(w.bytes,0,w.bytes.Length);file.Flush(true);
   }
   Rules.Check(tmp,w.after);Rules.Ok(HashAt(w.path)==w.prior,"目标文件已改变。");
   if(w.prior==null)File.Move(tmp,w.path);
   else{w.undo=tmp+".prev";File.Replace(tmp,w.path,w.undo);}
   made=false;done.Add(w);Rules.Check(w.path,w.after);
   if(w.undo!=null)Rules.Check(w.undo,w.prior);
  }finally{if(made&&File.Exists(tmp))File.Delete(tmp);}
 }
#if TEST
 internal int simulateFailureAt=-1;
#endif
 internal void Apply(string preserved){
#if TEST
  Rules.Ok(Path.GetFullPath(folder).StartsWith(Path.GetFullPath("QA\\sandbox")+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase),"测试只允许操作隔离副本。");
#else
  Rules.Ok(folder==Manager.Folder,"安装目录不一致。");Manager.RequireVersion();Rules.NeedExit();
#endif
  Rules.Ok(!Identical,"当前状态与备份一致。");
  if(snap.camera)CameraFilter.CheckWrapper();
  if(NeedsBackup){
   Rules.Ok(!String.IsNullOrEmpty(preserved),"请先备份当前修改。");
   var keep=Snapshot.Open(preserved);
   Rules.Ok(keep.identity==before.identity&&new SnapshotPlan(folder,keep).Identical,"当前备份与本机配置不符，已停止。");
  }
  Rules.Ok(new SnapshotPlan(folder,snap).Fingerprint==Fingerprint,"确认期间本机文件有变化，请重新选择备份。");
  try{
   foreach(var w in changes){
    Commit(w);
#if TEST
    if(done.Count==simulateFailureAt)throw new IOException("simulated write failure");
#endif
   }
   var health=new Health(folder);
   Rules.Ok(health.ready&&health.identity==snap.identity&&new SnapshotPlan(folder,snap).Identical,"恢复后复核失败。");
  }catch(Exception problem){
   var errors=new List<string>();
   foreach(var w in done.AsEnumerable().Reverse()){
    try{
     Rules.Check(w.path,w.after);
     if(w.prior==null)File.Delete(w.path);
     else{Rules.Check(w.undo,w.prior);File.Replace(w.undo,w.path,null);Rules.Check(w.path,w.prior);}
    }catch{errors.Add(Path.GetFileName(w.path));}
   }
   foreach(var dir in newDirs.AsEnumerable().Reverse())try{Directory.Delete(dir,false);}catch{}
   if(errors.Count>0)throw new IOException("部分文件未能回退，请勿启动管家。请保留现场备份并核对 "+String.Join("、",errors),problem);
   throw new IOException("已回退本次写入。"+problem.Message,problem);
  }
  foreach(var w in done)if(w.undo!=null)try{File.Delete(w.undo);}catch{}
 }
}