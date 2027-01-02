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
 internal static readonly string[] stateNames={"发现","重置","连接中","已连接"};
 readonly DispatcherTimer playback=new DispatcherTimer();
 readonly List<Tile> inspectedTiles=new List<Tile>();
 System.Windows.Controls.Primitives.UniformGrid InspectGrid{get{return Get<System.Windows.Controls.Primitives.UniformGrid>("InspectArt");}}
 Pod draftPod;
 Profile pendingProfile;
 bool viewOnly;
 ListBox Picker {get{return Get<ListBox>("InspectPicker");}}
 void LoadInstalledEditor(Inspection row){
  if(row==null)return;
  try{
   var data=stateFiles.Select(n=>row.picture(n)).ToArray();
   foreach(var b in data)Picture.ValidateGif(b);
   ShowPage("");Setup(row.pod.Name,row.pod.Id,"已应用配置   ·   "+row.pod.Id);
   var entry=ModelEntry.ForId(row.pod.Id);
   if(entry!=null){Query.Text=entry.Title;Query.ToolTip=entry.Title;}
   loadedInstalled=true;SetImages(data);Label("Transfer").Text="已载入当前四段素材，可直接修改或重新应用";FindOriginals(entry);
  }catch(Exception e){Inform("无法载入当前配置",e.Message);}
 }
 void InitDeviceViews(){
  Bind("EditInstalled",()=>{if(viewOnly)LoadInstalledEditor(Picker.SelectedItem as Inspection);});
  Bind("BaseDetails",()=>{if(store!=null&&store.BasePod!=null)InstalledDetails(store.BasePod);});
  Bind("DraftDetails",()=>{if(draftPod!=null)ShowDetails(Multi(draftPod,pieces,"待添加"),"当前编辑内容");});
  pods.AddHandler(Button.ClickEvent,new RoutedEventHandler((s,e)=>{
   var button=e.OriginalSource as Button;
   if(button==null||store==null)return;
   var action=button.Tag as string;var item=button.DataContext as Pod;
   if(item==null||(action!="DeviceDetails"&&action!="ReloadEditor"))return;
   e.Handled=true;
   if(action=="ReloadEditor")LoadInstalledEditor(InstalledItem(item));
   else InstalledDetails(item);
  }));
  Picker.SelectionChanged+=(s,e)=>{
   var item=Picker.SelectedItem as Inspection;if(item==null)return;
   Label("InspectTitle").Text=item.pod.Name;
   Label("InspectCode").Text=item.role+"   ·   编号 "+item.pod.Id+"   ·   协议 V"+item.pod.V;
   ShowAllStates(item);
  };
  playback.Interval=TimeSpan.FromMilliseconds(16);
  playback.Tick+=(s,e)=>{
   if(!win.IsVisible||win.WindowState==WindowState.Minimized)return;
   Advance(inspectedTiles);
  };
  win.Closed+=(s,e)=>ClearInspection();
 }
 Pod ExistingPod {
  get{
   if(store==null||confirmed=="")return null;
   return store.BasePod!=null&&store.BasePod.Id==confirmed?store.BasePod:store.pods.FirstOrDefault(p=>p.Id==confirmed);
  }
 }
 void UpdateDraftRow(){
  if(draftPod!=null&&(draftPod.Id!=confirmed||draftPod.Name!=currentName))draftPod=null;
  Visible("DraftRow",draftPod!=null&&ExistingPod==null);
  if(draftPod!=null)Label("DraftTitle").Text=draftPod.Name+"   ·   "+(gif==null?"待选择素材":"待添加");
 }
 void ClearInspection(){
  StopSlides();Picker.Items.Clear();
  pendingProfile=null;pendingZip=expectedLocal=expectedContents=null;viewOnly=false;
 }
 void StopSlides(){
  playback.Stop();inspectedTiles.Clear();InspectGrid.Children.Clear();
 }
 void ShowAllStates(Inspection item){
  StopSlides();
  var cache=new Dictionary<string,Tile>();int loaded=0;
  foreach(int i in new[]{0,2,3,1}){
   var tile=new Tile();var block=new StackPanel();
   var frame=new Border{Background=System.Windows.Media.Brushes.White,CornerRadius=new CornerRadius(11),Margin=new Thickness(3),Padding=new Thickness(4,9,4,8),Child=block};
   var name=new TextBlock{Text=stateNames[i],HorizontalAlignment=HorizontalAlignment.Center,FontWeight=FontWeights.SemiBold,Foreground=Ink("#2449A8"),FontSize=13};
   block.Children.Add(name);
   var box=new Viewbox{MaxHeight=124,Stretch=System.Windows.Media.Stretch.Uniform};
   tile.img.Width=tile.img.Height=128;box.Child=tile.img;block.Children.Add(box);
   tile.hint.TextWrapping=TextWrapping.Wrap;tile.hint.TextAlignment=TextAlignment.Center;
   block.Children.Add(tile.hint);InspectGrid.Children.Add(frame);
   try{
    var bytes=item.picture(stateFiles[i]);
    if(bytes==null){tile.hint.Text="未附带素材";continue;}
    Tile prior;string key=Rules.Sha(bytes);
    if(cache.TryGetValue(key,out prior)){tile.frames=prior.frames;tile.times=prior.times;}
    else{DecodePreview(bytes,out tile.frames,out tile.times);cache[key]=tile;}
    tile.img.Source=tile.frames[0];tile.next=DateTime.UtcNow.AddMilliseconds(tile.times[0]);
    tile.hint.Text=tile.frames.Count+" 帧 · "+Math.Ceiling(bytes.Length/1024d)+" KB";
    inspectedTiles.Add(tile);loaded++;
   }catch(Exception){tile.hint.Text="无法读取";}
  }
  Label("InspectFormat").Text=loaded==4?"150 × 150 像素  ·  四段弹窗预览":loaded>0?"已读取 "+loaded+" / 4 段":item.hasStates?"未读取到可用素材":"此配置未附带素材";
  if(inspectedTiles.Any(t=>t.frames.Count>1))playback.Start();
 }
 static Inspection Multi(Pod pod,byte[][] images,string role){
  return new Inspection{pod=pod,role=role,hasStates=images!=null,picture=f=>images==null?null:images[Array.IndexOf(stateFiles,f)]};
 }
 Inspection InstalledItem(Pod pod){
  string dir=store.Dir(pod);
  return new Inspection{pod=pod,hasStates=true,role=pod==store.BasePod?"基础适配":"扩展型号",
   picture=name=>Rules.Read(Path.Combine(dir,name))};
 }
 void InstalledDetails(Pod pod){
  ShowDetails(InstalledItem(pod),"已添加到小米电脑管家 "+Manager.Target);
 }
 void ShowDetails(Inspection item,string sourceText){
  bool oldName=item.role=="扩展型号"&&PopupTitle.Custom(item.pod)&&Rules.Sha(Rules.Read(Path.Combine(folder,Snapshot.Ui)))==UIBack.Stock;
  Present("耳机详情",sourceText,"弹窗预览",new[]{item},oldName?"旧版配置尚未同步弹窗名称。请点「重新载入编辑」后再次应用，现有素材会保留。":null,null,null,true);
 }
 internal void PreviewProfile(Profile profile,string file){
  pendingProfile=profile;
  bool installed=store!=null&&(store.BasePod!=null&&store.BasePod.Id==profile.Pod.Id||store.pods.Any(p=>p.Id==profile.Pod.Id));
  Present("导入耳机信息",Path.GetFileName(file),"单个型号  ·  .buds",new[]{Multi(profile.Pod,profile.Images,"耳机信息")},
   installed?"该编号已安装。导入只会载入编辑区，已安装的配置保持不变。":profile.Gif==null?"导入后请先选择弹窗素材，再添加到电脑管家。":"确认后将替换当前编辑内容，点击“应用选定耳机配置”后才会写入。",null,"确认导入",false);
 }
 void ShowArchive(Snapshot archive,SnapshotPlan plan,string file){
  var items=new List<Inspection>();
  if(archive.BasePod!=null)items.Add(new Inspection{pod=archive.BasePod,hasStates=true,role="基础适配",picture=f=>archive.pics[f]});
  foreach(var p in archive.profiles){var item=Multi(p.Pod,p.Images,"扩展型号");item.hasStates=true;items.Add(item);}
  string summary=items.Count==0?"仅含控制中心配置":items.Count+" 款耳机"+(archive.control!=null?"  ·  含控制中心配置":"");
  if(archive.camera)summary+="  ·  已隐藏摄像头状态弹窗";
  else if(plan.before.camera)summary+="  ·  将恢复摄像头状态弹窗";
  Present("导入完整配置",Path.GetFileName(file)+"   ·   "+summary,"小米电脑管家 "+Manager.Target+"   ·   组件校验通过",items,
   plan.Identical?"当前配置与文件一致，无需重复导入。":"确认导入后将保留已验证的原厂组件副本，以便以后恢复原厂。",
   plan.Identical?null:"导入后会替换相应的管家组件，修改件不再保留原厂有效签名。",
   plan.Identical?null:plan.NeedsBackup?"备份当前配置并导入":"确认导入",false);
  Btn("ApplyBackup").IsEnabled=Rules.Admin()&&!plan.Identical;
  if(!Rules.Admin()&&!plan.Identical)Btn("ApplyBackup").Content="请以管理员身份重新打开后导入";
 }
 void Present(string title,string file,string build,IEnumerable<Inspection> items,string note,string warning,string action,bool details){
  viewOnly=details;Visible("EditInstalled",details&&items.Any(x=>x.role=="扩展型号"));
  Label("ImportTitle").Text=title;Label("BackupName").Text=file;Label("BackupBuild").Text=build;
  StopSlides();Picker.Items.Clear();foreach(var item in items)Picker.Items.Add(item);
  bool any=Picker.Items.Count>0;
  Visible("InspectPicker",Picker.Items.Count>1);
  Visible("InspectArt",any);Visible("InspectCode",any);Visible("InspectFormat",any);
  if(any)Picker.SelectedIndex=0;else Label("InspectTitle").Text="控制中心配置";
  Visible("InfoCard",note!=null);Label("RestoreInfo").Text=note??"";
  Visible("WarningCard",warning!=null);Label("RestoreWarning").Text=warning??"";
  Visible("ApplyBackup",action!=null);Btn("ApplyBackup").Content=action;Btn("ApplyBackup").IsEnabled=action!=null;
  Btn("CancelBackup").Content=action==null?"返回主页":"取消";
  ShowPage("SnapshotPanel");
 }
}
