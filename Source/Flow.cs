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
 string confirmed="",source="",page="",currentName="",pendingName="";
 internal sealed class Candidate {
  public Detector.Hit hit;
  internal ModelEntry entry;
  internal Candidate(Detector.Hit h){hit=h;entry=ModelEntry.ForId(h.id);}
  public string Title{get{return entry==null?"未收录的耳机":entry.name+"   "+entry.color+" · "+entry.region;}}
  public string State{get{return entry==null?"可自定义":entry.HasPopup?"已匹配素材":entry.refs.Length>0?"可参考同系":"缺少素材";}}
  public string Detail{get{
   string source=hit.ManagerOnly?"管家识别":hit.peak+" dBm";
   string note=hit.pre==0?"开盖后出现":"合盖时也可见";
   return "编号 "+hit.id+"   ·   "+note+"   ·   "+hit.post+" 次   ·   "+source;
  }}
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
  Bind("Alternative",Scan);
  Bind("Back",LeaveFlow);Bind("CancelScan",LeaveFlow);Bind("ReviewAction",LeaveFlow);
  Bind("BeginScan",Begin);Bind("Retry",()=>Prepare(pendingName));Bind("Accept",AcceptCandidate);
  PrepModel.TextChanged+=(s,e)=>{Visible("PrepMark",PrepModel.Text.Length==0);Label("PrepError").Text="";};
  Hits.SelectionChanged+=(s,e)=>UpdateCandidate();
  win.PreviewKeyDown+=(s,e)=>{
   if(e.Key!=Key.Escape)return;
   if(Shown("Drop")){CloseList();e.Handled=true;}
   else if(page!=""){e.Handled=true;LeaveFlow();}
  };
 }
 void FlowSize(double width,double height){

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
   Get<Border>("Step"+i).Padding=new Thickness(tiny?3:5,4,tiny?3:5,4);
  }
  Hits.MaxHeight=Math.Max(103,Math.Min(240,height-385));
 }
 void FocusModel(){Query.Focus();Query.SelectAll();Query.BringIntoView();if(!Query.IsReadOnly)RefreshList();}
 void FocusNext(){
  var next=confirmed==""?Btn(Shown("SelectedPanel")?"Alternative":"Scan"):gif==null?tiles[Array.FindIndex(pieces,x=>x==null)].button:Btn("Apply");
  win.UpdateLayout();next.Focus();next.BringIntoView();
 }
 int Current{get{return !Shown("SelectedPanel")||confirmed==""?1:gif==null?2:3;}}
 void GuideState(){
  int step=Current;
  for(int i=1;i<=3;i++){
   bool done=Shown("SelectedPanel")&&((i==1&&confirmed!="")||(i==2&&gif!=null&&confirmed!=""));
   bool active=i==step&&!done;
   Get<Border>("Badge"+i).Background=Ink(done?"#D9F5EE":active?"#3861EA":"#EBEFF7");
   Label("Num"+i).Text=done?"✓":i.ToString();
   Label("Num"+i).Foreground=Ink(done?"#087D65":active?"#FFFFFF":"#61708B");
   Label("StepLabel"+i).Foreground=Ink(done?"#087760":active?"#234FCF":"#61718C");
   Label("StepLabel"+i).FontWeight=active?FontWeights.Bold:FontWeights.Normal;
   if(i<3)Get<Border>("Line"+i).Background=Ink(done?"#B0E4D6":"#DFE6F4");
  }
  bool picked=Shown("SelectedPanel");
  Btn("ClearQuery").IsEnabled=picked||previousQuery!=null||Query.Text.Length!=0||busy||pieces.Any(b=>b!=null)||Same.IsChecked==true;
  Visible("SyncConnected",picked&&OfferSync);
  bool scanRequired=picked&&confirmed==""&&store!=null;
  Visible("ScanWarning",scanRequired);Label("Task").Foreground=Ink(scanRequired?"#B55209":"#294FC1");
  Visible("Scan",!picked);Visible("Apply",picked);Visible("Alternative",picked);
  Visible("AddSymbol",false);Label("ApplyText").Text="应用选定耳机配置";
  bool conflict=confirmed!=""&&store!=null&&!store.Native(confirmed)&&store.Taken(new Pod(confirmed,"型号"));
  Btn("Apply").IsEnabled=!conflict&&det==null&&store!=null&&confirmed!=""&&!busy&&model.Text.Trim()!="";
  Label("Task").TextAlignment=picked?TextAlignment.Left:TextAlignment.Center;
  Label("Hint").TextAlignment=picked?TextAlignment.Left:TextAlignment.Center;
  if(!picked){
   Label("Task").Text="找不到自己的耳机？";
   Hint("支持小米快连广播的耳机，可通过开盖识别添加。");
  }else if(store==null){Label("Task").Text="暂时无法应用";Hint(unavailable);}
  else if(confirmed==""){Label("Task").Text="请先开盖识别";Hint("此旧款编号仅用于选图，需确认真实广播编号。");}
  else if(conflict){Label("Task").Text="请核对快连编号";Hint("该编号与现有记录冲突，无法直接覆盖。");}
  else{
   Label("Task").Text=busy?"正在准备素材":Complete?"配置已就绪":"已选择 "+pieces.Count(x=>x!=null)+" / 4 段素材";
   Hint(currentName.Length==0?"请填写弹窗名称。":busy?"可以先编辑弹窗名称。":!Complete?"可分别添加，或勾选四段共用。":
    OfferSync?"已配对耳机可能直接显示「已连接」。可把「发现」同步到该段。":
    isFactory?"首次应用将自动备份管家原厂组件。":"应用后重启小米电脑管家即可使用。");
  }
  var sc=Get<ScrollViewer>("Scroll");
  if(sc.ActualWidth>0)FlowSize(sc.ActualWidth,sc.ActualHeight);
 }
 void Notice(string title,string text){
  Label("ReviewTitle").Text=title;Label("ReviewNote").Text=text;ShowPage("Review");
 }
 internal string MissingMessage(){
  return "还缺少「"+String.Join("」「",new[]{0,2,3,1}.Where(i=>pieces[i]==null).Select(i=>stateNames[i]))+"」素材。请点击对应卡片补齐，或勾选“四段共用”使用同一张图片或动画。";
 }
 void ReviewAdd(){

  try{
   if(confirmed==""){Scan();return;}
   if(busy)return;
   if(!Complete){Inform("请补齐弹窗素材",MissingMessage());return;}
   if(store==null){Notice("环境检查未通过",unavailable);return;}
   var pod=new Pod(confirmed,model.Text);store.Preflight(pod);
   if(!Rules.Admin()){
    Notice("需要以管理员身份运行","当前是预览模式，尚未写入电脑管家。\n\n请记下耳机型号和编号，关闭助手，右键程序选择“以管理员身份运行”。按编号搜索并选中型号。重新选择素材，从托盘退出管家后再添加。\n\n"+pod.Label);
    return;
   }
   Change(1);
  }catch(Exception e){Notice("暂时无法添加",e.Message);}
 }
 void ShowPage(string target){
  if(page=="SnapshotPanel"&&target!=page)ClearInspection();
  CloseList();page=target;PlaceLinks(Get<ScrollViewer>("Scroll").ActualWidth);Visible("Home",page=="");Visible("Flow",page!="");
  foreach(string item in new[]{"Tutorial","Prep","Live","Results","Review","NetworkPanel","CameraPanel","HealthPanel","BackupPanel","SharePanel","RepoPanel","SnapshotPanel","LocationsPanel"})Visible(item,page==item);
  Visible("FlowBar",page!="Live");Label("Section").Text=page=="Tutorial"?"使用引导":page=="Review"?"添加与管理":"开盖识别";
  if(page.EndsWith("Panel"))Label("Section").Text=page=="RepoPanel"||page=="NetworkPanel"?"GitHub":page=="SharePanel"?"导出配置":page=="SnapshotPanel"?(viewOnly?"型号管理":"导入配置"):page=="LocationsPanel"?"素材和原厂副本":page=="CameraPanel"?"伪装版管家":"管家与恢复";
  var scroll=Get<ScrollViewer>("Scroll");FlowSize(scroll.ActualWidth,scroll.ActualHeight);

  Keyboard.ClearFocus();
  win.UpdateLayout();scroll.ScrollToTop();
 }
 void LeaveFlow(){
  StopScan();ShowPage("");
 }
 void Scan(){
  CloseList();
  if(!Confirm("请确认耳机支持小米快连广播耳机弹窗","开盖识别","确认并继续"))return;
  Prepare(model.Text.Trim());
 }
 void Prepare(string name){
  RefreshConnectionSettings();PrepModel.Text=name;Label("PrepError").Text="";ShowPage("Prep");
  if(name.Length==0)PrepModel.Focus();
 }
 void Begin(){
  if(det!=null||page!="Prep")return;
  pendingName=PrepModel.Text.Trim();
  try{
   if(pendingName!="")new Pod("020101007D",pendingName);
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
  det.CheckWatcher();
  double t=det.Age;
  if(t<26){
   PaintTime(t);
   if(det.error!="")Label("LiveHint").Text=(t<9?"请等绿色提示再开盖。":"请保持开盖。")+"蓝牙扫描受限，正在等待管家记录。";
   if(t>=9&&!opened){
    opened=true;
#if !TEST
    ScanChime.Play();
#endif
   }
   return;
  }
  clock.Stop();
  try{
   var hits=det.Finish();string error=det.Status;
   StopScan();Results(hits,error);
  }catch(Exception e){StopScan();Results(new List<Detector.Hit>(),e.Message);}
 }
#if TEST
 internal void TestResults(List<Detector.Hit> list,string error){pendingName=PrepModel.Text;StopScan();Results(list,error);}
#endif
 internal void Results(List<Detector.Hit> hits,string error){
  var list=hits.Select(h=>new Candidate(h)).ToList();
  Hits.ItemsSource=list;Hits.SelectedIndex=-1;UpdateCandidate();
  bool found=list.Count>0;
  if(!found)RefreshConnectionSettings();
  Visible("ResultSettings",!found&&hasConnectionWarning);
  Visible("Accept",found);Visible("Hits",found);
  Label("ResultTitle").Text=found?"找到 "+list.Count+" 个候选设备":"未发现可添加的耳机";
  int ready=list.Count(c=>c.entry!=null&&c.entry.HasPopup);
  Label("ResultNote").Text=found?
   (ready>0?"资源库已按编号匹配到 "+ready+" 款耳机的弹窗素材。":"未找到可直接下载的四段素材。")+
   "请核对本次开盖的设备，附近的耳机也可能出现。":
   (String.IsNullOrEmpty(error)?"未检测到有效的小米快连广播。":"识别状态  ·  "+error)+
   "\n请开启电脑蓝牙和管家的耳机快连，暂时断开手机连接。合盖静置 20 秒，等绿色提示再开盖。";
  ShowPage("Results");
 }
 bool CanKeepImages(string id){return pieces.Any(b=>b!=null)&&(confirmed==""||confirmed==id);}
 void UpdateCandidate(){
  var item=Hits.SelectedItem as Candidate;
  Btn("Accept").IsEnabled=item!=null;
  var keepName=Get<CheckBox>("KeepScanName");var keepArt=Get<CheckBox>("KeepScanArt");
  var entry=item==null?null:item.entry;
  bool ready=entry!=null&&entry.HasPopup;
  bool custom=entry!=null&&pendingName!=""&&pendingName!=entry.name;
  bool reuse=ready&&CanKeepImages(item.hit.id);
  Visible("ScanOptions",item!=null);
  Visible("KeepScanName",custom);keepName.Content="保留我填写的弹窗名称";keepName.ToolTip=pendingName;
  keepName.IsChecked=custom&&confirmed==item.hit.id&&model.Text==pendingName;
  Visible("KeepScanArt",reuse);keepArt.IsChecked=reuse;
  Label("ScanMatch").Text=item==null?"":entry==null?
   "资源库暂未收录该编号，可自行填写名称并添加四段素材。":
   (ready?"已匹配「"+entry.name+"」，可下载四段弹窗素材。":
    entry.refs.Length>0?"「"+entry.name+"」的原版素材待核实，可选择参考动画。":"「"+entry.name+"」暂缺完整素材，可自行添加。")+
    (entry.id==item.hit.id?"":"\n弹窗资源编号 "+entry.id+"，保留识别到的设备编号 "+item.hit.id+"。");
  Get<Border>("ScanOptions").Background=Ink(ready?"#E2F6EF":"#FFF3DF");
  Label("ScanMatch").Foreground=Ink(ready?"#08745B":"#935408");
  Btn("Accept").Content=ready?"确认使用匹配的耳机":"确认使用所选设备";
 }
 void AcceptCandidate(){
  var item=Hits.SelectedItem as Candidate;if(item==null)return;
  try{
   var entry=item.entry;
   bool keepName=Shown("KeepScanName")&&Get<CheckBox>("KeepScanName").IsChecked==true;
   string name=entry!=null&&!keepName?entry.name:pendingName!=""?pendingName:"我的耳机";
   var candidate=new Pod(item.hit.id,name);
   bool reuse=CanKeepImages(candidate.Id)&&(entry==null||!entry.HasPopup||Get<CheckBox>("KeepScanArt").IsChecked==true);
   var prior=reuse?pieces.ToArray():null;
   ShowPage("");
   if(entry!=null){
    SelectItem(entry,!reuse);confirmed=candidate.Id;model.Text=candidate.Name;
    Label("Chosen").Text="开盖识别   ·   "+candidate.Id+(candidate.Id==entry.id?"":"   ·   素材 "+entry.id);
   }else Setup(candidate.Name,candidate.Id,"开盖识别   ·   "+candidate.Id);
   if(reuse){SetImages(prior);Label("Transfer").Text="已保留当前编辑的素材";if(entry!=null&&entry.HasPopup)FindOriginals(entry);}
   Buttons();
  }catch(Exception ex){Label("ResultNote").Text=ex.Message;}
 }
}
