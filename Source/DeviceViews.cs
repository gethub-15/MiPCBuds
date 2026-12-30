using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

internal partial class Studio {
 sealed class Inspection {
  internal Pod pod;
  internal string role;
  internal bool hasStates;
  internal Func<string,byte[]> picture;
  public string Label {get{return pod.Name+"   ·   "+role+"   ·   "+pod.Id;}}
 }
 static readonly string[] stateFiles={"find.gif","reset.gif","linking.gif","linkon.gif"};
 static readonly string[] stateNames={"开盖","待配对","连接中","已连接"};
 readonly DispatcherTimer playback=new DispatcherTimer();
 List<BitmapSource> slides;
 List<int> intervals;
 int slide;
 Pod draftPod;
 Profile pendingProfile;
 bool viewOnly;
 ListBox Picker {get{return Get<ListBox>("InspectPicker");}}
 WrapPanel States {get{return Get<WrapPanel>("StateButtons");}}
 void InitDeviceViews(){
  Bind("BaseDetails",()=>{if(store!=null)InstalledDetails(store.BasePod);});
  Bind("DraftDetails",()=>{if(draftPod!=null)ShowDetails(Single(draftPod,gif,"待添加"),"当前编辑内容");});
  Bind("Playback",()=>{
   if(slides==null||slides.Count<2)return;
   if(playback.IsEnabled){playback.Stop();Btn("Playback").Content="播放";}
   else{ShowSlide((slide+1)%slides.Count);Btn("Playback").Content="暂停";}
  });
  pods.AddHandler(Button.ClickEvent,new RoutedEventHandler((s,e)=>{
   var button=e.OriginalSource as Button;
   if(button==null||(button.Tag as string)!="DeviceDetails")return;
   var item=button.DataContext as Pod;
   if(store!=null&&item!=null){e.Handled=true;InstalledDetails(item);}
  }));
  for(int i=0;i<stateNames.Length;i++){
   int index=i;
   var b=new Button{Content=stateNames[i],Style=(Style)win.FindResource("Quiet"),MinHeight=28,
    Padding=new Thickness(10,4,10,4),Margin=new Thickness(0,0,5,3)};
   b.Click+=(s,e)=>ShowState(index);
   States.Children.Add(b);
  }
  Picker.SelectionChanged+=(s,e)=>{
   var item=Picker.SelectedItem as Inspection;if(item==null)return;
   Label("InspectTitle").Text=item.pod.Name;
   Label("InspectCode").Text=item.role+"   ·   编号 "+item.pod.Id+"   ·   协议 V"+item.pod.V;
   Visible("StateButtons",item.hasStates);
   Visible("StateFile",viewOnly&&item.hasStates);
   ShowState(0);
  };
  playback.Tick+=(s,e)=>{if(slides!=null)ShowSlide((slide+1)%slides.Count);};
  win.Closed+=(s,e)=>ClearInspection();
 }
 Pod ExistingPod {
  get{
   if(store==null||confirmed=="")return null;
   return store.BasePod.Id==confirmed?store.BasePod:store.pods.FirstOrDefault(p=>p.Id==confirmed);
  }
 }
 void UpdateDraftRow(){
  if(draftPod!=null&&(draftPod.Id!=confirmed||draftPod.Name!=currentName||added))draftPod=null;
  Visible("DraftRow",draftPod!=null&&ExistingPod==null);
  if(draftPod!=null)Label("DraftTitle").Text=draftPod.Name+"   ·   "+(gif==null?"待选择素材":"待添加");
 }
 void SizeDeviceCard(bool small){
  var art=Get<Border>("InspectArt");
  Grid.SetRow(art,small?1:0);Grid.SetColumn(art,small?0:1);
  Grid.SetColumnSpan(art,small?2:1);
  Grid.SetColumnSpan(Get<StackPanel>("InspectMeta"),small?2:1);
  art.Margin=small?new Thickness(0,10,0,0):new Thickness(12,0,0,0);
 }
 void ClearInspection(){
  StopSlides();Picker.Items.Clear();
  pendingProfile=null;pendingZip=expectedLocal=expectedContents=null;viewOnly=false;
 }
 void StopSlides(){
  playback.Stop();Visible("Playback",false);slides=null;intervals=null;
  Get<Image>("InspectImage").Source=null;
 }
 void ShowSlide(int index){
  slide=index;Get<Image>("InspectImage").Source=slides[index];
  if(slides.Count>1){playback.Interval=TimeSpan.FromMilliseconds(intervals[index]);playback.Start();}
 }
 void ShowState(int index){
  var item=Picker.SelectedItem as Inspection;if(item==null)return;
  StopSlides();
  for(int i=0;i<States.Children.Count;i++){
   var b=(Button)States.Children[i];
   b.Background=Ink(i==index?"#365FE6":"#FFFFFF");
   b.Foreground=Ink(i==index?"#FFFFFF":"#36539D");
  }
  Label("StateFile").Text=stateNames[index]+"素材   ·   "+stateFiles[index];
  var empty=Label("InspectEmpty");empty.Text="";
  var format=Label("InspectFormat");
  try{
   var bytes=item.picture(stateFiles[index]);
   if(bytes==null){
    empty.Text="暂无预览";format.Text="未附带弹窗素材";return;
   }
   DecodePreview(bytes,out slides,out intervals);
   ShowSlide(0);Visible("Playback",slides.Count>1);Btn("Playback").Content="暂停";
   format.Text=(slides.Count>1?"GIF 动画  ·  "+slides.Count+" 帧":"静态图")+"   ·   150 × 150 像素   ·   "+Math.Ceiling(bytes.Length/1024d)+" KB";
  }catch(Exception){
   StopSlides();empty.Text="无法预览";format.Text=stateNames[index]+"素材缺失或无法读取";
  }
 }
 static Inspection Single(Pod pod,byte[] image,string role){
  return new Inspection{pod=pod,role=role,picture=f=>image};
 }
 void InstalledDetails(Pod pod){
  string dir=store.Dir(pod);
  ShowDetails(new Inspection{pod=pod,hasStates=true,role=pod==store.BasePod?"基础适配":"扩展型号",
   picture=name=>Rules.Read(Path.Combine(dir,name))},"已添加到小米电脑管家 "+Manager.Target);
 }
 void ShowDetails(Inspection item,string sourceText){
  Present("耳机详情",sourceText,"弹窗预览",new[]{item},null,null,null,true);
 }
 internal void PreviewProfile(Profile profile,string file){
  pendingProfile=profile;
  bool installed=store!=null&&(store.BasePod.Id==profile.Pod.Id||store.pods.Any(p=>p.Id==profile.Pod.Id));
  Present("导入耳机信息",Path.GetFileName(file),"单个型号  ·  .buds",new[]{Single(profile.Pod,profile.Gif,"耳机信息")},
   installed?"该编号已安装。导入只会载入编辑区，已安装的配置保持不变。":isFactory?"导入后可在主页编辑和预览。添加到管家前需先导入完整配置。":profile.Gif==null?"导入后请先选择弹窗素材，再添加到电脑管家。":"确认后将替换当前编辑内容，点击“添加到电脑管家”后才会写入。",null,"确认导入",false);
 }
 void ShowArchive(Snapshot archive,SnapshotPlan plan,string file){
  var items=new List<Inspection>();
  if(archive.BasePod!=null)items.Add(new Inspection{pod=archive.BasePod,hasStates=true,role="基础适配",picture=f=>archive.pics[f]});
  foreach(var p in archive.profiles){var item=Single(p.Pod,p.Gif,"扩展型号");item.hasStates=true;items.Add(item);}
  string summary=items.Count==0?"仅含控制中心配置":items.Count+" 款耳机"+(archive.control!=null?"  ·  含控制中心配置":"");
  Present("导入完整配置",Path.GetFileName(file)+"   ·   "+summary,"小米电脑管家 "+Manager.Target+"   ·   组件校验通过",items,
   plan.Identical?"当前配置与文件一致，无需重复导入。":"确认导入后将保留已验证的原厂组件副本，以便以后恢复原厂。",
   plan.Identical?null:"导入后将注入修改过的DLL，无法通过原厂数字签名验证。",
   plan.Identical?null:plan.NeedsBackup?"备份当前配置并导入":"确认导入",false);
  Btn("ApplyBackup").IsEnabled=Rules.Admin()&&!plan.Identical;
  if(!Rules.Admin()&&!plan.Identical)Btn("ApplyBackup").Content="请以管理员身份重新打开后导入";
 }
 void Present(string title,string file,string build,IEnumerable<Inspection> items,string note,string warning,string action,bool details){
  viewOnly=details;
  Label("ImportTitle").Text=title;Label("BackupName").Text=file;Label("BackupBuild").Text=build;
  StopSlides();Picker.Items.Clear();foreach(var item in items)Picker.Items.Add(item);
  bool any=Picker.Items.Count>0;
  Visible("InspectPicker",Picker.Items.Count>1);
  Visible("InspectArt",any);Visible("InspectCode",any);Visible("InspectFormat",any);
  if(!any){Visible("StateButtons",false);Visible("StateFile",false);}
  if(any)Picker.SelectedIndex=0;else Label("InspectTitle").Text="控制中心配置";
  Visible("InfoCard",note!=null);Label("RestoreInfo").Text=note??"";
  Visible("WarningCard",warning!=null);Label("RestoreWarning").Text=warning??"";
  Visible("ApplyBackup",action!=null);Btn("ApplyBackup").Content=action;Btn("ApplyBackup").IsEnabled=action!=null;
  Btn("CancelBackup").Content=action==null?"返回主页":"取消";
  ShowPage("SnapshotPanel");
 }
}
