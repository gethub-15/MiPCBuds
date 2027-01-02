using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using System.Windows.Input;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;

internal partial class Studio {
 internal readonly byte[][] pieces=new byte[4][];
 byte[][] independent;
 byte[][] originals=new byte[4][];
 CancellationTokenSource originalRequest;
 int selected;
 bool editing,busy,loadedInstalled;
 ModelEntry chosen,material;
 CancellationTokenSource request;
 internal TextBox Query{get{return Get<TextBox>("Query");}}
 ListBox ResultsList{get{return Get<ListBox>("SearchList");}}
 CheckBox Same{get{return Get<CheckBox>("ShareAll");}}
 bool Complete{get{return pieces.All(b=>b!=null);}}
 sealed class ReferenceChoice {
  internal readonly ModelEntry entry;
  internal ReferenceChoice(ModelEntry value){entry=value;}
  public string Title{get{return entry==null?"不借用参考动画":entry.Title;}}
  public string Detail{get{return entry==null?"尝试获取本款动画，也可自行添加":entry.Codes;}}
  public string Caption{get{return entry==null?"选择参考动画":entry.Title;}}
  public override string ToString(){return Title;}
 }
 sealed class Tile {
  internal Image img=new Image{Width=120,Height=113,Stretch=Stretch.Uniform};
  internal TextBlock hint=new TextBlock{HorizontalAlignment=HorizontalAlignment.Center,FontSize=12,Foreground=Ink("#687B9C")};
  internal Button restore;
  internal List<BitmapSource> demoFrames;
  internal List<int> demoTimes;
  internal Button button;
  internal List<BitmapSource> frames;
  internal List<int> times;
  internal int index;
  internal DateTime next;
 }
 Tile[] tiles=new Tile[4];
 readonly DispatcherTimer animate=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(16)};
 bool OfferSync{get{return !busy&&pieces[0]!=null&&(loadedInstalled||Modified(0))&&!Modified(3)&&(pieces[3]==null||!pieces[0].SequenceEqual(pieces[3]));}}
 internal bool Modified(int i){
  return pieces[i]!=originals[i]&&(pieces[i]==null||originals[i]==null||!pieces[i].SequenceEqual(originals[i]));
 }
 internal void RestoreTile(int i){
  if(!Modified(i))return;
  CancelFetch();
  var next=pieces.ToArray();next[i]=originals[i];
  Same.IsChecked=false;independent=null;selected=i;
  Render(next);Label("Transfer").Foreground=Ink("#08745B");
  Label("Transfer").Text="已恢复「"+stateNames[i]+"」"+(next[i]==null?"的空白状态":"原始素材");
 }
 Button RevertButton(int i){
  var path=new System.Windows.Shapes.Path{
   Data=Geometry.Parse("M1,6 V1 M1,6 H6 M1,6 A7,7 0 1 1 2,12"),
   Stroke=Ink("#3159DB"),StrokeThickness=1.8,StrokeStartLineCap=PenLineCap.Round,
   StrokeEndLineCap=PenLineCap.Round,StrokeLineJoin=PenLineJoin.Round
  };
  var b=new Button{Content=new Viewbox{Width=15,Height=15,Child=path},Width=29,Height=29,MinHeight=29,
    Margin=new Thickness(0,0,10,10),Padding=new Thickness(6),Style=(Style)win.FindResource("Btn"),
    HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Bottom,Background=Ink("#E1EAFF")};
  b.Click+=(s,e)=>{e.Handled=true;RestoreTile(i);};return b;
 }
 static void LoadDemo(Tile tile,int i){
  using(var resource=typeof(Studio).Assembly.GetManifestResourceStream("Demo."+stateFiles[i]))
  using(var buffer=new MemoryStream()){
   resource.CopyTo(buffer);DecodePreview(buffer.ToArray(),out tile.demoFrames,out tile.demoTimes);
  }
 }
 static void Advance(IEnumerable<Tile> clips){
  var now=DateTime.UtcNow;
  foreach(var t in clips)if(t.frames!=null&&t.frames.Count>1&&now>=t.next){
   t.index=(t.index+1)%t.frames.Count;t.img.Source=t.frames[t.index];t.next=now.AddMilliseconds(t.times[t.index]);
  }
 }
 void InitEditor(){
  Get<ContentControl>("WelcomeArt").Content=Load("Art.xaml");
  foreach(int j in new[]{0,2,3,1}){
   int i=j;var t=tiles[i]=new Tile();
   var block=new StackPanel();
   block.Children.Add(new TextBlock{Text=stateNames[i],FontWeight=FontWeights.SemiBold,HorizontalAlignment=HorizontalAlignment.Center});
   LoadDemo(t,i);
   block.Children.Add(t.img);
   var button=t.button=new Button{Content=block,AllowDrop=true,Style=(Style)win.FindResource("Btn"),Margin=new Thickness(4),Padding=new Thickness(2,5,2,5),ToolTip="替换"+stateNames[i]+"素材"};
   button.Click+=(s,e)=>Pick(i);
   button.PreviewDragOver+=(s,e)=>{e.Effects=FileDrop(e)==null?DragDropEffects.None:DragDropEffects.Copy;e.Handled=true;};
   button.Drop+=(s,e)=>{e.Handled=true;var f=FileDrop(e);if(f!=null)ImportAt(f,i);};
   var layer=new Grid();layer.Children.Add(button);
   t.restore=RevertButton(i);layer.Children.Add(t.restore);
   Get<UniformGrid>("Cards").Children.Add(layer);
  }
  animate.Tick+=(s,e)=>{
   if(page!=""||!win.IsVisible||win.WindowState==WindowState.Minimized)return;
   Advance(tiles);
  };
  win.Closed+=(s,e)=>{animate.Stop();CancelFetch();CancelOriginals();};
  Bind("ClearQuery",ClearEditor);
  Bind("SyncConnected",()=>{
   if(busy||pieces[0]==null||Modified(3))return;
   var next=pieces.ToArray();next[3]=next[0];selected=3;
   Render(next);Label("Transfer").Text="已同步到「已连接」，请应用配置";
  });
  Bind("EditName",()=>{model.Focus();model.SelectAll();});
  Query.TextChanged+=(s,e)=>{if(!editing&&!Query.IsReadOnly)RefreshList();};
  Query.GotKeyboardFocus+=(s,e)=>{if(!Query.IsReadOnly)RefreshList();};
  Query.PreviewMouseLeftButtonDown+=(s,e)=>{
   if(Query.IsReadOnly){e.Handled=true;ResetSearch();}else RefreshList();
  };
  Query.PreviewKeyDown+=(s,e)=>{
   if(Query.IsReadOnly){
    if(e.Key==Key.Enter||e.Key==Key.Down||e.Key==Key.Space){ResetSearch();e.Handled=true;}
    return;
   }
   if(e.Key==Key.Down&&!Shown("Drop")){RefreshList();e.Handled=true;return;}
   if((e.Key==Key.Enter||e.Key==Key.Down)&&Shown("Drop")&&ResultsList.Items.Count>0){ResultsList.SelectedIndex=0;e.Handled=true;}
  };
  win.PreviewMouseDown+=(s,e)=>{if(Shown("Drop")&&!Get<Border>("SearchField").IsMouseOver&&!Get<Border>("Drop").IsMouseOver)CloseList();};
  win.Deactivated+=(s,e)=>CloseList();
  Query.LostKeyboardFocus+=(s,e)=>win.Dispatcher.BeginInvoke(new Action(()=>{if(!Query.IsKeyboardFocusWithin&&!ResultsList.IsKeyboardFocusWithin&&!Get<Border>("Drop").IsMouseOver)CloseList();}));
  ResultsList.SelectionChanged+=(s,e)=>{var item=ResultsList.SelectedItem as ModelEntry;if(item!=null&&!editing)SelectItem(item);};
  Get<ComboBox>("Refs").SelectionChanged+=(s,e)=>{
   var list=Get<ComboBox>("Refs");if(editing||list.SelectedIndex<0||chosen==null)return;
   var choice=(ReferenceChoice)list.SelectedItem;
   Fetch(choice.entry??chosen);
  };
  Same.Click+=(s,e)=>{
   CancelFetch();
   if(Same.IsChecked==true){
    independent=pieces.ToArray();Label("Transfer").Foreground=Ink("#3057B7");
    var image=pieces[selected]??pieces.FirstOrDefault(x=>x!=null);
    if(image!=null){Render(Enumerable.Repeat(image,4).ToArray());Label("Transfer").Text="已将所选素材应用于四段";}else{Label("Transfer").Text="选择一张图片或一段动画即可应用于四段";Buttons();}
   }else if(independent!=null){Render(independent);independent=null;Label("Transfer").Text="已恢复分段编辑";}
  };
  ((System.Windows.Documents.Hyperlink)win.FindName("ManualLink")).Click+=(s,e)=>{
   if(material!=null)Browse(material.files.Length>0?material.Github:material.urls.FirstOrDefault()??"https://github.com/gethub-15/MiBuds");
  };
  model.TextChanged+=(s,e)=>{if(!editing){currentName=model.Text.Trim();Buttons();}};
  Render(new byte[4][]);CloseList();
 }
 void CloseList(){
  Visible("Drop",false);
  if(previousQuery!=null){
   editing=true;Query.IsReadOnly=true;Query.Text=previousQuery;previousQuery=null;
   Visible("SelectedPanel",true);Visible("Watermark",false);editing=false;Buttons();
  }
  Visible("Welcome",!Shown("SelectedPanel"));
 }
 void RefreshList(){
  if(Query.IsReadOnly)return;
  Visible("Drop",true);Visible("Welcome",false);
  var items=ModelEntry.Search(Query.Text).ToList();
  ResultsList.ItemsSource=items;
  Visible("Watermark",Query.Text=="");Visible("Matches",true);
  Visible("SearchList",items.Count>0);Visible("SelectedPanel",false);
  Label("Matches").Text=items.Count==0?"没有匹配项，可使用下方开盖识别。":items.Count+" 条结果   ·   按配色和地区选择";
  GuideState();
  if(items.Count>0)ResultsList.ScrollIntoView(items[0]);
 }
 string previousQuery;
 void ClearEditor(){
  Get<ComboBox>("Refs").IsDropDownOpen=false;
  pendingName=PrepModel.Text="";
  Hits.ItemsSource=null;
  Setup("","","");
  Keyboard.ClearFocus();
 }
 void ResetSearch(){
  if(Query.IsReadOnly)previousQuery=Query.Text;
  editing=true;Query.IsReadOnly=false;Query.Clear();editing=false;
  Query.Focus();RefreshList();
 }
 internal void SelectItem(ModelEntry row,bool fetch=true){
  Setup(row.name,row.Legacy?"":row.Code,row.Title+"   ·   "+row.Code);
  editing=true;chosen=row;Query.Text=row.Title;Query.ToolTip=row.Title;
  Label("Chosen").Text=row.Codes;
  var refs=Get<ComboBox>("Refs");refs.Items.Clear();
  if(row.refs.Length>0){
   refs.Items.Add(new ReferenceChoice(null));
   foreach(string code in row.refs)refs.Items.Add(new ReferenceChoice(ModelEntry.All.Single(i=>i.id==code)));
   refs.SelectedIndex=0;
  }
  Visible("Refs",row.refs.Length>0);
  string warning=(row.Legacy?"旧款编号仅供选图，需开盖识别真实快连编号。":"")+row.note;
  if(row.refs.Length>0){
   warning=(row.note.Contains("G10")?"仅白色引导图相同，四段动画待核实。":row.kind.Contains("系统有回退")?"部分系统可回退，原包是否一致待核实。":"本款配色和动画待核实。")+"借用动画不会更改设备编号。";
  }
  Label("Caution").ToolTip=row.note;
  Label("Caution").Text=warning;Visible("Caution",warning!="");editing=false;if(fetch)Fetch(row);
 }
 void Setup(string name,string code,string title){
  bool picked=name!="";
  previousQuery=null;CancelFetch();editing=true;
  chosen=material=null;loadedInstalled=false;draftPod=null;
  confirmed=code;currentName=model.Text=name;source=title;
  Query.IsReadOnly=picked;Query.Text=name;Query.ToolTip=picked?name:null;
  ResultsList.ItemsSource=null;Get<ComboBox>("Refs").Items.Clear();
  Visible("Drop",false);Visible("Welcome",!picked);Visible("Watermark",!picked);
  Label("Chosen").Text=title;Label("Transfer").Text=Label("Caution").Text="";
  Label("Caution").ToolTip=null;
  Visible("Refs",false);Visible("Caution",false);Visible("ManualHelp",false);
  Visible("SearchList",false);Visible("Matches",false);Visible("SelectedPanel",picked);
  editing=false;SetImages(new byte[4][]);
 }
 void CancelFetch(){
  if(request!=null){request.Cancel();request=null;}
  busy=false;Visible("ManualHelp",false);
 }
#if TEST
 internal Func<string,int,CancellationToken,Task<byte[]>> MaterialFetch=Download.Read;
#else
 static readonly Func<string,int,CancellationToken,Task<byte[]>> MaterialFetch=Download.Read;
#endif
 void Fetch(ModelEntry row){
  material=row;
  SetImages(new byte[4][]);
  LoadMaterials((token,report)=>row.Get(token,report,MaterialFetch));
 }
 async void LoadMaterials(Func<CancellationToken,Action<string>,Task<byte[][]>> load,bool custom=false){
  CancelFetch();var owner=request=new CancellationTokenSource();busy=true;
  Label("Transfer").Text="正在准备四段素材…";Buttons();
  Label("Transfer").Foreground=Ink("#3057B7");
  var progress=new Progress<string>(s=>{if(request==owner)Label("Transfer").Text=s;});
  string last="";
  try{
   var data=await Task.Run(()=>load(owner.Token,s=>{last=s;((IProgress<string>)progress).Report(s);}));
   if(owner!=request)return;
   Label("Transfer").Foreground=Ink(data==null?"#A05212":"#08745B");
   Label("Transfer").Text=last;
   Visible("ManualHelp",data==null&&material!=null&&material.files.Length>0);
   if(data!=null){SetImages(data,!custom);}
  }catch(Exception e){if(owner==request){Label("Transfer").Foreground=Ink("#A05212");Label("Transfer").Text="导入失败，"+e.Message;}}
  finally{
   if(owner==request){request=null;busy=false;Buttons();}
   owner.Dispose();
  }
 }
 internal void SetImages(byte[][] images,bool remember=true){
  if(remember){CancelOriginals();originals=images.ToArray();}
  Same.IsChecked=false;independent=null;selected=0;Render(images);
 }
 void CancelOriginals(){
  if(originalRequest!=null){originalRequest.Cancel();originalRequest=null;}
 }
 // On edit, locate the original for undo without replacing a user's saved images.
 async void FindOriginals(ModelEntry modelEntry){
  if(modelEntry==null||modelEntry.files.Length==0)return;
  CancelOriginals();var active=originalRequest=new CancellationTokenSource();
  var before=pieces.ToArray();
  Label("Transfer").Text="已载入本机素材，正在核对原始弹窗…";
  try{
   var baseline=await Task.Run(()=>modelEntry.Get(active.Token,t=>{},MaterialFetch));
   if(active!=originalRequest)return;
   if(baseline==null)throw new IOException();
   originals=baseline;loadedInstalled=false;RefreshReverts();Buttons();
   if(before.SequenceEqual(pieces))Label("Transfer").Text="已载入本机素材，修改过的卡片可单独恢复";
  }catch(Exception){
   if(active==originalRequest&&before.SequenceEqual(pieces))Label("Transfer").Text="已载入本机素材，暂未取到原包。本次修改可恢复到载入时。";
  }finally{if(originalRequest==active)originalRequest=null;active.Dispose();}
 }
 void RefreshReverts(){
  for(int i=0;i<4;i++){
   var t=tiles[i];
   t.restore.Visibility=Modified(i)?Visibility.Visible:Visibility.Collapsed;
   t.restore.ToolTip=originals[i]==null?"清除这段自定义素材":"恢复「"+stateNames[i]+"」原始素材";
   System.Windows.Automation.AutomationProperties.SetName(t.restore,(string)t.restore.ToolTip);
  }
 }
 void Render(byte[][] images){
  animate.Stop();
  var decoded=new Dictionary<byte[],Tile>();
  for(int i=0;i<4;i++){
   var t=tiles[i];var b=pieces[i]=images[i];t.index=0;t.frames=null;t.img.Source=null;
   t.button.ToolTip=b==null?"点击上传「"+stateNames[i]+"」素材":"替换「"+stateNames[i]+"」素材";
   t.img.Opacity=b==null?.78:1;
   t.button.Background=Ink(b==null?"#F2F6FF":"#F4F7FB");
   if(b==null){
    t.frames=t.demoFrames;t.times=t.demoTimes;t.img.Source=t.frames[0];
    t.next=DateTime.UtcNow.AddMilliseconds(t.times[0]);continue;
   }
   Tile prior;
   if(decoded.TryGetValue(b,out prior)){t.frames=prior.frames;t.times=prior.times;}
   else{DecodePreview(b,out t.frames,out t.times);decoded[b]=t;}
   t.img.Source=t.frames[0];t.next=DateTime.UtcNow.AddMilliseconds(t.times[0]);

  }
  if(tiles.Any(t=>t.frames!=null&&t.frames.Count>1))animate.Start();
  RefreshReverts();gif=Complete?pieces[0]:null;Buttons();
 }
 void Pick(int i){
  var d=new OpenFileDialog{Title="选择"+stateNames[i]+"素材",Filter="PNG、JPG、GIF 或四段 ZIP|*.png;*.jpg;*.jpeg;*.gif;*.zip"};
  if(Modal(()=>d.ShowDialog(win))==true)ImportAt(d.FileName,i);
 }
 internal void Import(string path){ImportAt(path,selected);}
 internal void ImportAt(string path,int index){
  try{
   if(Path.GetExtension(path).Equals(".zip",StringComparison.OrdinalIgnoreCase)){
    Rules.Real(path);Rules.Ok(new FileInfo(path).Length<=Animation.Limit,"ZIP 超过 24 MB。");
    LoadMaterials((token,report)=>{
     var pics=Animation.ConvertZip(File.ReadAllBytes(path),token,report);report("本地 ZIP  ·  已导入四段素材");return Task.FromResult(pics);
    },true);return;
   }
   var b=Picture.Prepare(path);selected=index;CancelFetch();Label("Transfer").Foreground=Ink("#08745B");
   var next=pieces.ToArray();next[selected]=b;
   Render(Same.IsChecked==true?Enumerable.Repeat(b,4).ToArray():next);
   Label("Transfer").Text="已替换"+(Same.IsChecked==true?"四段":stateNames[selected])+"素材";
  }catch(Exception e){Inform("无法导入素材",e.Message);}
 }
}
