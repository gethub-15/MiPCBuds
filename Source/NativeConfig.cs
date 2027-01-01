using System;
using System.Text;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using Dict=System.Collections.Generic.Dictionary<string,object>;

partial class Store {
 internal bool StockBase{get{return BaselineHash==Health.Original;}}
 internal string BaselineHash{get{return Rules.Sha(baseline);}}
 int BaseCount{get{return StockBase?101:Count;}}
 internal void VerifyOrigin(){
  if(!StockBase)return;
  string originalFile=current==Health.Original?file:bak;
  Rules.Check(originalFile,Health.Original);
  Rules.Ok(Trust.Verify(originalFile)==0,"原厂签名校验失败，已停止写入。");
  if(File.Exists(bak))Rules.Check(bak,Health.Original);
 }
 // Layout from the known v1.1 adapter, excluding its extra 0605 entry.
 // Existing manager models only require configuration changes.
 static readonly byte[] StockTable={
  1,0,0,0,1,0,0,0,2,0,0,0,7,0,0,0,1,0,0,0,2,0,0,0,16,0,4,0,2,0,0,0,1,0,0,0,
  6,0,7,0,2,0,0,0,1,0,0,0,7,0,3,0,2,0,0,0,1,0,0,0,7,0,4,0,2,0,0,0,1,0,0,0,
  9,0,1,0,3,0,0,0,1,0,0,0,9,0,2,0,3,0,0,0,1,0,0,0,9,0,3,0,3,0,0,0,1,0,0,0,
  9,0,4,0,3,0,0,0,1,0,0,0,4,0,2,0,4,0,0,0,1,0,0,0,6,0,0,0,4,0,0,0,1,0,0,0,
  6,0,1,0,4,0,0,0,1,0,0,0,6,0,2,0,4,0,0,0,1,0,0,0,6,0,3,0,4,0,0,0,1,0,0,0,
  17,0,4,0,6,0,0,0,1,0,0,0,17,0,5,0,6,0,0,0,1,0,0,0,17,0,6,0,6,0,0,0,1,0,0,0,
  17,0,7,0,6,0,0,0,1,0,0,0,19,0,6,0,6,0,0,0,1,0,0,0,16,0,1,0,7,0,0,0,1,0,0,0,
  16,0,2,0,7,0,0,0,1,0,0,0,16,0,3,0,7,0,0,0,1,0,0,0,16,0,7,0,7,0,0,0,1,0,0,0,
  17,0,2,0,7,0,0,0,1,0,0,0,16,0,5,0,8,0,0,0,1,0,0,0,16,0,6,0,8,0,0,0,1,0,0,0,
  18,0,0,0,8,0,0,0,1,0,0,0,18,0,1,0,8,0,0,0,1,0,0,0,18,0,2,0,8,0,0,0,1,0,0,0,
  18,0,3,0,8,0,0,0,1,0,0,0,20,0,7,0,8,0,0,0,1,0,0,0,19,0,7,0,9,0,0,0,1,0,0,0,
  18,0,4,0,10,0,0,0,1,0,0,0,18,0,5,0,10,0,0,0,1,0,0,0,18,0,6,0,10,0,0,0,1,0,0,0,
  18,0,7,0,10,0,0,0,1,0,0,0,19,0,5,0,10,0,0,0,1,0,0,0,1,0,2,0,11,0,0,0,2,0,0,0,
  1,0,3,0,11,0,0,0,2,0,0,0,1,0,4,0,11,0,0,0,2,0,0,0,1,0,14,0,11,0,0,0,2,0,0,0,
  1,0,5,0,12,0,0,0,2,0,0,0,1,0,6,0,12,0,0,0,2,0,0,0,1,0,7,0,12,0,0,0,2,0,0,0,
  1,0,11,0,12,0,0,0,2,0,0,0,1,0,21,0,13,0,0,0,2,0,0,0,1,0,22,0,13,0,0,0,2,0,0,0,
  1,0,23,0,13,0,0,0,2,0,0,0,1,0,24,0,13,0,0,0,2,0,0,0,1,0,31,0,14,0,0,0,2,0,0,0,
  2,0,32,0,14,0,0,0,2,0,0,0,2,0,33,0,14,0,0,0,2,0,0,0,2,0,34,0,14,0,0,0,2,0,0,0,
  1,0,25,0,15,0,0,0,2,0,0,0,1,0,26,0,15,0,0,0,2,0,0,0,2,0,39,0,16,0,0,0,2,0,0,0,
  2,0,40,0,16,0,0,0,2,0,0,0,2,0,41,0,16,0,0,0,2,0,0,0,3,0,49,0,17,0,0,0,2,0,0,0,
  3,0,50,0,17,0,0,0,2,0,0,0,3,0,51,0,17,0,0,0,2,0,0,0,3,0,58,0,18,0,0,0,2,0,0,0,
  3,0,52,0,19,0,0,0,2,0,0,0,3,0,53,0,19,0,0,0,2,0,0,0,3,0,54,0,19,0,0,0,2,0,0,0,
  4,0,86,0,19,0,0,0,2,0,0,0,3,0,71,0,20,0,0,0,2,0,0,0,3,0,72,0,20,0,0,0,2,0,0,0,
  3,0,73,0,20,0,0,0,2,0,0,0,4,0,94,0,20,0,0,0,2,0,0,0,4,0,87,0,21,0,0,0,2,0,0,0,
  3,0,61,0,22,0,0,0,2,0,0,0,3,0,62,0,22,0,0,0,2,0,0,0,3,0,63,0,22,0,0,0,2,0,0,0,
  1,0,37,0,23,0,0,0,2,0,0,0,1,0,38,0,23,0,0,0,2,0,0,0,1,0,39,0,23,0,0,0,2,0,0,0,
  3,0,77,0,24,0,0,0,2,0,0,0,4,0,84,0,24,0,0,0,2,0,0,0,4,0,85,0,24,0,0,0,2,0,0,0,
  1,0,40,0,25,0,0,0,2,0,0,0,1,0,41,0,25,0,0,0,2,0,0,0,1,0,42,0,25,0,0,0,2,0,0,0,
  1,0,86,0,26,0,0,0,2,0,0,0,1,0,80,0,26,0,0,0,2,0,0,0,1,0,81,0,26,0,0,0,2,0,0,0,
  1,0,82,0,26,0,0,0,2,0,0,0,1,0,87,0,27,0,0,0,2,0,0,0,1,0,88,0,27,0,0,0,2,0,0,0,
  1,0,89,0,27,0,0,0,2,0,0,0,1,0,65,0,28,0,0,0,2,0,0,0,1,0,66,0,28,0,0,0,2,0,0,0,
  1,0,67,0,28,0,0,0,2,0,0,0,1,0,68,0,29,0,0,0,2,0,0,0,1,0,98,0,30,0,0,0,2,0,0,0,
  1,0,99,0,30,0,0,0,2,0,0,0,1,0,100,0,30,0,0,0,2,0,0,0,1,0,72,0,31,0,0,0,2,0,0,0,
  1,0,73,0,31,0,0,0,2,0,0,0,1,0,75,0,31,0,0,0,2,0,0,0
 };
 static void PrepareTable(byte[] output,bool legacy){
  Rules.Ok(Rules.Sha(output)==Health.Original&&StockTable.Length==101*12,"管家版本不符合适配表。");
  Buffer.BlockCopy(StockTable,0,output,Map,StockTable.Length);
  byte[] tableStart={233,217,16,0,0,0,1,65,186};
  byte[] tableEnd={72,141,13,76,21,14,0,72,141,149,224,3,0,0,72,141,5,22,239,255,255,72,137,133,224,3,0,0,72,141,5,208,243,255,255,72,137,133,232,3};
  Buffer.BlockCopy(tableStart,0,output,21031,tableStart.Length);
  Buffer.BlockCopy(tableEnd,0,output,25349,tableEnd.Length);
  if(legacy){
   // Retain the existing v1 advertisement selector for the legacy radio format.
   byte[] v1={65,129,63,22,1,6,27,117,6,72,59,69,0,116,27,65,246,71,3,64,117,20,65,246,71,3,128,116,17,72,139,131,144,1,0,0,144,144,144,144,144,144};
   Buffer.BlockCopy(v1,0,output,461819,v1.Length);
  }
 }
 const int OptionsStart=1025512,OptionsLength=7134;
 internal static object[] Options(byte[] image){
  return (object[])js.DeserializeObject(Encoding.UTF8.GetString(image,OptionsStart,OptionsLength));
 }
 static void SetNativeOptions(byte[] image,Dict config,List<Pod> selected){
  // These switches are shared per firmware family. Do not change the
  // behaviour of unselected IDs sharing a family.
  var ids=new HashSet<string>(selected.Select(p=>RecordId(p.Id)));
  var rows=new[]{"v1","v2"}.SelectMany(k=>((object[])config[k]).Cast<Dict>()).ToList();
  var families=new HashSet<string>(rows.GroupBy(r=>(string)r["pod_code"])
    .Where(g=>g.All(r=>ids.Contains((string)r["device_id"]))).Select(g=>g.Key));
  var options=Options(image);bool changed=false;
  foreach(Dict opt in options){
   if(!families.Contains((string)opt["pod_code"]))continue;
   if(!Object.Equals(opt["paired_flow"],true)||!Object.Equals(opt["show_battery"],true)){
    opt["paired_flow"]=true;opt["show_battery"]=true;changed=true;
   }
   if(Object.Equals(opt["pod_code"],"K76s")&&ids.Contains("01010605")){
    opt["enable_anti"]=false;opt["enable_transparent"]=false;changed=true;
   }
  }
  if(!changed)return;
  var bytes=Encoding.UTF8.GetBytes(js.Serialize(options));
  Rules.Ok(bytes.Length<=OptionsLength,"管家耳机功能配置空间不足。");
  for(int j=0;j<OptionsLength;j++)image[OptionsStart+j]=32;
  Buffer.BlockCopy(bytes,0,image,OptionsStart,bytes.Length);
  Rules.Ok(Options(image).Length==options.Length,"管家功能配置校验失败。");
 }
}
