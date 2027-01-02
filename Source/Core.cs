using System;
using System.Text;
using System.Text.RegularExpressions;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;

using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Diagnostics;
using System.Reflection;
using System.Globalization;
using System.Web.Script.Serialization;
using Windows.Devices.Bluetooth.Advertisement;
using Windows.Storage.Streams;
using Dict=System.Collections.Generic.Dictionary<string,object>;
[assembly:AssemblyTitle("MiBuds Studio")]
[assembly:AssemblyVersion("1.3.0.0")]
class Pod {
 public string Id,Name;
 public string Number {get;set;} public string Title {get{return Name;}} public string Code {get{return Id;}}
 public int Major,Minor,V;
 public string Key {get{return Major.ToString("X2")+Minor.ToString(V==2?"X4":"X2");}}
 public string Label {get{return Name+"    ·    "+Id;}}
 public override string ToString(){return Label;}
 public Pod(string id,string name){
  Id=id.Trim().ToUpperInvariant();Name=name.Trim();
  Rules.Ok(Regex.IsMatch(Id,@"\A(?:0201[0-9A-F]{6}|0101[0-9A-F]{4})\z"),"输入电脑管家的 10 位 V2 或 8 位 V1 型号编号。");
  V=Id.StartsWith("02")?2:1;
  Major=Convert.ToInt32(Id.Substring(4,2),16);Minor=Convert.ToInt32(Id.Substring(6),16);
  Rules.Ok(Major>0 && (V==2||Minor<=7),"主型号不能为零，V1 子型号范围为 00 至 07。");
  Rules.Ok(Regex.IsMatch(Name,@"\A[\p{L}\p{Nd} ._()（）×·+\-]{1,44}\z")&&Regex.IsMatch(Name,@"[\p{L}\p{Nd}]"),"请填写 1～44 个字的耳机名称，使用文字、数字、空格或常用连接符。");
 }
 public string ManagedKey(bool native){return native||Id=="01010605"||Id=="01010906"||Id=="01010606"?"BS"+Id:Key;}
 public Dict Row(){
  string path="Assets/earphone/"+ManagedKey(false)+"/";
  return new Dict{{"pod_code",V==2?"O74":"K76s"},{"device_id",Id},{"device_name",Name},{"v"+V+"_id",new Dict{{"major_id",Major.ToString("X2")},{"minor_id",Minor.ToString(Minor>255?"X4":"X2")}}},
   {"discovery_anim",path+"find.gif"},{"waitpair_anim",path+"reset.gif"},{"connecting_anim",path+"linking.gif"},{"connect_anim",path+"linkon.gif"},{"connectfailed_anim",path+"linkon.gif"},{"disconnect_anim",path+"linkon.gif"}};
 }
}
static class Rules {
 public static string Sha(byte[] b){using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(b)).Replace("-","");}
 public static void Ok(bool b,string s){if(!b)throw new InvalidOperationException(s);}
 public static void Real(string path){
  for(string x=Path.GetFullPath(path);x!=null;x=Path.GetDirectoryName(x))Ok((File.GetAttributes(x)&FileAttributes.ReparsePoint)==0,"检测到文件链接，请使用本机原安装目录。");
 }
 public static byte[] Read(string path){Real(path);Ok(new FileInfo(path).Length<=8388608,"文件超过 8 MB。");return File.ReadAllBytes(path);}
 public static void Check(string p,string sha){Ok(Sha(Read(p))==sha,"文件已变化，请先检查  "+Path.GetFileName(p));}
 public static bool Admin(){using(var user=WindowsIdentity.GetCurrent())return new WindowsPrincipal(user).IsInRole(WindowsBuiltInRole.Administrator);}
 public static void NeedExit(){
  Ok(Admin(),"请退出本工具，右键选择“以管理员身份运行”后再应用。");
  Ok(ManagerExit.Pending().Length==0,"管家仍在运行。请在系统托盘右键小米电脑管家，选择“退出”后重试。");
 }
}
partial class Store {
 public const string BaseHash="B527F25A28D30C2C0B91F20FE4DB6EEF1014633FCB6216E52375683B19DD722F";
 public const int Max=16;
 const int Offset=968416,Size=57092,Map=21040,Count=102,EndDisplacement=25380;
 static readonly string[] Files={"find.gif","reset.gif","linking.gif","linkon.gif"};
 public string folder,file,bak,assets,current;
 public byte[] baseline;
 internal Pod BasePod {get;private set;}
 // Identify the adapted entry by the material set included in supported snapshots.
 static Pod ReadBasePod(Dict config){
  var entry=new[]{"v1","v2"}.SelectMany(key=>((object[])config[key]).Cast<Dict>())
   .Single(row=>row.ContainsKey("discovery_anim")&&(string)row["discovery_anim"]==Snapshot.PicRoot+"find.gif");
  return new Pod((string)entry["device_id"],(string)entry["device_name"]);
 }
 public List<Pod> pods=new List<Pod>();
 public HashSet<string> original=new HashSet<string>();
 static JavaScriptSerializer js=new JavaScriptSerializer();
 static string Doc(byte[] dll){return Encoding.UTF8.GetString(dll,Offset+3,Size-3);}
 static Dict Config(byte[] dll){return (Dict)js.DeserializeObject(Doc(dll));}
 // Only an exact, previously supported baseline can be used for offline reconstruction.
 internal static Store FromBase(byte[] bytes){
  Rules.Ok(Rules.Sha(bytes)==BaseHash||Rules.Sha(bytes)==Health.Original,"无法识别该备份中的基础组件。");
  var s=new Store();s.baseline=bytes;
  var a=Config(bytes);s.BasePod=s.StockBase?null:ReadBasePod(a);
  foreach(var k in new[]{"v1","v2"})foreach(Dict row in (object[])a[k])s.original.Add((string)row["device_id"]);
  return s;
 }
 private Store(){}
 public Store(string path){
  folder=path;file=Path.Combine(path,"libMiPods.dll");bak=file+".BudsStudio-Test03.bak";assets=Path.Combine(path,"Assets","earphone");
  Rules.Real(assets);
  var live=Rules.Read(file);current=Rules.Sha(live);
  string stock=file+".RB3-original.bak";
  if(current==Health.Original||current==BaseHash){
   baseline=live;if(StockBase)bak=stock;
   ReadLayout(live);return;
  }
  // A customised 0605 can be byte-identical on both layouts. Prefer
  // a full match with the original so removal returns to factory state.
  if(File.Exists(stock)){
   var candidate=Rules.Read(stock);
   if(Rules.Sha(candidate)==Health.Original){
    baseline=candidate;
    try{ReadLayout(live);bak=stock;return;}
    catch(InvalidOperationException){if(!File.Exists(bak))throw;}
   }
  }
  Rules.Ok(File.Exists(bak),"缺少与当前管家版本匹配的原厂备份。");
  baseline=Rules.Read(bak);
  Rules.Ok(BaselineHash==BaseHash,"无法识别旧版基础备份。");
  ReadLayout(live);
 }
 void ReadLayout(byte[] live){
  pods.Clear();original.Clear();
  var a=Config(baseline);BasePod=StockBase?null:ReadBasePod(a);var b=Config(live);
  foreach(var k in new[]{"v1","v2"}){
   object[] aa=(object[])a[k],bb=(object[])b[k];
   foreach(Dict row in aa)original.Add((string)row["device_id"]);
   foreach(Dict row in bb){
    string id=(string)row["device_id"];
    if(id=="020101004A"&&Object.Equals(row["discovery_anim"],"Assets/earphone/BS020101004B/find.gif"))id="020101004B";
    if(!original.Contains(id)||Object.Equals(row["discovery_anim"],"Assets/earphone/BS"+id+"/find.gif"))
      pods.Add(new Pod(id,(string)row["device_name"]));
   }
  }
  Rules.Ok(Rules.Sha(Build(pods))==current||(!StockBase&&Rules.Sha(Rebuild(pods,false))==current),"当前组件与工具生成的内容不一致，可能已更新。已停止写入。");
 }
 internal bool Native(string id){
  // 5.8.1.140 labels the 01:004B radio record as 020101004A.
  return original.Contains(id)||id=="020101004B"&&original.Contains("020101004A");
 }
 internal static string RecordId(string id){return id=="020101004B"?"020101004A":id;}
 public bool Taken(Pod device){
  var table=StockBase?StockTable:baseline;
  for(int i=0;i<BaseCount;i++){int k=(StockBase?0:Map)+i*12;if(table[k]==device.Major&&BitConverter.ToUInt16(table,k+2)==device.Minor)return true;}
  return original.Contains(device.Id);
 }
 public byte[] Build(IEnumerable<Pod> list){return Rebuild(list,true);}
 internal byte[] Rebuild(IEnumerable<Pod> list,bool paired){
  var all=list.OrderBy(x=>x.Id,StringComparer.Ordinal).ToList();
  Rules.Ok(all.Count<=Max,"最多扩展 16 个型号。");
  byte[] output=(byte[])baseline.Clone();
  if(all.Count==0)return output;
  var config=Config(baseline);
  var pairs=new HashSet<int>();int index=BaseCount;
  bool extension=all.Any(p=>!Native(p.Id));
  if(StockBase&&extension)PrepareTable(output,all.Any(p=>p.V==1&&!Native(p.Id)));
  Rules.Ok(all.Select(p=>RecordId(p.Id)).Distinct().Count()==all.Count,"编号重复。");
  foreach(Pod p in all){
   if(Native(p.Id)){
    // Preserve native protocol metadata and isolate aliases sharing the same art.
    var matches=new[]{"v1","v2"}.SelectMany(group=>((object[])config[group]).Cast<Dict>()).Where(row=>RecordId(p.Id)==(string)row["device_id"]).ToList();
    Rules.Ok(matches.Count==1,"管家编号不能唯一匹配，请开盖核对。");
    var rowData=matches[0];rowData["device_name"]=p.Name;
    foreach(var kv in p.Row().Where(part=>part.Key.EndsWith("_anim")))
     rowData[kv.Key]=((string)kv.Value).Replace("/"+p.Key+"/","/BS"+p.Id+"/");
    continue;
   }
   Rules.Ok(!Taken(p)&&pairs.Add(p.Major*65536+p.Minor),"此型号或主、子编号已存在，请勿覆盖。");
   int k=Map+12*index++;
   Array.Clear(output,k,12);
   output[k]=(byte)p.Major;output[k+2]=(byte)(p.Minor&255);output[k+3]=(byte)(p.Minor>>8);
   output[k+4]=(byte)(p.V==2?25:5);output[k+8]=(byte)p.V;
   string v="v"+p.V;
   config[v]=((object[])config[v]).Concat(new object[]{p.Row()}).ToArray();
  }
  if(extension){
   int old=BitConverter.ToInt32(output,EndDisplacement);
   Rules.Ok(EndDisplacement+4+old==Map+Count*12,"型号表位置不匹配。");
   System.Buffer.BlockCopy(BitConverter.GetBytes(old+(index-Count)*12),0,output,EndDisplacement,4);
  }
  if(paired)SetNativeOptions(output,config,all);
  var txt=Encoding.UTF8.GetBytes(js.Serialize(config));
  Rules.Ok(txt.Length<=Size-3,"名称或资源表超出当前版本空间。");
  for(int i=Offset+3;i<Offset+Size;i++)output[i]=32;
  System.Buffer.BlockCopy(txt,0,output,Offset+3,txt.Length);
  var check=Config(output);
  Rules.Ok(((object[])check["v1"]).Length+((object[])check["v2"]).Length==index,"资源表校验失败。");
  return output;
 }
 public string Dir(Pod p){return Path.Combine(assets,p==BasePod?p.Key:p.ManagedKey(Native(p.Id)));}
 internal IEnumerable<Pod> With(Pod p){return pods.Where(q=>q.Id!=p.Id).Concat(new[]{p});}
 internal string Retained(Pod p){
  string path=Dir(p);
  if(pods.Any(q=>q.Id==p.Id)||!Directory.Exists(path))return null;
  Rules.Ok(Own(path),"存在无法核实的同名素材目录，请先检查素材与原厂副本。");
  return Rules.Sha(Rules.Read(Mark(path)));
 }
 public string Preflight(Pod p){
  if(pods.Any(q=>q.Id==p.Id))Rules.Ok(Own(Dir(p)),"原素材已被修改，请先核对备份。");
  else if(Retained(p)==null)Rules.Ok(!File.Exists(Dir(p)),"素材路径上已有文件，无法写入。");
  return Rules.Sha(Build(With(p)));
 }
 internal static string Manifest(byte[][] pics){
  var hashes=pics.Select(Rules.Sha).ToArray();
  return hashes.Distinct().Count()==1?hashes[0]:String.Join("\n",hashes);
 }
 static string Mark(string d){return Path.Combine(d,"BudsStudio.sha256");}
 internal static bool Own(string dir){
  if(!Directory.Exists(dir))return false;
  Rules.Real(dir);
  if(!File.Exists(Mark(dir))||Directory.GetFileSystemEntries(dir).Length!=5)return false;
  string sha=Encoding.ASCII.GetString(Rules.Read(Mark(dir)));
  return Files.All(x=>File.Exists(Path.Combine(dir,x)))&&sha==Manifest(Files.Select(x=>Rules.Read(Path.Combine(dir,x))).ToArray());
 }
 static void ClearDir(string dir){
  if(!Own(dir))return;
  foreach(string file in Files)File.Delete(Path.Combine(dir,file));
  File.Delete(Mark(dir));Directory.Delete(dir,false);
 }
 void Replace(byte[] target){
  string sha=Rules.Sha(target);
  Rules.Check(file,current);
  if(!File.Exists(bak)){Rules.Ok(current==BaselineHash,"缺少基准文件。");File.Copy(file,bak,false);}
  Rules.Check(bak,BaselineHash);
  string tmp=Path.Combine(folder,"Buds-"+Guid.NewGuid().ToString("N")+".tmp");
  string prev=tmp+".prev";bool created=false;
  try{
   using(var fs=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
    created=true;fs.Write(target,0,target.Length);fs.Flush(true);
   }
   Rules.Check(tmp,sha);Rules.Check(file,current);Rules.Check(bak,BaselineHash);
   File.Replace(tmp,file,prev);created=false;
   try{Rules.Check(file,sha);Rules.Check(prev,current);}
   catch{
    Rules.Check(prev,current);File.Replace(prev,file,null);Rules.Check(file,current);throw;
   }
   try{File.Delete(prev);}catch(IOException){}catch(UnauthorizedAccessException){}
  }finally{if(created&&File.Exists(tmp))File.Delete(tmp);}
 }
 public void Add(Pod p,byte[][] pics,string retained=null){
#if TEST
  Rules.Ok(Path.GetFullPath(folder).StartsWith(Path.GetFullPath("QA\\sandbox")+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase),"仅测试副本");
#else
  Rules.NeedExit();
#endif
  VerifyOrigin();Preflight(p);Rules.Ok(pics.Length==4,"请补齐四段素材。");
  foreach(var gif in pics)Picture.ValidateGif(gif);
  var next=Build(With(p));
  string dst=Dir(p),stage=Path.Combine(assets,"Buds-"+Guid.NewGuid().ToString("N")+".tmp"),old=stage+".prev";
  bool made=false,moved=false;
  try{
   Directory.CreateDirectory(stage);Rules.Real(stage);
   for(int i=0;i<4;i++)File.WriteAllBytes(Path.Combine(stage,Files[i]),pics[i]);
   File.WriteAllText(Mark(stage),Manifest(pics),Encoding.ASCII);
   Rules.Ok(Own(stage),"图片写入校验失败。");
   Rules.Check(file,current);
   Rules.Ok(retained==Retained(p),"保留素材发生变化，请重新确认后再应用。");
   if(retained!=null||pods.Any(q=>q.Id==p.Id)){
    Rules.Ok(Own(dst),"原素材已变化。");Directory.Move(dst,old);moved=true;
   }
   Directory.Move(stage,dst);made=true;
   PopupTitle.Commit(this,With(p),()=>Replace(next));
  }catch{
   if(Rules.Sha(Rules.Read(file))==current){
    if(made)ClearDir(dst);
    if(moved)Directory.Move(old,dst);
   }
   if(Directory.Exists(stage)&&Own(stage))ClearDir(stage);
   throw;
  }
  if(moved)try{ClearDir(old);}catch{}
 }
 public string Remove(string id){return RemoveMany(id==null?null:new[]{id});}
 public string RemoveMany(string[] ids){
#if TEST
  Rules.Ok(Path.GetFullPath(folder).StartsWith(Path.GetFullPath("QA\\sandbox")+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase),"仅测试副本");
#else
  Rules.NeedExit();
#endif
  VerifyOrigin();
  var removed=pods.Where(p=>ids==null||ids.Contains(p.Id)).ToList();
  Rules.Ok(ids==null||removed.Count==ids.Length,"已应用的型号有变化，请重新选择。");
  Rules.Ok(removed.Count>0,"没有可移除的条目。");
  var keep=pods.Except(removed).ToList();
  PopupTitle.Commit(this,keep,()=>Replace(Build(keep)));string warn="";
  foreach(var p in removed){
   try{if(Own(Dir(p)))ClearDir(Dir(p));else if(Directory.Exists(Dir(p)))warn+="\r\n保留了有改动的目录  "+p.Key;}
   catch{warn+="\r\n素材目录未清理  "+p.Key;}
  }
  if(keep.Count==0){Rules.Check(file,BaselineHash);Rules.Check(bak,BaselineHash);if(!StockBase)File.Delete(bak);}
  return warn;
 }
}

static class UIBack {
 internal const string Stock="F3D1F539B06F38BB6D8442B2ED1F656FA2D2BCB07022D39927A5E5AECB24A318";
 internal const string Enhanced="D212B49F59E3EE3F25460E45109B0EA9A628ECFB31EBA4700D3C9A6DBB1BC268";
 static string FileAt(string folder){return Path.Combine(folder,"PcControlCenter.dll");}
 public static bool Installed(string folder){
  string f=FileAt(folder);
  return File.Exists(f)&&Rules.Sha(Rules.Read(f))==Enhanced;
 }
 public static void Restore(string folder){
  Rules.NeedExit();
  string dll=FileAt(folder),bak=dll+".RB3-UI-original.bak";
  Rules.Check(dll,Enhanced);Rules.Check(bak,Stock);
  string tmp=Path.Combine(folder,"UIBack-"+Guid.NewGuid().ToString("N")+".tmp"),prev=tmp+".prev";
  bool created=false;
  try{
   File.Copy(bak,tmp,false);created=true;
   Rules.Check(tmp,Stock);Rules.Check(bak,Stock);Rules.Check(dll,Enhanced);
   File.Replace(tmp,dll,prev);created=false;
   Rules.Check(dll,Stock);Rules.Check(prev,Enhanced);File.Delete(prev);
   Rules.Check(bak,Stock);File.Delete(bak);
  }finally{if(created&&File.Exists(tmp))File.Delete(tmp);}
 }
}


static class Picture {
 public static int ValidateGif(byte[] b){
  Rules.Ok(b!=null&&b.Length>=14&&b.Length<=8388608&&Encoding.ASCII.GetString(b,0,3)=="GIF","请选择 8 MB 以内的有效 GIF。");
  Rules.Ok(BitConverter.ToUInt16(b,6)==150&&BitConverter.ToUInt16(b,8)==150,"动画画布必须为 150 × 150 像素。");
  using(var ms=new MemoryStream(b))using(var im=Image.FromStream(ms,false,true)){
   int n=im.GetFrameCount(FrameDimension.Time);
   Rules.Ok(n>=1&&n<=300,"GIF 帧数上限为 300。");
   for(int i=0;i<n;i++){im.SelectActiveFrame(FrameDimension.Time,i);using(var z=new Bitmap(im,150,150)){z.GetPixel(0,0);}}
   return n;
  }
 }
 public static byte[] Prepare(string path){
  byte[] src=Rules.Read(path);
  if(src.Length>=3&&Encoding.ASCII.GetString(src,0,3)=="GIF"){ValidateGif(src);return src;}
  using(var ms=new MemoryStream(src))using(var im=Image.FromStream(ms,false,true)){
   Rules.Ok(im.RawFormat.Guid==ImageFormat.Png.Guid||im.RawFormat.Guid==ImageFormat.Jpeg.Guid,"仅支持静态 PNG、JPEG 和 GIF 动画。");
   Rules.Ok(im.Width<=4096&&im.Height<=4096,"静态图片请缩小至 4096 像素以内。");
   using(var b=new Bitmap(150,150,PixelFormat.Format32bppArgb)){
    double s=150d/Math.Max(im.Width,im.Height);
    int w=Math.Max(1,(int)Math.Round(im.Width*s)),h=Math.Max(1,(int)Math.Round(im.Height*s));
    using(var g=Graphics.FromImage(b)){
     g.Clear(Color.Transparent);g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.PixelOffsetMode=PixelOffsetMode.HighQuality;
     g.DrawImage(im,(150-w)/2,(150-h)/2,w,h);
    }
    var bytes=Encode(b);ValidateGif(bytes);return bytes;
   }
  }
 }
 static byte[] Encode(Bitmap src){
  var rgb=new int[22500];var hist=new Dictionary<int,int>();
  for(int i=0;i<rgb.Length;i++){
   Color c=src.GetPixel(i%150,i/150);int q=c.A<128?-1:c.ToArgb()&0xffffff;
   rgb[i]=q;if(q<0)continue;
   if(!hist.ContainsKey(q))hist[q]=0;hist[q]++;
  }
  Rules.Ok(hist.Count>0,"图片完全透明，请更换。");
  var groups=new List<List<int>>{hist.Keys.ToList()};
  while(groups.Count<255){
   double best=-1;int idx=-1,shift=0;
   for(int i=0;i<groups.Count;i++){
    var t=groups[i];if(t.Count<=1)continue;
    double weight=Math.Sqrt(t.Sum(x=>hist[x]));
    foreach(int c in new[]{0,8,16}){
     int lo=255,hi=0;foreach(int x in t){int value=(x>>c)&255;lo=Math.Min(lo,value);hi=Math.Max(hi,value);}
     if(weight*(hi-lo)>best){best=weight*(hi-lo);idx=i;shift=c;}
    }
   }
   if(idx<0)break;
   var a=groups[idx].OrderBy(x=>(x>>shift)&255).ToList();
   int n=a.Sum(x=>hist[x]),k=0,sum=0;
   while(k<a.Count-1&&sum*2<n){sum+=hist[a[k++]];}
   groups[idx]=a.Take(k).ToList();groups.Add(a.Skip(k).ToList());
  }
  var map=new Dictionary<int,byte>();map[-1]=0;
  using(var bmp=new Bitmap(150,150,PixelFormat.Format8bppIndexed)){
   var palette=bmp.Palette;palette.Entries[0]=Color.FromArgb(0,0,0,0);
   for(int i=0;i<groups.Count;i++){
    int n=0,r=0,g=0,b=0;
    foreach(int c in groups[i]){map[c]=(byte)(i+1);int t=hist[c];n+=t;r+=t*(c>>16);g+=t*((c>>8)&255);b+=t*(c&255);}
    palette.Entries[i+1]=Color.FromArgb(r/n,g/n,b/n);
   }
   bmp.Palette=palette;
   var locked=bmp.LockBits(new Rectangle(0,0,150,150),ImageLockMode.WriteOnly,PixelFormat.Format8bppIndexed);
   try{
    var dest=new byte[150*locked.Stride];
    for(int i=0;i<rgb.Length;i++)dest[(i/150)*locked.Stride+i%150]=map[rgb[i]];
    System.Runtime.InteropServices.Marshal.Copy(dest,0,locked.Scan0,dest.Length);
   }finally{bmp.UnlockBits(locked);}
   using(var ms=new MemoryStream()){
    bmp.Save(ms,ImageFormat.Gif);byte[] bytes=ms.ToArray();
    int at=13+((bytes[10]&128)==0?0:3*(2<<(bytes[10]&7)));
    if(rgb.Contains(-1)){
     if(bytes[at]==0x2c){
      var a=new List<byte>(bytes);a.InsertRange(at,new byte[]{33,249,4,1,0,0,0,0});bytes=a.ToArray();bytes[4]=57;
     }else if(bytes[at]==33&&bytes[at+1]==249){bytes[at+3]|=1;bytes[at+6]=0;}
    }
    return bytes;
   }
  }
 }
}


class Detector : IDisposable {
 const string Log=@"MI\AIoT\Log\tws_log.txt";
 public static string LogPath {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),Log);}}
 public class Hit {
  public string id;public int pre,post,peak=-128,before=-128;
  internal int managerPost;
  internal bool ManagerOnly {get{return managerPost>0&&peak==-128;}}
 }
 readonly Dictionary<string,Hit> events=new Dictionary<string,Hit>();
 readonly DateTime start;
 readonly Stopwatch timer=Stopwatch.StartNew();
 BluetoothLEAdvertisementWatcher w;
 public volatile string error="";
 int received,invalid,ambiguous;
#if TEST
 internal string ScanStats{get{return "state="+(w==null?"off":w.Status.ToString())+" advertisements="+received+" invalid="+invalid+" error="+error;}}
#endif
 public Detector(Store s){start=DateTime.Now;}
 public double Age {get{return timer.Elapsed.TotalSeconds;}}
 static IEnumerable<string> Tail(string path){
  if(!File.Exists(path))yield break;
  using(var s=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
   if(s.Length>4194304)s.Seek(-4194304,SeekOrigin.End);
   using(var rd=new StreamReader(s,Encoding.UTF8,true)){
    string l;while((l=rd.ReadLine())!=null)yield return l;
   }
  }
 }
 public static string V2(byte[] d){
  if(d.Length<18||d[0]!=0x2d||d[1]!=0xfd||d[2]!=1||d[3]==0)return null;
  return "0201"+d[3].ToString("X2")+d[5].ToString("X2")+d[4].ToString("X2");
 }
 public static string V1(byte[] d){
  if(d.Length<6||d[0]!=143||d[1]!=3||d[2]!=d.Length-4||d[3]!=1||d[4]==0||(d[5]&192)==0)return null;
  int i=(d[5]&64)!=0?20:13;
  if(d.Length<i+6||d.Skip(i).Take(6).All(x=>x==0))return null;
  return "0101"+d[4].ToString("X2")+((d[5]>>1)&7).ToString("X2");
 }
 static byte[] ReadSection(Windows.Storage.Streams.IBuffer data,int prefix){
  using(var rd=DataReader.FromBuffer(data)){
   byte[] bytes=new byte[rd.UnconsumedBufferLength];rd.ReadBytes(bytes);
   if(prefix<0)return bytes;
   return new[]{(byte)prefix,(byte)(prefix>>8)}.Concat(bytes).ToArray();
  }
 }
 public void Note(string id,int db,double seconds){Record(events,id,db,seconds,false);}
 static void Record(Dictionary<string,Hit> table,string id,int db,double seconds,bool manager){
  if(String.IsNullOrEmpty(id)||seconds<0||seconds>=26||(!manager&&(db< -126||db>10)))return;
  lock(table){
   Hit h;if(!table.TryGetValue(id,out h)){
    if(table.Count>=128)return;
    table[id]=h=new Hit{id=id};
   }
   if(seconds<9){h.pre++;h.before=Math.Max(h.before,db);}
   else{h.post++;h.peak=Math.Max(h.peak,db);if(manager)h.managerPost++;}
  }
 }
 bool permitPassive=true;
 public void Begin(){StartWatch(BluetoothLEScanningMode.Active);}
 void StartWatch(BluetoothLEScanningMode mode){
  error="";
  try{
   var watcher=new BluetoothLEAdvertisementWatcher{ScanningMode=mode};
   w=watcher;watcher.Received+=OnPacket;watcher.Stopped+=OnStopped;
   watcher.Start();
  }catch(Exception e){error=e.GetType().Name;Dispose();}
 }
 public void CheckWatcher(){
  if(!permitPassive||error=="")return;
  permitPassive=false;
  if(error=="NotSupported"||error=="TransportNotSupported"||error=="ResourceInUse"||error=="OtherError"||error=="NotSupportedException"){
   Dispose();StartWatch(BluetoothLEScanningMode.Passive);
  }
 }
 void OnStopped(BluetoothLEAdvertisementWatcher sender,BluetoothLEAdvertisementWatcherStoppedEventArgs e){
  if(sender==w&&e.Error.ToString()!="Success")error=e.Error.ToString();
 }
 internal string Status{
  get{
   string code=error;
   switch(code){
    case "DisabledByUser":case "ConsentRequired":case "UnauthorizedAccessException":
     return "Windows 未允许本次蓝牙扫描，请检查蓝牙访问权限（"+code+"）。";
    case "DisabledByPolicy":return "系统策略已禁用蓝牙扫描。";
    case "RadioNotAvailable":return "蓝牙不可用，请检查电脑蓝牙开关。";
    case "ResourceInUse":return "蓝牙扫描资源正忙，请稍后重试。";
    case "NotSupported":case "TransportNotSupported":return "当前蓝牙适配器不支持此扫描方式。";
    default:return code;
   }
  }
 }
 void OnPacket(BluetoothLEAdvertisementWatcher sender,BluetoothLEAdvertisementReceivedEventArgs e){
  if(sender!=w)return;
  System.Threading.Interlocked.Increment(ref received);
  try{
   double sec=(e.Timestamp.LocalDateTime-start).TotalSeconds;
   var ids=new HashSet<string>();
   foreach(var part in e.Advertisement.DataSections){
    if(part.DataType!=255&&part.DataType!=22)continue;
    var d=ReadSection(part.Data,-1);
    var id=part.DataType==22?V2(d):V1(d);if(id!=null)ids.Add(id);
   }
   // The typed manufacturer view carries the company ID separately.
   foreach(var m in e.Advertisement.ManufacturerData){
    if(m.CompanyId!=0x038f)continue;
    var id=V1(ReadSection(m.Data,m.CompanyId));if(id!=null)ids.Add(id);
   }
   bool hasV2=ids.Any(x=>x.StartsWith("02"));
   foreach(var id in ids)if(!hasV2||id.StartsWith("02"))Note(id,e.RawSignalStrengthInDBm,sec);
  }catch{System.Threading.Interlocked.Increment(ref invalid);}
 }
 static readonly Regex Section=new Regex(@"ParseDataSection:\s+((?:2dfd01|8f03)[a-f0-9]{30,510})\s+.*?dbm=(-?\d+)",RegexOptions.IgnoreCase);
 static readonly Regex Pair=new Regex(@"major_id\s*=\s*\[(\d{1,3})\],\s*minor_id\s*=\s*\[(\d{1,5})\]",RegexOptions.IgnoreCase);
 static readonly Regex Added=new Regex(@"is add\s*=\s*\[1\]",RegexOptions.IgnoreCase);
 // Watcher model numbers are decimal and do not say which protocol was used.
 // Resolve only unambiguous pairs. Never infer a model from the input name.
 internal static string PairId(int major,int minor){
  if(major<1||major>255||minor<0||minor>65535)return null;
  string v2="0201"+major.ToString("X2")+minor.ToString("X4");
  string v1=minor<=7?"0101"+major.ToString("X2")+minor.ToString("X2"):null;
  bool a=v1!=null&&ModelEntry.ForId(v1)!=null,b=ModelEntry.ForId(v2)!=null;
  return a==b?null:a?v1:v2;
 }
 void ReadLog(string path,DateTime begin,Dictionary<string,Hit> raw,Dictionary<string,Hit> notifications){
  foreach(var l in Tail(path)){
   bool watcher=l.IndexOf("mipods watcher notify observers info:",StringComparison.OrdinalIgnoreCase)>=0;
   if(l.Length<23||(!watcher&&!l.Contains("ParseDataSection:")))continue;
   DateTime stamp;if(!DateTime.TryParseExact(l.Substring(0,23),"yyyy-MM-dd HH:mm:ss.fff",CultureInfo.InvariantCulture,DateTimeStyles.None,out stamp))continue;
   double sec=(stamp-begin).TotalSeconds;if(sec<0||sec>=26)continue;
   if(watcher){
    var m=Pair.Match(l);if(!m.Success||!Added.IsMatch(l))continue;
    string id=PairId(Int32.Parse(m.Groups[1].Value),Int32.Parse(m.Groups[2].Value));
    if(id==null){if(sec>=9)ambiguous++;continue;}
    Record(notifications,id,-128,sec,true);
   }else{
    var m=Section.Match(l);int db;
    if(!m.Success||!Int32.TryParse(m.Groups[2].Value,out db))continue;
    string hex=m.Groups[1].Value;if(hex.Length%2!=0)continue;
    byte[] data=new byte[hex.Length/2];
    for(int j=0;j<data.Length;j++)data[j]=Convert.ToByte(hex.Substring(2*j,2),16);
    Record(raw,data[0]==0x2d?V2(data):V1(data),db,sec,false);
   }
  }
 }
 internal List<Hit> Resolve(string path,DateTime begin){
  var raw=new Dictionary<string,Hit>();var notifications=new Dictionary<string,Hit>();
  try{ReadLog(path,begin,raw,notifications);}catch(IOException){error="无法读取管家日志";}catch(UnauthorizedAccessException){error="无权读取管家日志";}
  lock(events){
   // A single advertisement can reach Windows, ParseDataSection and the manager watcher.
   // Keep the largest per-source count rather than counting it two or three times.
   foreach(var h in raw.Values.Concat(notifications.Values)){
    Hit prior;
    if(!events.TryGetValue(h.id,out prior)){events[h.id]=h;continue;}
    prior.pre=Math.Max(prior.pre,h.pre);prior.post=Math.Max(prior.post,h.post);
    prior.managerPost=Math.Max(prior.managerPost,h.managerPost);
    prior.peak=Math.Max(prior.peak,h.peak);prior.before=Math.Max(prior.before,h.before);
   }
   var hits=events.Values.Where(h=>h.post>0&&(h.managerPost>0||
    (h.peak>=-80&&(h.post>=2||ModelEntry.ForId(h.id)!=null))||(h.post>=2&&h.peak>=-90&&ModelEntry.ForId(h.id)!=null)))
    .OrderByDescending(h=>h.pre==0).ThenByDescending(h=>h.post>=2).ThenByDescending(h=>h.peak).ToList();
   if(hits.Count==0&&error==""){
    error=ambiguous>0?"管家报告的主、子编号无法唯一对应型号，请重试。":
     events.Values.Any(h=>h.post>0)?"快连信号过弱或次数不足，请将耳机盒靠近电脑。":
     events.Count>0?"仅在合盖阶段检测到快连信号，请等绿色提示再开盖。":
     received==0?"未收到蓝牙广播，请检查蓝牙开关与权限。":
     invalid>0?"部分广播未能解析，请重新识别。":"已收到蓝牙广播，但没有可识别的耳机快连编号。";
   }
   return hits;
  }
 }
 public List<Hit> Finish(){Dispose();return Resolve(LogPath,start);}
 public void Dispose(){
  var watcher=w;w=null;
  if(watcher!=null){
   watcher.Received-=OnPacket;watcher.Stopped-=OnStopped;
   try{watcher.Stop();}catch{}
  }
 }
}
