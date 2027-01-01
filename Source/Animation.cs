using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Media.Imaging;
using System.Windows.Media;
using System.Collections.Generic;

static class Animation {
 internal const int Limit=24*1024*1024;
 static readonly string[] phases={"find","reset","connecting","connected"};
 static readonly int[] prefix={1,4,2,3};
 internal static byte[][] ConvertZip(byte[] archive,CancellationToken token,Action<string> progress){
  Rules.Ok(archive.Length<=Limit,"ZIP 超过 24 MB。");
  using(var z=new ZipArchive(new MemoryStream(archive,false),ZipArchiveMode.Read)){
   Rules.Ok(z.Entries.Count<=1400&&z.Entries.Sum(x=>x.Length)<=96L*1024*1024,"压缩包展开后超限。");
   if(Snapshot.Pictures.All(name=>z.Entries.Count(x=>x.Name==name)==1)){
    var pics=Snapshot.Pictures.Select(name=>Profile.ReadEntry(z.Entries.Single(x=>x.Name==name),Profile.Limit)).ToArray();
    foreach(var gif in pics)Picture.ValidateGif(gif);
    return pics;
   }
   var xml=z.GetEntry("resource_record.xml");
   Rules.Ok(xml!=null,"请选择小米快连原包，或包含四个标准 GIF 文件的 ZIP。");
   var meta=Encoding.UTF8.GetString(Profile.ReadEntry(xml,131072));
   var groups=z.Entries.Where(e=>Regex.IsMatch(e.Name,@"^fc_[a-f0-9]{8,10}_[1234]\d{3}\.(webp|png)$",RegexOptions.IgnoreCase))
     .GroupBy(e=>e.Name=="fc_01013900_4900.webp"&&meta.Contains("<deviceId>01013E07</deviceId>")?"01013E07":e.Name.Split('_')[1],StringComparer.OrdinalIgnoreCase).ToList();
   Rules.Ok(groups.Count==1,"请一次导入一个型号的四段原帧。");
   var result=new byte[4][];
   for(int j=0;j<4;j++){
    var list=groups[0].Where(e=>e.Name.Split('_')[2][0]-'0'==prefix[j]).OrderBy(e=>e.Name,StringComparer.OrdinalIgnoreCase).ToList();
    Rules.Ok(list.Count>0&&list.Count<=300&&list.Select(e=>e.Name.Split('_')[2].Substring(0,4)).Distinct().Count()==list.Count,"原帧缺失、重复或超过 300 帧。");
    var interval=Regex.Match(meta,"<interval_"+phases[j]+@">\s*(\d{1,5})\s*<");
    int ms=interval.Success?Math.Max(20,Math.Min(5000,int.Parse(interval.Groups[1].Value))):40;
    using(var stream=new MemoryStream()){
     for(int i=0;i<list.Count;i++){
      token.ThrowIfCancellationRequested();
      if(i%12==0)progress("合成"+Studio.stateNames[j]+"  "+(i+1)+" / "+list.Count);
      int delay=((i+1)*ms+5)/10-(i*ms+5)/10;
      Append(stream,EncodeFrame(Profile.ReadEntry(list[i],4194304)),delay);
      Rules.Ok(stream.Length<Profile.Limit,"合成后单段超出 8 MB，请缩短动画。");
     }
     stream.WriteByte(59);result[j]=stream.ToArray();Picture.ValidateGif(result[j]);
    }
   }
   return result;
  }
 }
 // Each frame uses a local palette. Reserve index 0 for the transparent canvas.
 internal static byte[] EncodeFrame(byte[] bytes){
  var pixels=FrameReader.Pixels(bytes);
  // Split populated colour bins along the widest axis, weighted by frequency.
  var bins=new Dictionary<int,Bin>();
  var grid=new Bin[32768];
  for(int i=0;i<pixels.Length;i+=4){
   if(pixels[i+3]<128)continue;
   int key=Key(pixels,i);var b=grid[key];
   if(b==null)grid[key]=bins[key]=b=new Bin();
   b.n++;b.c[0]+=pixels[i];b.c[1]+=pixels[i+1];b.c[2]+=pixels[i+2];
  }
  using(var bmp=new Bitmap(150,150,System.Drawing.Imaging.PixelFormat.Format8bppIndexed)){
   var pal=bmp.Palette;pal.Entries[0]=System.Drawing.Color.Transparent;
   if(bins.Count>0){
    var sets=new List<Group>{new Group(bins.Values.ToList())};
    while(sets.Count<255){
     Group best=null;
     foreach(var group in sets)if(group.score>0&&(best==null||group.score>best.score))best=group;
     if(best==null)break;
     int k=best.axis;best.items.Sort((a,b)=>(a.c[k]/a.n).CompareTo(b.c[k]/b.n));
     int mid=0,sum=0;
     while(mid<best.items.Count-1&&sum*2<best.weight)sum+=best.items[mid++].n;
     sets.Remove(best);sets.Add(new Group(best.items.GetRange(0,mid)));sets.Add(new Group(best.items.GetRange(mid,best.items.Count-mid)));
    }
    int idx=0;
    foreach(var g in sets){
     idx++;int red=0,green=0,blue=0;
     foreach(var b in g.items){b.index=(byte)idx;blue+=b.c[0];green+=b.c[1];red+=b.c[2];}
     pal.Entries[idx]=System.Drawing.Color.FromArgb(red/g.weight,green/g.weight,blue/g.weight);
    }
   }
   bmp.Palette=pal;
   var l=bmp.LockBits(new Rectangle(0,0,150,150),ImageLockMode.WriteOnly,System.Drawing.Imaging.PixelFormat.Format8bppIndexed);
   try{
    var dst=new byte[l.Stride*150];
    for(int i=0;i<22500;i++)if(pixels[i*4+3]>=128)dst[(i/150)*l.Stride+i%150]=grid[Key(pixels,i*4)].index;
    Marshal.Copy(dst,0,l.Scan0,dst.Length);
   }finally{bmp.UnlockBits(l);}
   using(var output=new MemoryStream()){bmp.Save(output,ImageFormat.Gif);return output.ToArray();}
  }
 }
 static int Key(byte[] b,int i){return (b[i]>>3)|((b[i+1]>>3)<<5)|((b[i+2]>>3)<<10);}
 class Bin {internal int n;internal int[] c=new int[3];internal byte index;}
 class Group{
  internal int weight,axis;internal double score;internal List<Bin> items;
  internal Group(List<Bin> list){
   items=list;foreach(var b in list)weight+=b.n;
   if(list.Count==1)return;
   for(int i=0;i<3;i++){
    int lo=255,hi=0;foreach(var b in list){int x=b.c[i]/b.n;lo=Math.Min(lo,x);hi=Math.Max(hi,x);}
    double value=(hi-lo)*Math.Sqrt(weight);
    if(value>score){axis=i;score=value;}
   }
  }
 }
 internal static void Append(Stream output,byte[] gif,int delay){
  int len=3*(2<<(gif[10]&7)),pos=13+len;
  if(output.Position==0){
   gif[4]=57;gif[11]=0;output.Write(gif,0,pos);
   var loop=Encoding.ASCII.GetBytes("!\u00ff\u000bNETSCAPE2.0\u0003\u0001\0\0\0");loop[1]=255;output.Write(loop,0,loop.Length);
  }
  if(gif[pos]==33&&gif[pos+1]==249)pos+=8;
  Rules.Ok(gif[pos]==44&&(gif[10]&128)!=0&&(gif[pos+9]&128)==0&&gif.Last()==59,"GIF 编码器不兼容。");
  output.Write(new byte[]{33,249,4,9,(byte)delay,(byte)(delay>>8),0,0},0,8);
  output.Write(gif,pos,9);output.WriteByte((byte)(128|(gif[10]&7)|(gif[pos+9]&64)));
  output.Write(gif,13,len);output.Write(gif,pos+10,gif.Length-pos-11);
 }
}
