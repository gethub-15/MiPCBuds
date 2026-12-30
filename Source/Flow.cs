using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

internal partial class Studio {
 string confirmed="",preset="",source="",page="",currentName="",lookupName="",pendingName="";
 bool added;
 internal sealed class Candidate {
  public Detector.Hit hit;
  public string State{get{return hit.pre==0?"开盖后出现":"合盖时也有信号";}}
  public string Detail{get{return "编号 "+hit.id+"   ·   收到 "+hit.post+" 次";}}
  public string Signal{get{return hit.peak+" dBm";}}
 }
 static SolidColorBrush Ink(string hex){var b=new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));b.Freeze();return b;}
 void Visible(string key,bool on){Get<FrameworkElement>(key).Visibility=on?Visibility.Visible:Visibility.Collapsed;}
 bool Shown(string key){return Get<FrameworkElement>(key).Visibility==Visibility.Visible;}
 internal ListBox Hits{get{return Get<ListBox>("Hits");}}
 TextBox PrepModel{get{return Get<TextBox>("PrepModel");}}
 internal void InitFlow(){
  Get<ContentControl>("PrepArt").Content=Load("Closed.xaml");
  Bind("Guide",()=>{
   Label("ModeNote").Text=Rules.Admin()?"已使用管理员身份运行。识别时保持管家开启，最后添加时再退出。":"当前是预览模式。要实际添加，请先关闭助手，右键 EXE 选择“以管理员身份运行”，再开始识别。";
   Btn("BeginGuide").Content=confirmed==""?"开始设置":"继续设置";ShowPage("Tutorial");
  });
  Bind("BeginGuide",()=>{ShowPage("");if(confirmed=="")FocusModel();else FocusNext();});
  Bind("Step1",FocusModel);Bind("Step2",Choose);
  Bind("Step3",()=>{
   if(isFactory){if(confirmed=="")Scan();else ExportProfile();return;}
   if(store==null){Notice("请先检查环境",unavailable);return;}
   if(confirmed==""){Scan();return;}if(gif==null){Choose();return;}ReviewAdd();
  });
  Bind("NextAsset",Choose);
  Bind("Advanced",()=>ToggleAdvanced(!Shown("AdvancedBox")));
  Bind("SaveCode",SaveCode);
  device.KeyDown+=(s,e)=>{if(e.Key==Key.Return){e.Handled=true;SaveCode();}};
  Bind("Alternative",()=>{
   if(confirmed!=""){Scan();return;}
   Lookup();
   if(preset!="")ConfirmCode(preset,model.Text.Trim()=="REDMI Clip Neo"?"已使用型号预设":"已匹配管家记录");
  });
  Bind("Back",LeaveFlow);Bind("CancelScan",LeaveFlow);Bind("ReviewAction",LeaveFlow);
  Bind("BeginScan",Begin);Bind("Retry",()=>Prepare(pendingName));Bind("Accept",AcceptCandidate);
  PrepModel.TextChanged+=(s,e)=>{Visible("PrepMark",PrepModel.Text.Length==0);Label("PrepError").Text="";};
  Hits.SelectionChanged+=(s,e)=>Btn("Accept").IsEnabled=Hits.SelectedIndex>=0;
  win.PreviewKeyDown+=(s,e)=>{
   if(e.Key!=Key.Escape||model.IsDropDownOpen)return;
   if(page!=""){e.Handled=true;LeaveFlow();}
   else if(Shown("AdvancedBox")){e.Handled=true;ToggleAdvanced(false);}
  };
  model.IsKeyboardFocusWithinChanged+=(s,e)=>Visible("Watermark",model.Text.Length==0&&!model.IsKeyboardFocusWithin);
 }
 void FlowSize(double width,double height){
  SizeDeviceCard(width<590);
  bool tiny=width<575;
  Get<Border>("Steps").Padding=new Thickness(tiny?7:13,height<660?5:9,tiny?7:13,height<660?5:9);
  Get<Border>("Steps").Margin=new Thickness(0,0,0,height<660?11:15);
  Get<Border>("Flow").Padding=new Thickness(tiny?14:26,height<500?10:19,tiny?14:26,height<500?12:24);
  Visible("PrepArt",width>=590);
  Get<Viewbox>("Dial").Height=Math.Max(101,Math.Min(234,height-(height<570?239:307)));
  Label("Command").FontSize=tiny||height<492?27:34;
  Get<Border>("StageSurface").Padding=new Thickness(8,height<480?9:18,8,height<480?9:18);
  Visible("Header",page!="Live"||height>=570);
  for(int i=1;i<=3;i++){
   bool active=i==Current;
   Visible("StepLabel"+i,!tiny||active);
   if(i<3)Visible("Line"+i,!tiny);
   Get<Border>("Badge"+i).Margin=new Thickness(0,0,!tiny||active?7:0,0);
   Btn("Step"+i).Padding=new Thickness(tiny?3:5,4,tiny?3:5,4);
  }
  Hits.MaxHeight=Math.Max(103,Math.Min(240,height-385));
 }
 void FocusModel(){
  model.ApplyTemplate();
  var box=model.Template.FindName("PART_EditableTextBox",model) as TextBox;
  if(box!=null){box.Focus();box.SelectAll();}else model.Focus();
  model.BringIntoView();
 }
 void FocusNext(){
  var next=Btn(confirmed==""?"Scan":gif==null?"Choose":isFactory?"ExportDraft":"Apply");
  win.UpdateLayout();next.Focus();next.BringIntoView();
 }
 void ToggleAdvanced(bool show){
  Visible("AdvancedBox",show);Btn("Advanced").Content=show?"收起设置":"高级设置";
  device.Text=confirmed!=""?confirmed:preset;Label("CodeError").Text="";
  if(show){device.Focus();device.SelectAll();device.BringIntoView();}
 }
 void SaveCode(){
  try{
   Rules.Ok(model.Text.Trim().Length>0,"请先输入耳机型号。");
   var p=new Pod(device.Text,model.Text);
   ConfirmCode(p.Id,"已手动确认编号");
  }catch(Exception e){Label("CodeError").Text=e.Message;}
 }
 void ModelChanged(){
  string name=model.Text.Trim();
  Visible("Watermark",model.Text.Length==0&&!model.IsKeyboardFocusWithin);
  if(name==currentName)return;
  currentName=name;confirmed="";preset="";source="";lookupName="";device.Clear();added=false;
  Label("CodeError").Text="";
  if(name=="REDMI Clip Neo")preset="020101007D";
  Buttons();
 }
 void Lookup(){
  ModelChanged();
  if(confirmed!=""||currentName.Length<2||currentName==lookupName||currentName=="其他型号（手动输入）")return;
  lookupName=currentName;
  if(currentName!="REDMI Clip Neo")preset=Detector.FromCloud(currentName,Detector.LogPath);
  if(Shown("AdvancedBox")&&device.Text==""&&preset!="")device.Text=preset;
  GuideState();
 }
 void ConfirmCode(string id,string origin){
  var p=new Pod(id,model.Text);
  confirmed=p.Id;source=origin;added=false;
  ToggleAdvanced(false);Buttons();FocusNext();
 }
 int Current{get{return confirmed==""?1:gif==null?2:3;}}
 void GuideState(){
  int step=Current;
  for(int i=1;i<=3;i++){
   bool done=(i==1&&confirmed!="")||(i==2&&gif!=null)||added;
   bool active=i==step&&!done;
   Get<Border>("Badge"+i).Background=Ink(done?"#D9F5EE":active?"#3861EA":"#EBEFF7");
   Label("Num"+i).Text=done?"✓":i.ToString();
   Label("Num"+i).Foreground=Ink(done?"#087D65":active?"#FFFFFF":"#61708B");
   Label("StepLabel"+i).Foreground=Ink(done?"#087760":active?"#234FCF":"#61718C");
   Label("StepLabel"+i).FontWeight=active?FontWeights.Bold:FontWeights.Normal;
   if(i<3)Get<Border>("Line"+i).Background=Ink(done?"#B0E4D6":"#DFE6F4");
  }
  Label("StepLabel3").Text=isFactory?"导出型号":"添加到管家";
  System.Windows.Automation.AutomationProperties.SetName(Btn("Step3"),Label("StepLabel3").Text);
  Visible("Scan",step==1);Visible("NextAsset",step==2);Visible("Apply",step==3&&!isFactory);Visible("ExportDraft",isFactory&&step==3);
  Visible("Alternative",confirmed!=""||preset!="");
  Btn("Alternative").Content=confirmed!=""?"重新识别":currentName=="REDMI Clip Neo"?"使用预设":"使用管家记录";
  var existing=ExistingPod;
  Visible("AddSymbol",existing==null);Label("ApplyText").Text=existing==null?"添加到电脑管家":"查看已安装的耳机详情";
  if(existing!=null){Label("Task").Text="该编号已安装";Hint("已安装 "+existing.Name+"，无需重复添加。");}
  else if(added){Label("Task").Text="已添加到电脑管家";Hint("重启管家，合盖 20 秒后开盖测试。更换型号可继续添加。");}
  else if(isFactory&&step==3){Label("Task").Text="配置已就绪";Hint("可分享单个型号。要启用弹窗，请通过“导入配置”恢复本机 ZIP 备份。");}
  else if(store==null&&!isFactory){Label("Task").Text="请先检查运行环境";Hint(unavailable);}
  else if(step==1){
   Label("Task").Text=currentName==""?"从这里开始":"准备识别耳机";
   Hint(preset!=""?"不同配色的编号可能不同。建议开盖识别，确认编号一致时也可跳过识别。":
    currentName==""?"先选型号，再点“开盖识别”。看到绿色提示时再开盖。":"保持电脑蓝牙和管家快连开启，按提示合盖、开盖即可获取设备编号。");
  }else if(step==2){Label("Task").Text=source;Hint("下一步，选择一张耳机图片或 GIF 动画作为弹窗素材。");}
  else {Label("Task").Text=source;Hint(Rules.Admin()?"素材已就绪。点击添加后，助手会检查管家是否已退出。":"素材已就绪。当前为预览模式，添加需要管理员权限。");}
  var sc=Get<ScrollViewer>("Scroll");
  if(sc.ActualWidth>0)FlowSize(sc.ActualWidth,sc.ActualHeight);
 }
 void Notice(string title,string text){
  Label("ReviewTitle").Text=title;Label("ReviewNote").Text=text;ShowPage("Review");
 }
 void ReviewAdd(){
  if(ExistingPod!=null){InstalledDetails(ExistingPod);return;}
  try{
   if(confirmed==""){Scan();return;}
   if(gif==null){Choose();return;}
   if(store==null){Notice("环境检查未通过",unavailable);return;}
   if(Shown("AdvancedBox") && confirmed!=device.Text.Trim()){Label("CodeError").Text="编号有修改，请先点“确认”，或收起设置放弃修改。";device.Focus();device.BringIntoView();return;}
   var pod=new Pod(confirmed,model.Text);store.Preflight(pod);
   if(!Rules.Admin()){
    Notice("需要以管理员身份运行","当前是预览模式，尚未写入电脑管家。\n\n请记下耳机型号和编号，关闭助手，右键程序选择“以管理员身份运行”。重新选择型号，在“高级设置”中填写下方编号并确认，即可跳过识别。重新选择素材，从托盘退出管家后再添加。\n\n"+pod.Label);
    return;
   }
   Change(1);
  }catch(Exception e){Notice("暂时无法添加",e.Message);}
 }
 void ShowPage(string target){
  if(page=="SnapshotPanel"&&target!=page)ClearInspection();
  page=target;PlaceLinks(Get<ScrollViewer>("Scroll").ActualWidth);Visible("Home",page=="");Visible("Flow",page!="");
  foreach(string item in new[]{"Tutorial","Prep","Live","Results","Review","NetworkPanel","HealthPanel","BackupPanel","SharePanel","RepoPanel","SnapshotPanel","LocationsPanel"})Visible(item,page==item);
  Visible("FlowBar",page!="Live");Label("Section").Text=page=="Tutorial"?"使用引导":page=="Review"?"添加与管理":"开盖识别";
  if(page.EndsWith("Panel"))Label("Section").Text=page=="RepoPanel"||page=="NetworkPanel"?"GitHub":page=="SharePanel"?"导出配置":page=="SnapshotPanel"?(viewOnly?"型号管理":"导入配置"):page=="LocationsPanel"?"素材和原厂副本":"管家与恢复";
  var scroll=Get<ScrollViewer>("Scroll");FlowSize(scroll.ActualWidth,scroll.ActualHeight);
  if(page!="")motion.Stop();else if(frames.Count>1)motion.Start();
  Keyboard.ClearFocus();
  win.UpdateLayout();scroll.ScrollToTop();
 }
 void LeaveFlow(){
  StopScan();ShowPage("");
 }
 void Scan(){Prepare(model.Text.Trim());}
 void Prepare(string name){
  PrepModel.Text=name;Label("PrepError").Text="";ShowPage("Prep");
  if(name.Length==0)PrepModel.Focus();
 }
 void Begin(){
  if(det!=null||page!="Prep")return;
  pendingName=PrepModel.Text.Trim();
  try{
   Rules.Ok(store!=null||isFactory,"请先返回主界面检查运行环境。");
   Rules.Ok(pendingName!="","请先填写要识别的耳机型号。");
   new Pod("020101007D",pendingName);
  }catch(Exception ex){Label("PrepError").Text=ex.Message;PrepModel.Focus();return;}
  opened=false;Label("Command").Text="";ShowPage("Live");
  det=new Detector(store);Buttons();
#if TEST
  det.Note("020101007D",-49,11);det.Note("020101007D",-43,15);
#else
  det.Begin();
#endif
  clock.Start();UpdateScan();
 }
 void StopScan(){
  clock.Stop();if(det!=null)det.Dispose();det=null;Buttons();
 }
 internal void PaintTime(double elapsed){
  bool open=elapsed>=9;
  double total=open?17:9,left=Math.Max(0,(open?26:9)-elapsed);
  string remaining=Math.Ceiling(left).ToString();
  if(Label("Command").Text==""||Label("Seconds").Text!=remaining||Shown("OpenCase")!=open){
   Label("Seconds").Text=remaining;
   Visible("OpenCase",open);Visible("ClosedCase",!open);
   Label("Phase").Text=open?"开盖识别   ·   2 / 2":"开盖识别   ·   1 / 2";
   Label("Command").Text=open?"现在请开盖！":"请保持合盖";
   Label("LiveHint").Text=open?"保持开盖，靠近电脑，等待识别完成。":"等待绿色提示或提示音，再打开耳机盒。";
   var color=Ink(open?"#008569":"#3159DB");
   Label("Command").Foreground=Label("Phase").Foreground=Label("Seconds").Foreground=color;
   Get<Border>("StageSurface").Background=Ink(open?"#E9FAF4":"#F0F5FF");
   Get<Ellipse>("TrackRing").Stroke=Ink(open?"#C1EDDF":"#D8E5FF");
   Get<Ellipse>("LED").Fill=Get<Path>("Ring").Stroke=color;
  }
  double a=Math.Min(.99998,left/total)*Math.PI*2;
  var p=new Point(119+109*Math.Sin(a),119-109*Math.Cos(a));
  var f=new PathFigure{StartPoint=new Point(119,10),IsFilled=false};
  f.Segments.Add(new ArcSegment(p,new Size(109,109),0,a>Math.PI,SweepDirection.Clockwise,true));
  Get<Path>("Ring").Data=new PathGeometry(new[]{f});
 }
 void UpdateScan(){
  if(det==null)return;
  double t=det.Age;
  if(t<26){
   PaintTime(t);
   if(t>=9&&!opened){
    opened=true;
#if !TEST
    try{System.Media.SystemSounds.Asterisk.Play();}catch{}
#endif
   }
   return;
  }
  clock.Stop();
  try{
   var hits=det.Finish();string error=det.error;
   StopScan();Results(hits,error);
  }catch(Exception e){StopScan();Results(new List<Detector.Hit>(),e.Message);}
 }
#if TEST
 internal void TestResults(List<Detector.Hit> list,string error){pendingName=PrepModel.Text;StopScan();Results(list,error);}
#endif
 internal void Results(List<Detector.Hit> hits,string error){
  Hits.ItemsSource=hits.Select(h=>new Candidate{hit=h}).ToList();
  Hits.SelectedIndex=-1;Btn("Accept").IsEnabled=false;
  bool found=hits.Count>0;
  Visible("Accept",found);Visible("Hits",found);
  Label("ResultTitle").Text=found?"找到 "+hits.Count+" 个候选设备":"未发现可添加的耳机";
  Label("ResultNote").Text=found?
   "请为「"+pendingName+"」选择本次开盖的设备。优先核对开盖后出现、信号强的设备。附近耳机也可能被检测到，不确定时请重新识别。":
   "请检查电脑蓝牙和管家的耳机快连开关，暂时断开手机连接。将耳机靠近电脑，合盖静置 20 秒后重试。\n\n请确认耳机仍在广播，必要时再开盖一次。"+(String.IsNullOrEmpty(error)?"":"\n监听状态  "+error);
  ShowPage("Results");
 }
 void AcceptCandidate(){
  var item=Hits.SelectedItem as Candidate;if(item==null)return;
  try{
   var candidate=new Pod(item.hit.id,pendingName);
   model.SelectedIndex=-1;model.Text=candidate.Name;ModelChanged();
   ShowPage("");ConfirmCode(candidate.Id,"已确认开盖识别结果");
   Hint(candidate.V==1?"已填入编号。V1 设备需要管家能识别其地址。":"编号已自动填入。如需核对，可打开高级设置。");
  }catch(Exception ex){Label("ResultNote").Text=ex.Message;}
 }
}


