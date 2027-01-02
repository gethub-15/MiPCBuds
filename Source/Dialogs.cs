using System;
using System.IO;
using System.Diagnostics;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using System.Windows.Input;

using System.Linq;
using System.Threading;
using System.Threading.Tasks;

internal partial class Studio {
 internal static string RestoreText(string saved){
  return (saved==null?"本次没有保存备份。若没有之前的完整 ZIP，将无法用助手恢复当前适配。":"完整备份已保存并校验。\n"+saved)+
   "\n\n恢复后，自定义弹窗和已添加的扩展型号将停用，摄像头状态提示也将恢复原厂行为。管家目录中的弹窗图片和原厂组件副本会保留，恢复后可查看或删除。";
 }
 static TextBlock DialogText(string value,double size,string color,bool bold){
  return new TextBlock{Text=value,FontSize=size,TextWrapping=TextWrapping.Wrap,Foreground=Ink(color),
   FontWeight=bold?FontWeights.Bold:FontWeights.Normal,LineHeight=size+9};
 }
 internal Window MakeDialog(string title,string text,string accept,bool warn,bool info){
  var area=Work();
  double width=Math.Min(478,Math.Min(area.Width-8,Math.Max(280,win.ActualWidth-8)));
  double limit=Math.Min(area.Height-18,Math.Max(255,win.ActualHeight-14));
  var w=new Window{
   Owner=win,Title=title,WindowStyle=WindowStyle.None,AllowsTransparency=true,Background=Brushes.Transparent,
   ShowInTaskbar=false,ResizeMode=ResizeMode.NoResize,SizeToContent=SizeToContent.Height,
   Width=width,MaxHeight=limit,WindowStartupLocation=WindowStartupLocation.CenterOwner,FontFamily=win.FontFamily,
   FontSize=14,UseLayoutRounding=true,SnapsToDevicePixels=true
  };
  w.Resources[typeof(System.Windows.Controls.Primitives.ScrollBar)]=win.FindResource(typeof(System.Windows.Controls.Primitives.ScrollBar));
  var card=new Border{CornerRadius=new CornerRadius(19),Padding=new Thickness(width<370?15:23,20,width<370?15:23,21),
   Margin=new Thickness(13),Background=Brushes.White,BorderThickness=new Thickness(1),BorderBrush=Ink("#E0E7F7"),
   Effect=new DropShadowEffect{BlurRadius=20,ShadowDepth=3,Opacity=.21,Color=Color.FromRgb(36,55,99)}};
  w.Content=card;
  var grid=new Grid();
  card.Child=grid;
  grid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
  grid.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star)});
  grid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
  var header=new DockPanel{Margin=new Thickness(0,0,0,15)};
  var icon=new Border{CornerRadius=new CornerRadius(12),Background=Ink(warn?"#FFF1E5":"#EBF1FF"),Height=40,Width=40,Margin=new Thickness(0,0,12,0)};
  var graphic=new System.Windows.Shapes.Path{
   Data=Geometry.Parse(warn?"M12,2 L22,20 Q22.4,21 21,21 H3 Q1.6,21 2,20 Z M12,9 L12,13 M12,17 V17.1":
     info?"M3,12 L9,18 L21,5":"M12,2 L21,6 V12 Q21,18 12,22 Q3,18 3,12 V6 Z M8.2,12 L11,15 L16,9"),
   Stroke=Ink(warn?"#D56A19":"#345FED"),StrokeThickness=2,StrokeStartLineCap=PenLineCap.Round,
   StrokeEndLineCap=PenLineCap.Round,StrokeLineJoin=PenLineJoin.Round
  };
  icon.Child=new Viewbox{Child=graphic,Width=22,Height=22};
  header.Children.Add(icon);
  var heading=DialogText(title,width<375?17:19,"#17243D",true);heading.VerticalAlignment=VerticalAlignment.Center;
  header.Children.Add(heading);grid.Children.Add(header);
  header.MouseLeftButtonDown+=(s,e)=>{if(e.LeftButton==MouseButtonState.Pressed)w.DragMove();};
  var body=new ScrollViewer{Template=(ControlTemplate)win.FindResource("OverlayScroll"),
   HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
   Focusable=false,Content=DialogText(text,14,"#445574",false),Padding=new Thickness(0,0,15,0)};
  Grid.SetRow(body,1);grid.Children.Add(body);
  var actions=new Grid{Margin=new Thickness(0,21,0,0)};
  Grid.SetRow(actions,2);grid.Children.Add(actions);
  if(!info)actions.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
  actions.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1.35,GridUnitType.Star)});
  var next=new Button{Name="ConfirmAction",Style=(Style)win.FindResource("Primary"),Content=accept,Padding=new Thickness(7,5,7,5),FontSize=14};
  if(warn)next.Background=Ink("#C4473E");
  if(!info)Grid.SetColumn(next,1);
  next.Click+=(s,e)=>w.DialogResult=true;
  Button target=next;
  if(!info){
   var cancel=new Button{Name="CancelAction",Content="取消",Style=(Style)win.FindResource("Btn"),Margin=new Thickness(0,0,10,0),IsCancel=true};
   cancel.Click+=(s,e)=>{if(w.IsVisible)w.DialogResult=false;};
   actions.Children.Add(cancel);target=cancel;
  }else w.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape){e.Handled=true;w.Close();}};
  actions.Children.Add(next);
  w.ContentRendered+=(s,e)=>{if(w.IsVisible)target.Focus();};
  return w;
 }
 internal bool? Modal(Func<bool?> open){
  var behind=(UIElement)win.Content;var previous=behind.Effect;double opacity=behind.Opacity;
  try{
   behind.Effect=new BlurEffect{Radius=9,KernelType=KernelType.Gaussian,RenderingBias=RenderingBias.Performance};
   behind.Opacity=.73;
   return open();
  }finally{behind.Effect=previous;behind.Opacity=opacity;}
 }
 internal bool Confirm(string text,string title,string accept="确认",bool warn=false){
  return Modal(MakeDialog(title,text,accept,warn,false).ShowDialog)==true;
 }
 void Inform(string title,string text){
  Modal(MakeDialog(title,text,"知道了",false,true).ShowDialog);
 }
 internal const string ExitPrompt="写入前需退出小米电脑管家。请先保存工作并完成文件传输。\n\n助手会先尝试托盘菜单中的“退出”。如果仍在后台运行，会再次询问，不会自动强制结束。";
 internal const string ManualExit="请在任务栏右下角展开隐藏图标，右键小米电脑管家，选择“退出”。\n\n退出后点击“重新检查”。如果还有相关进程，本次不会写入。";
 internal bool WaitForExit(Func<string[]> pending,bool forced=false){
  var wait=MakeDialog(forced?"正在确认进程已退出":"正在退出小米电脑管家",
   forced?"正在复查相关进程，确认退出后将继续操作。":"正在尝试正常退出并检查后台进程。停止等待会取消本次写入。",
   "停止等待",false,true);
  var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(250)};
  var watch=Stopwatch.StartNew();
  bool finished=false;int clear=0;
  timer.Tick+=(s,e)=>{
   try{
    clear=pending().Length==0?clear+1:0;
    if(clear<3&&watch.ElapsedMilliseconds<(forced?3800:6500))return;
    finished=true;
   }catch{finished=true;}
   timer.Stop();wait.Close();
  };
  wait.Closed+=(s,e)=>timer.Stop();wait.Loaded+=(s,e)=>timer.Start();
#if TEST
  wait.Opacity=0;wait.ShowActivated=false;
#endif
  try{Modal(wait.ShowDialog);return finished;}finally{timer.Stop();}
 }
 internal enum Choice {Cancel,Manual,End}
 internal Window ExitOptions(ManagerExit.Target[] remaining,Action<Choice> select){
  var text="正常退出未完成。以下进程仍在运行，已核对安装路径和当前会话。\n\n"+
   String.Join("\n",remaining.Select(t=>t.Label))+
   "\n\n强制结束会中断文件传输和设备协同，未保存的内容可能丢失。确认退出后才会继续写入。";
  var w=MakeDialog("管家仍在后台运行",text,"强制结束",true,false);
  var grid=(Grid)((Border)w.Content).Child;
  var actions=(Grid)grid.Children[2];
  actions.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
  actions.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
  var manual=new Button{Name="ManualExit",Content="我来手动退出",Style=(Style)win.FindResource("Quiet"),Foreground=Ink("#3159DB"),Margin=new Thickness(0,7,0,0)};
  Grid.SetRow(manual,1);Grid.SetColumnSpan(manual,2);actions.Children.Add(manual);
  manual.Click+=(s,e)=>{select(Choice.Manual);w.DialogResult=false;};
  return w;
 }
 Choice ChooseExit(ManagerExit.Target[] targets){
  var choice=Choice.Cancel;
  var prompt=ExitOptions(targets,value=>choice=value);
  return Modal(prompt.ShowDialog)==true?Choice.End:choice;
 }
 bool NormalExit(ManagerExit.Target[] initial){
  var stop=new CancellationTokenSource();
  Task task=Task.Run(()=>{try{ManagerExit.Normal(initial,stop.Token);}catch{ /* Let the user choose a fallback. */ }});
  try{return WaitForExit(ManagerExit.Pending);}
  finally{stop.Cancel();task.ContinueWith(t=>stop.Dispose(),TaskScheduler.Default);}
 }
 internal static bool CheckExit(Func<ManagerExit.Target[]> scan,Func<bool> consent,
   Func<ManagerExit.Target[],bool> normal,Func<ManagerExit.Target[],Choice> choose,
   Action<ManagerExit.Target[]> end,Func<bool> wait,Func<string[],bool> manual){
  var first=scan();
  if(first.Length==0)return true;
  if(!consent()||!normal(first))return false;
  var left=scan();
  if(left.Length==0)return true;
  if(ManagerExit.SameBatch(first,left)){
   var choice=choose(left);
   if(choice==Choice.Cancel)return false;
   if(choice==Choice.End&&ManagerExit.SameBatch(left,scan())){
    end(left);
    if(!wait())return false;
   }
  }
  var final=scan();
  if(final.Length==0)return true;
  return manual(final.Select(t=>t.Label).ToArray())&&scan().Length==0;
 }
 bool PrepareWrite(){
  Manager.RequireVersion();
  Rules.Ok(Rules.Admin(),"请右键助手，选择“以管理员身份运行”。");
  bool rechecked=false;
  bool ready=CheckExit(ManagerExit.Scan,
   ()=>Confirm(ExitPrompt,"是否退出小米电脑管家？","退出并继续"),NormalExit,ChooseExit,
   ManagerExit.EndConfirmed,()=>WaitForExit(ManagerExit.Pending,true),
   names=>rechecked=Confirm(ManualExit+"\n\n仍在运行\n"+String.Join("\n",names),"请手动退出管家","重新检查"));
  if(!ready){
   if(rechecked)Inform("已暂停，未写入","仍未退出\n"+String.Join("\n",ManagerExit.Pending())+"\n\n请先手动退出这些进程，再重试。");
   return false;
  }
  Manager.RequireVersion();Rules.NeedExit();return true;
 }
}
