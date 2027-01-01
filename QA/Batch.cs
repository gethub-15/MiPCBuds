using System;
using System.IO;
using System.Linq;
using System.Threading;
class Batch {
 [STAThread]static int Main(string[] args){
  var root=Path.GetFullPath(@"快连资源整理\小米耳机弹窗资源库");
  var files=Directory.GetFiles(root,"*.zip",SearchOption.AllDirectories).OrderBy(x=>x.Contains("01010605")?0:x.Contains("01013E07")?1:2);
  int ok=0,total=0;
  foreach(var f in files){
   try{
    var gifs=Animation.ConvertZip(File.ReadAllBytes(f),CancellationToken.None,s=>{});
    Console.WriteLine(Path.GetFileName(f)+" "+String.Join(" ",gifs.Select(x=>Picture.ValidateGif(x).ToString())));
    if(ok==0)for(int i=0;i<4;i++)File.WriteAllBytes(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,Snapshot.Pictures[i]),gifs[i]);
    ok++;
   }catch(Exception e){Console.WriteLine("ERROR "+f+" "+e);if(ok==0&&total>=2)break;}
   total++;
  }
  Console.WriteLine("Done "+ok+"/"+total);return ok==152&&total==152?0:1;
 }
}