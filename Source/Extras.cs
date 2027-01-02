using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.IO;
using Microsoft.Win32;

internal partial class Studio {
 string detected="";
 string unavailable="";
 Health inspected;
 readonly DispatcherTimer versionTimer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(20)};
 sealed class Option {
  internal Pod pod;
  internal bool draft;
  public string Caption{get{return (draft?"当前配置    ":"已添加    ")+pod.Label;}}
 }
 void InitExtras(){
  Bind("ImportProfile",ImportProfile);Bind("ExportProfile",ExportProfile);Bind("DoExport",SaveProfile);
  Get<ListBox>("ShareList").SelectionChanged+=(s,e)=>{
   var item=Get<ListBox>("ShareList").SelectedItem as Option;
   bool enabled=item!=null&&(!item.draft||gif!=null);
   Get<CheckBox>("IncludeGif").IsEnabled=enabled;Get<CheckBox>("IncludeGif").IsChecked=enabled;
   Btn("DoExport").IsEnabled=item!=null;
  };
  Bind("Recheck",HealthView);Bind("RestoreStock",AskBackup);Bind("AbortRestore",HealthView);
  Bind("BackupRestore",()=>RestoreChosen(true));Bind("NoBackupRestore",()=>RestoreChosen(false));
  versionTimer.Tick+=(s,e)=>PollVersion();win.Activated+=(s,e)=>PollVersion();
  win.Loaded+=(s,e)=>versionTimer.Start();win.Closed+=(s,e)=>versionTimer.Stop();
  InitUpdates();InitSnapshots();InitLocations();InitCamera();
 }
 void PlaceLinks(double width){
  bool narrow=width<968;Visible("VersionChip",true);
  var version=Get<Border>("Version");
  var group=Get<StackPanel>("ManagerGroup");
  Grid.SetRow(group,narrow?1:0);
  group.Orientation=width<545?Orientation.Vertical:Orientation.Horizontal;
  group.HorizontalAlignment=narrow?HorizontalAlignment.Left:HorizontalAlignment.Right;
  group.Margin=narrow?new Thickness(0,8,0,0):new Thickness(0,0,148,0);
  version.HorizontalAlignment=HorizontalAlignment.Left;
  Visible("CameraEntry",page=="");
  Btn("CameraEntry").HorizontalAlignment=HorizontalAlignment.Left;
  Btn("CameraEntry").Margin=width<545?new Thickness(0,0,0,7):new Thickness(0,0,11,0);
  var top=Get<StackPanel>("TopLinks");Grid.SetRow(top,width<505?1:0);
  top.VerticalAlignment=width<505?VerticalAlignment.Bottom:VerticalAlignment.Center;
  Visible("ManagerIcon",width>=440);Visible("UpdateLabel",width>=418);
  if(width<505){
   version.Padding=new Thickness(8,5,8,5);Label("ManagerNumber").FontSize=16;
   Btn("Updates").Padding=new Thickness(4,5,4,5);Btn("Repo").Padding=new Thickness(5);
  }else{
   version.Padding=new Thickness(14,7,14,7);Label("ManagerNumber").FontSize=20;Btn("Updates").Padding=new Thickness(8,7,8,7);Btn("Repo").Padding=new Thickness(8,6,8,6);
  }
  var links=Get<StackPanel>("ConfigLinks");bool multi=width<483||(width>=749&&width<829);
  Grid.SetRow(links,multi?1:0);links.HorizontalAlignment=multi?HorizontalAlignment.Left:HorizontalAlignment.Right;
  links.Margin=new Thickness(0,multi?6:0,0,0);
  Btn("Repo").IsEnabled=Btn("Updates").IsEnabled=page!="Live";
 }
 void PollVersion(){
  if(detected==""||closed)return;
  string next=Manager.Detect();
  if(next==detected){RefreshConnectionSettings();return;}
  if(det!=null)StopScan();
  string prior=detected;Reload(false);
  Notice("管家版本发生变化","上次检测为 "+prior+"，现在为 "+detected+"。"+(detected==Manager.Target?"已重新检查组件。":"请等待新版本适配。为避免跨版本覆盖，写入和恢复均已停用。"));
 }
 void HealthView(){
  Reload(false);
  inspected=null;
  bool known=Manager.Strict(detected)!=null, supported=detected==Manager.Target;
  string dir=supported?folder:known?Path.Combine(Manager.Root,detected):null;
  Label("HealthVersion").Text="检测到 "+detected+"   ·   当前适配 "+Manager.Target;
  string[] names={"XiaomiPcManager.exe","libMiPods.dll","PcControlCenter.dll","libMiPods.dll.RB3-original.bak","PcControlCenter.dll.RB3-UI-original.bak"};
  string[] ids={"MainSign","PodSign","UISign","PodOriginal","UIOriginal"};
  for(int i=0;i<ids.Length;i++){
   string report=known?Trust.Report(Path.Combine(dir,names[i])):"无法检查";
   var label=Label(ids[i]);label.Text=report;
   label.Foreground=Ink(report=="签名有效"?"#08765C":report=="未找到"?"#697B98":"#B6581C");
   if(i==4&&report=="未找到"&&Label("UISign").Text=="签名有效"){label.Text="无需恢复";}label.ToolTip=names[i];
  }
  if(supported)inspected=new Health(folder);
  Label("HealthState").Text=supported?inspected.state:"仅提供只读检查。版本不匹配或异常，请等待重新适配。";
  Btn("RestoreStock").IsEnabled=inspected!=null&&inspected.ready;
  RenderCamera(CameraReport.Read(),inspected);
  ShowPage("HealthPanel");
 }
 void AskBackup(){
  try{
   Manager.RequireVersion();inspected=new Health(folder);
   Rules.Ok(inspected.ready,inspected.state);
   Label("ChangedText").Text=inspected.state;
   ShowPage("BackupPanel");
  }catch(Exception e){Notice("暂时无法恢复",e.Message);}
 }
 void RestoreChosen(bool keep){
  string saved=null;
  try{
   Manager.RequireVersion();
   var snapshot=new Health(folder);
   Rules.Ok(snapshot.ready&&snapshot.identity==inspected.identity,"组件已发生变化，请重新检查。");
   if(keep){
    saved=SaveLocal(snapshot);if(saved==null)return;
   }
   if(!Confirm(RestoreText(saved),"恢复原厂组件","恢复原厂",!keep)){
    if(keep)Notice("已备份，未恢复",saved);return;
   }
   if(!PrepareWrite()){if(saved!=null)Notice("已备份，未恢复",saved);return;}
   if(keep){
    var verified=Snapshot.Open(saved);
    Rules.Ok(verified.identity==snapshot.identity&&new SnapshotPlan(folder,verified).Identical,"保存的备份与当前适配不符，已取消恢复。");
   }
   snapshot.Restore();
  }catch(Exception ex){ShowRestoreResult(false,ex.Message,saved);return;}
  ShowRestoreResult(true,null,saved);
 }
 void ImportProfile(){
  var dlg=new OpenFileDialog{Title="导入耳机配置",Filter="所有支持的配置|*.buds;*.zip|完整配置|*.zip|耳机信息|*.buds"};
  if(Modal(()=>dlg.ShowDialog(win))!=true)return;
  try{
   Rules.Real(dlg.FileName);
   Rules.Ok(new FileInfo(dlg.FileName).Length<=192L*1024*1024,"配置文件过大。");
   bool full;
   using(var zip=new System.IO.Compression.ZipArchive(File.OpenRead(dlg.FileName),System.IO.Compression.ZipArchiveMode.Read)){
    full=zip.GetEntry("version.txt")!=null;
    Rules.Ok(full||zip.GetEntry("profile.json")!=null,"请选用 MiPCBuds-Local 备份 ZIP 或 .buds 文件。安装包不能用来恢复。");
   }
   if(full){PreviewSnapshot(dlg.FileName);return;}
   PreviewProfile(Profile.Open(dlg.FileName),dlg.FileName);
  }catch(Exception e){Notice("未能导入配置",e.Message);}
 }
 internal void LoadProfile(Profile p){
  Setup(p.Pod.Name,p.Pod.Id,"已导入配置   ·   "+p.Pod.Id);editing=false;
  if(p.Images!=null)SetImages(p.Images);
  draftPod=p.Pod;Buttons();
 }
 void ExportProfile(){
  if(confirmed!="")try{new Pod(confirmed,model.Text);}catch(Exception e){Inform("请修改弹窗名称",e.Message);return;}
  var choices=Get<ListBox>("ShareList");choices.Items.Clear();int select=0;
  if(confirmed!="")choices.Items.Add(new Option{draft=true,pod=new Pod(confirmed,model.Text)});
  if(store!=null)foreach(var pod in store.pods){
   if(pod==pods.SelectedItem)select=choices.Items.Count;
   choices.Items.Add(new Option{pod=pod});
  }
  if(choices.Items.Count>0)choices.SelectedIndex=select;
  ShowExportOptions(choices.Items.Count>0);ShowPage("SharePanel");
 }
 void SaveProfile(){
  try{
   var option=Get<ListBox>("ShareList").SelectedItem as Option;if(option==null)return;
   bool include=Get<CheckBox>("IncludeGif").IsChecked==true;
   var p=include&&!option.draft?Profile.Installed(store,option.pod):include?Profile.Four(option.pod,pieces):new Profile(option.pod,null);
   var dlg=new SaveFileDialog{Title="保存耳机配置",FileName="MiPCBuds-"+p.Pod.Id+".buds",Filter="MiBuds Studio 配置|*.buds",DefaultExt=".buds",OverwritePrompt=true};
   if(Modal(()=>dlg.ShowDialog(win))!=true)return;
   Rules.Ok(!File.Exists(dlg.FileName),"请使用新文件名，以免覆盖已有配置。");
   Profile.SaveNew(dlg.FileName,p.Pack());Profile.Open(dlg.FileName);
   Notice("已导出耳机配置",p.Pod.Label+"\n"+(p.Gif==null?"仅型号和编号":"含弹窗素材")+"\n\n"+dlg.FileName);
  }catch(Exception e){Notice("导出未完成",e.Message);}
 }
}
