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
[assembly:AssemblyTitle("耳机弹窗助手")]
[assembly:AssemblyVersion("1.1.0.0")]
class Pod {
 public string Id,Name;
 public string Title {get{return Name;}} public string Code {get{return Id;}}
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
  Rules.Ok(Regex.IsMatch(Name,@"\A[\p{L}\p{Nd} ._()（）·+\-]{1,44}\z")&&Regex.IsMatch(Name,@"[\p{L}\p{Nd}]"),"请填写 1～44 个字的耳机名称，使用文字、数字、空格或常用连接符。");
 }
 public Dict Row(){
  string path="Assets/earphone/"+Key+"/";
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
class Store {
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
  Rules.Ok(Rules.Sha(bytes)==BaseHash,"无法识别该备份中的基础组件。");
  var s=new Store();s.baseline=bytes;
  var a=Config(bytes);s.BasePod=ReadBasePod(a);
  foreach(var k in new[]{"v1","v2"})foreach(Dict row in (object[])a[k])s.original.Add((string)row["device_id"]);
  return s;
 }
 private Store(){}
 public Store(string path){
  folder=path;file=Path.Combine(path,"libMiPods.dll");bak=file+".BudsStudio-Test03.bak";assets=Path.Combine(path,"Assets","earphone");
  Rules.Real(assets);
  var live=Rules.Read(file);current=Rules.Sha(live);
  if(File.Exists(bak)){baseline=Rules.Read(bak);Rules.Ok(Rules.Sha(baseline)==BaseHash,"备份与适配的快连组件不匹配，已停止。");}
  else {Rules.Ok(current==BaseHash,"快连组件与适配版本不匹配，请检查安装版本。");baseline=live;}
  var a=Config(baseline);BasePod=ReadBasePod(a);var b=Config(live);
  foreach(var k in new[]{"v1","v2"}){
   object[] aa=(object[])a[k],bb=(object[])b[k];
   foreach(Dict row in aa)original.Add((string)row["device_id"]);
   foreach(Dict row in bb.Skip(aa.Length))pods.Add(new Pod((string)row["device_id"],(string)row["device_name"]));
  }
  Rules.Ok(Rules.Sha(Build(pods))==current,"当前组件与工具生成的内容不一致，可能已更新。已停止写入。");
 }
 public bool Taken(Pod device){
  for(int i=0;i<Count;i++){int k=Map+i*12;if(baseline[k]==device.Major&&BitConverter.ToUInt16(baseline,k+2)==device.Minor)return true;}
  return original.Contains(device.Id);
 }
 public byte[] Build(IEnumerable<Pod> list){
  var all=list.OrderBy(x=>x.Id,StringComparer.Ordinal).ToList();
  Rules.Ok(all.Count<=Max,"最多扩展 16 个型号。");
  byte[] output=(byte[])baseline.Clone();
  if(all.Count==0)return output;
  var config=Config(baseline);
  var pairs=new HashSet<int>();int index=Count;
  foreach(Pod p in all){
   Rules.Ok(!Taken(p)&&pairs.Add(p.Major*65536+p.Minor),"此型号或主、子编号已存在，请勿覆盖。");
   int k=Map+12*index++;
   Array.Clear(output,k,12);
   output[k]=(byte)p.Major;output[k+2]=(byte)(p.Minor&255);output[k+3]=(byte)(p.Minor>>8);
   output[k+4]=(byte)(p.V==2?25:5);output[k+8]=(byte)p.V;
   string v="v"+p.V;
   config[v]=((object[])config[v]).Concat(new object[]{p.Row()}).ToArray();
  }
  int old=BitConverter.ToInt32(baseline,EndDisplacement);
  Rules.Ok(EndDisplacement+4+old==Map+Count*12,"型号表位置不匹配。");
  System.Buffer.BlockCopy(BitConverter.GetBytes(old+all.Count*12),0,output,EndDisplacement,4);
  var txt=Encoding.UTF8.GetBytes(js.Serialize(config));
  Rules.Ok(txt.Length<=Size-3,"名称或资源表超出当前版本空间。");
  for(int i=Offset+3;i<Offset+Size;i++)output[i]=32;
  System.Buffer.BlockCopy(txt,0,output,Offset+3,txt.Length);
  var check=Config(output);
  Rules.Ok(((object[])check["v1"]).Length+((object[])check["v2"]).Length==index,"资源表校验失败。");
  return output;
 }
 public string Dir(Pod p){return Path.Combine(assets,p.Key);}
 public string Preflight(Pod p){
  Rules.Ok(!Taken(p),"此编号在基础型号表中已存在，不能覆盖。");
  Rules.Ok(!pods.Any(q=>q.Id==p.Id),"此型号已添加。如需更换图片，请先在下方移除此项。");
  Rules.Ok(!Directory.Exists(Dir(p))&&!File.Exists(Dir(p)),"素材目录已经存在，为保护原文件已停止。");
  return Rules.Sha(Build(pods.Concat(new[]{p})));
 }
 static string Mark(string d){return Path.Combine(d,"BudsStudio.sha256");}
 internal static bool Own(string dir){
  if(!Directory.Exists(dir))return false;
  Rules.Real(dir);
  if(!File.Exists(Mark(dir))||Directory.GetFileSystemEntries(dir).Length!=5)return false;
  string sha=Encoding.ASCII.GetString(Rules.Read(Mark(dir)));
  return sha.Length==64 && Files.All(x=>File.Exists(Path.Combine(dir,x))&&Rules.Sha(Rules.Read(Path.Combine(dir,x)))==sha);
 }
 static void ClearDir(string dir){
  if(!Own(dir))return;
  foreach(string file in Files)File.Delete(Path.Combine(dir,file));
  File.Delete(Mark(dir));Directory.Delete(dir,false);
 }
 void Replace(byte[] target){
  string sha=Rules.Sha(target);
  Rules.Check(file,current);
  if(!File.Exists(bak)){Rules.Ok(current==BaseHash,"缺少基准文件。");File.Copy(file,bak,false);}
  Rules.Check(bak,BaseHash);
  string tmp=Path.Combine(folder,"Buds-"+Guid.NewGuid().ToString("N")+".tmp");
  string prev=tmp+".prev";bool created=false;
  try{
   using(var fs=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
    created=true;fs.Write(target,0,target.Length);fs.Flush(true);
   }
   Rules.Check(tmp,sha);Rules.Check(file,current);Rules.Check(bak,BaseHash);
   File.Replace(tmp,file,prev);created=false;
   Rules.Check(file,sha);Rules.Check(prev,current);File.Delete(prev);
  }finally{if(created&&File.Exists(tmp))File.Delete(tmp);}
 }
 public void Add(Pod p,byte[] gif){
  Rules.NeedExit();
  Preflight(p);Picture.ValidateGif(gif);
  var next=Build(pods.Concat(new[]{p}));
  string dst=Dir(p),stage=Path.Combine(assets,"Buds-"+Guid.NewGuid().ToString("N")+".tmp");
  bool made=false;
  try{
   Directory.CreateDirectory(stage);Rules.Real(stage);
   foreach(var name in Files)File.WriteAllBytes(Path.Combine(stage,name),gif);
   File.WriteAllText(Mark(stage),Rules.Sha(gif),Encoding.ASCII);
   Rules.Ok(Own(stage),"图片写入校验失败。");
   Directory.Move(stage,dst);made=true;
   Replace(next);
  }catch{
   if(made&&Rules.Sha(Rules.Read(file))==current)ClearDir(dst);
   if(Directory.Exists(stage)&&Own(stage))ClearDir(stage);
   throw;
  }
 }
 public string Remove(string id){
  Rules.NeedExit();
  var removed=pods.Where(p=>id==null||p.Id==id).ToList();
  Rules.Ok(removed.Count>0,"没有可移除的条目。");
  var keep=pods.Except(removed).ToList();
  Replace(Build(keep));string warn="";
  foreach(var p in removed){
   try{if(Own(Dir(p)))ClearDir(Dir(p));else if(Directory.Exists(Dir(p)))warn+="\r\n保留了有改动的目录  "+p.Key;}
   catch{warn+="\r\n素材目录未清理  "+p.Key;}
  }
  if(keep.Count==0){Rules.Check(file,BaseHash);Rules.Check(bak,BaseHash);File.Delete(bak);}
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
  public override string ToString(){return id+"    "+(pre==0?"开盖后出现":"合盖也可见")+"    "+post+" 次    "+peak+" dBm";}
 }
 Dictionary<string,Hit> events=new Dictionary<string,Hit>();
 DateTime start;BluetoothLEAdvertisementWatcher w;Store store;public string error="";
 static IEnumerable<string> Tail(string path){
  if(!File.Exists(path))yield break;
  using(var s=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
   if(s.Length>4194304)s.Seek(-4194304,SeekOrigin.End);
   using(var rd=new StreamReader(s,Encoding.UTF8,true)){
    string l;while((l=rd.ReadLine())!=null)yield return l;
   }
  }
 }
 public static string FromCloud(string name,string log){
  if(name.Length<2)return "";
  try{
   bool seen=false;var choices=new HashSet<string>();
   foreach(string l in Tail(log)){
    if(seen){
     var m=Regex.Match(l,@"first:deviceId\s+second:(0201[0-9a-fA-F]{6})(?:\s|$)");
     if(m.Success)choices.Add(m.Groups[1].Value.ToUpperInvariant());
    }
    seen=l.IndexOf("name:"+name+" accountkey:",StringComparison.OrdinalIgnoreCase)>=0;
   }
   if(choices.Count==1)return choices.First();
  }catch{}
  return "";
 }
 public static string V2(byte[] d){
  if(d.Length<18||d[0]!=0x2d||d[1]!=0xfd||d[2]!=1||d[3]==0)return null;
  return "0201"+d[3].ToString("X2")+d[5].ToString("X2")+d[4].ToString("X2");
 }
 public static string V1(byte[] d){
  if(d.Length<26||d[0]!=143||d[1]!=3||d[2]!=d.Length-4||d[3]!=1||d[4]==0||(d[5]&192)==0)return null;
  int i=(d[5]&64)!=0?20:13;
  if(d.Skip(i).Take(6).All(x=>x==0))return null;
  return "0101"+d[4].ToString("X2")+((d[5]>>1)&7).ToString("X2");
 }
 public void Note(string id,int db,double seconds){
  if(String.IsNullOrEmpty(id)||seconds<0||seconds>=26||db<-126||db>10)return;
  lock(events){
   Hit h;if(!events.TryGetValue(id,out h)){
    if(events.Count>=128)return;
    events[id]=h=new Hit{id=id};
   }
   if(seconds<9){h.pre++;h.before=Math.Max(h.before,db);}else{h.post++;h.peak=Math.Max(h.peak,db);}
  }
 }
 public Detector(Store s){store=s;start=DateTime.Now;}
 public double Age {get{return (DateTime.Now-start).TotalSeconds;}}
 public void Begin(){
  try{
   w=new BluetoothLEAdvertisementWatcher{ScanningMode=BluetoothLEScanningMode.Passive};
   w.Received+=(sender,e)=>{
    try{
     double sec=(e.Timestamp.LocalDateTime-start).TotalSeconds;
     var detected=new List<string>();
     foreach(var part in e.Advertisement.DataSections){
      if(part.DataType!=255&&part.DataType!=22)continue;
      using(var rd=DataReader.FromBuffer(part.Data)){
       byte[] d=new byte[rd.UnconsumedBufferLength];rd.ReadBytes(d);
       string id=part.DataType==22?V2(d):V1(d);if(id!=null)detected.Add(id);
      }
     }
     bool hasV2=detected.Any(x=>x.StartsWith("02"));
     foreach(var id in detected.Distinct())if(!hasV2||id.StartsWith("02"))Note(id,e.RawSignalStrengthInDBm,sec);
    }catch{}
   };
   w.Stopped+=(sender,e)=>{if(e.Error.ToString()!="Success")error=e.Error.ToString();};
   w.Start();
  }catch(Exception e){error=e.GetType().Name;}
 }
 public void ParseLog(string path,DateTime begin){
  foreach(var l in Tail(path)){
   if(l.Length<23||!l.Contains("ParseDataSection:"))continue;
   DateTime stamp;if(!DateTime.TryParseExact(l.Substring(0,23),"yyyy-MM-dd HH:mm:ss.fff",CultureInfo.InvariantCulture,DateTimeStyles.None,out stamp))continue;
   double sec=(stamp-begin).TotalSeconds;if(sec<0||sec>=26)continue;
   var m=Regex.Match(l,@"ParseDataSection:\s+2dfd01([a-f0-9]{2})([a-f0-9]{2})([a-f0-9]{2})[a-f0-9]{24,}\s+.*?dbm=(-?\d+)",RegexOptions.IgnoreCase);
   if(!m.Success||m.Groups[1].Value=="00")continue;
   Note(("0201"+m.Groups[1].Value+m.Groups[3].Value+m.Groups[2].Value).ToUpperInvariant(),Int32.Parse(m.Groups[4].Value),sec);
  }
 }
 public List<Hit> Finish(){
  Dispose();
  lock(events){
   if(!events.Values.Any(x=>x.post>0&&x.id.StartsWith("02"))){
    try{ParseLog(LogPath,start);}catch{error="无法读取管家日志";}
   }
   return events.Values.Where(h=>h.post>=2&&h.peak>=-80&&(store==null||(!store.Taken(new Pod(h.id,"候选"))&&!store.pods.Any(d=>d.Id==h.id))))
    .OrderByDescending(h=>h.pre==0).ThenByDescending(h=>h.peak).ToList();
  }
 }
 public void Dispose(){if(w!=null){try{w.Stop();}catch{}w=null;}}
}





