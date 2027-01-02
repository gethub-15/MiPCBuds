using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;

internal partial class Studio {
 Health cameraState;
 void InitCamera(){
  Bind("CameraEntry",CameraView);
  Bind("HealthToCamera",CameraView);
  Bind("RecheckCamera",CameraView);
  Bind("FixCamera",()=>ChangeCamera(true));
  Bind("UndoCamera",()=>ChangeCamera(false));
 }
 void CameraView(){
  ShowManagerVersion(Manager.Detect());
  RenderCamera(CameraReport.Read(),detected==Manager.Target?new Health(folder):null);
  ShowPage("CameraPanel");
 }
 internal void RenderCamera(CameraReport report,Health status){
  cameraState=status;
  bool known=status!=null&&(status.stock||status.ready);
  bool hidden=known&&status.camera;
  bool failed=report.outcome==CameraReport.Outcome.Disabled;
  bool passed=report.outcome==CameraReport.Outcome.Passed;
  Risk risk=hidden||passed?Risk.Ok:failed?Risk.Problem:Risk.Unknown;
  string mode=!known?"摄像头状态弹窗 · 无法核实":hidden?"摄像头状态弹窗 · 已隐藏":"摄像头状态弹窗 · 未隐藏";
  string ready;
  bool canApply=false;
  if(status==null)ready="仅适配小米电脑管家 "+Manager.Target+"，请核对安装版本。";
  else if(!known)ready=status.state;
  else if(status.legacyUi)ready="请先备份并撤销旧版自动打开详情页的修改。";
  else if(hidden)ready="已启用异常 3 过滤，重启小米电脑管家后生效。撤销时会保留耳机配置。";
  else if(!failed)ready=passed?"无需修改。检测结果来自最近一次启动日志。":"未发现明确的异常 3 记录，暂不修改。";
  else{
   try{
    CameraFilter.CheckWrapper();PopupTitle.Stock(status.root);
    canApply=true;
    ready="已核对管家版本、相机接口和原厂控制中心。确认后仅修改 PcControlCenter.dll，保留耳机配置。";
   }catch(Exception ex){ready="组件核对未通过，已停止修改。"+ex.Message;}
  }
  StateMark("Camera",risk);
  Grid.SetRow(Get<Border>("CameraModeCard"),hidden?0:1);
  Grid.SetRow(Get<Border>("CameraResultCard"),hidden?1:0);
  Get<Border>("CameraResultCard").Background=Ink(RiskBackground(risk));
  Label("CameraVerdict").Foreground=Label("HealthCamera").Foreground=Ink(RiskColor(risk));
  Label("CameraVerdict").Text=hidden?"修改后检测已通过":report.Title;
  Label("CameraReason").Text=hidden?"已核实弹窗过滤设置。"+(failed?
   "管家日志仍记录异常 3，摄像头的实际可用性未改变。":report.reason):report.reason;
  Label("CameraTime").Text=report.When;
  Label("CameraMode").Text=mode;
  Label("CameraReadiness").Text=ready;
  Label("CameraBackup").Text=status==null?"":known?
   (File.Exists(Path.Combine(status.root,Snapshot.Ui)+PopupTitle.Suffix)?"原厂副本  ":"首次修改将自动备份为  ")+Snapshot.Ui+PopupTitle.Suffix:
   "请在「管家与恢复」核对组件及原厂副本。";
  Visible("CameraMore",status!=null);
  Label("CameraProof").Text="";
  if(status!=null){
   string file=Path.Combine(status.root,Snapshot.Ui);
   string bak=file+PopupTitle.Suffix;
   string original=File.Exists(bak)?bak:file;
   try{
    var hash=Rules.Sha(Rules.Read(original));
    string version=System.Diagnostics.FileVersionInfo.GetVersionInfo(original).FileVersion;
    Label("CameraProof").Text=(hash==UIBack.Stock?"原厂文件":"文件与原厂不一致")+"  ·  "+version+"  ·  "+Trust.Report(original)+
     "\n"+original+"\nSHA-256  "+hash+"\n当前控制中心  ·  "+Trust.Report(file);
   }catch{Label("CameraProof").Text="无法读取原厂文件，请在「管家与恢复」核对组件。";}
  }
  Label("HealthCamera").Text=hidden?"摄像头弹窗 · 修改后检测已通过":"摄像头"+report.Title;
  Label("HealthCameraMode").Text=mode+(hidden?"。恢复原厂将同时撤销此修改，建议先保存完整备份。":"。"+report.reason);
  Btn("FixCamera").IsEnabled=canApply;
  Btn("UndoCamera").IsEnabled=hidden;
 }
 void ChangeCamera(bool enable){
  try{
   Manager.RequireVersion();
   Rules.Ok(cameraState!=null&&(cameraState.ready||cameraState.stock)&&cameraState.camera!=enable,"请先重新检测。");
   var before=cameraState;
   string message=enable?
    "将隐藏「请确认摄像头状态」弹窗。无法区分启动和手动使用，以后真正禁用本机摄像头时，同类提示也会隐藏。此操作不会修复硬件或增加 USB 支持。":
    "将重新显示管家的摄像头状态提示，保留耳机弹窗名称和素材。";
   message+="\n\n仅处理 PcControlCenter.dll，保留已核验的原厂副本。"+(enable||before.aliases?"修改件不再具有原厂有效签名。":"将恢复原厂签名。");
   if(before.ready)message+="\n如需保留当前组合，请先在「导出配置」保存完整 ZIP。";
   if(!Confirm(message,enable?"隐藏摄像头状态弹窗？":"撤销摄像头修改？",enable?"确认隐藏":"确认撤销",true))return;
   if(enable)Rules.Ok(CameraReport.Read().outcome==CameraReport.Outcome.Disabled,"最新日志没有确认异常 3，请重新检测。");
   if(!PrepareWrite())return;
   if(enable)Rules.Ok(CameraReport.Read().outcome==CameraReport.Outcome.Disabled,"管家日志已变化，请重新检测。");
   PopupTitle.SetCamera(folder,before.identity,enable);
   Reload(false);CameraView();
   Inform(enable?"已隐藏摄像头状态弹窗":"已撤销摄像头修改","请重新启动小米电脑管家。耳机配置已保留。");
  }catch(Exception ex){CameraView();Notice("未完成操作",ex.Message);}
 }
}
