using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

internal partial class Studio {
 bool isFactory;
 string pendingZip,expectedContents,expectedLocal;
 void InitSnapshots(){

  Bind("BaseAction",()=>{if(isFactory)ImportProfile();else ExportProfile();});
  Bind("SaveBackup",SaveSnapshot);
  InitDeviceViews();
  Bind("ApplyBackup",()=>{
   if(viewOnly)return;
   if(pendingProfile!=null){
    var profile=pendingProfile;
    try{ShowPage("");LoadProfile(profile);}
    catch(Exception e){Notice("未能导入耳机信息",e.Message);}
   }else if(pendingZip!=null)ApplySnapshot();
  });
  Bind("CancelBackup",LeaveFlow);
 }
 void UpdateBaseRow(){
  bool legacy=store!=null&&store.BasePod!=null;
  Visible("BaseRow",legacy);Visible("BaseDetails",legacy);
  if(legacy){
   Label("BaseTitle").Text=store.BasePod.Name;
   Label("BaseHint").Text=store.pods.Exists(p=>p.Id==store.BasePod.Id)?"基础适配原图  ·  移除自定义配置可恢复":"基础适配  ·  "+store.BasePod.Id;
   Btn("BaseAction").Content="完整备份";
  }
  Visible("Collection",!legacy||pods.Items.Count!=0);
 }
 void ShowExportOptions(bool any){
  Health local=detected==Manager.Target?new Health(folder):null;
  Btn("SaveBackup").IsEnabled=local!=null&&local.ready;
  Label("FullSummary").Text=local==null?"请先检查管家版本。":local.stock?"当前为原厂状态，没有已安装的适配可备份。":
   !local.ready?local.state:local.data!=null?local.data.pods.Count+" 个自定义型号"+(local.changes.Count>1?"  +  控制中心":""):"控制中心适配";
  if(local!=null&&local.ready&&local.camera)Label("FullSummary").Text+="  ·  已隐藏摄像头状态弹窗";
  Label("ShareNote").Text=any?"选择要导出的耳机，可按需附带图片。":"先在主页确认耳机编号，或选择已添加的型号。";
  Visible("SingleControls",any);
 }
 string SaveLocal(Health snapshot){
  var dialog=new SaveFileDialog{Title="保存完整适配备份",FileName="MiPCBuds-Local-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".zip",DefaultExt=".zip",Filter="本机完整备份|*.zip",OverwritePrompt=true};
  if(Modal(()=>dialog.ShowDialog(win))!=true)return null;
  Rules.Ok(!File.Exists(dialog.FileName),"请使用新文件名，以免覆盖原有备份。");
  Manager.RequireVersion();
  var current=new Health(folder);
  Rules.Ok(current.ready&&current.identity==snapshot.identity,"待备份的组件已变化，请重新导出。");
  string result=current.Backup(dialog.FileName);
  var verified=new SnapshotPlan(folder,Snapshot.Open(result));
  Rules.Ok(verified.Identical,"备份与本机状态不符，已中止后续操作。");
  return result;
 }
 void SaveSnapshot(){
  try{
   Manager.RequireVersion();
   var current=new Health(folder);Rules.Ok(current.ready,current.state);
   string location=SaveLocal(current);if(location==null)return;
   Notice("完整备份已保存并校验","本次只导出文件，当前配置保持不变。\n\n"+location+
    "\n\n需要切回时，在同版管家上点“导入配置”，选择此 ZIP，无需解压。请勿向他人分发包含 DLL 的本机备份。");
  }catch(Exception e){Notice("未完成备份",e.Message);}
 }
 internal void PreviewSnapshot(string file){
  Manager.RequireVersion();
  var archive=Snapshot.Open(file);
  var plan=new SnapshotPlan(folder,archive);
  pendingZip=file;expectedContents=archive.digest;expectedLocal=plan.Fingerprint;
  ShowArchive(archive,plan,file);
 }
 void ApplySnapshot(){
  string saved=null;
  try{
   Manager.RequireVersion();
   var archive=Snapshot.Open(pendingZip);
   Rules.Ok(archive.digest==expectedContents,"文件在预览后发生变化，请重新选择。");
   var plan=new SnapshotPlan(folder,archive);
   Rules.Ok(plan.Fingerprint==expectedLocal,"本机状态已改变，请重新选择备份。");
   if(plan.NeedsBackup){
    saved=SaveLocal(plan.before);
    if(saved==null)return;
   }
   if(!Confirm((saved==null?"":"当前适配已保存到\n"+saved+"\n\n")+archive.Description()+
     "\n\n仅导入可信来源的配置。未收录的扩展将停用，修改过的组件无法通过原厂签名验证。","确认导入完整配置","确认导入")){
    if(saved!=null)Notice("已备份，未切换",saved);return;
   }
   if(!PrepareWrite()){if(saved!=null)Notice("已备份，未切换",saved);return;}
   plan.Apply(saved);
   draftPod=null;Reload(false);
   ShowPage("");Inform("完整配置已导入",archive.Description()+"\n\n原厂备份已保留。请重新启动小米电脑管家。"+
    (archive.component==null?"":"将耳机放回盒内，合盖 20 秒后开盖测试。")+(saved==null?"":"\n\n切换前的配置\n"+saved));
  }catch(Exception e){Reload(false);Notice("未能导入完整配置",e.Message+(saved==null?"":"\n\n已保存的备份\n"+saved));}
 }
}