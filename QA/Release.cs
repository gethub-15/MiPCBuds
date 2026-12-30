using System;
using System.Windows;
using System.Windows.Threading;
using System.Windows.Controls;
using System.Reflection;
class Verify {
 [STAThread]static int Main(){
  try{
   var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
   var assembly=Assembly.LoadFrom(@"dist\BudsStudio-v1.1.exe");
   var type=assembly.GetType("Studio",true);
   var s=Activator.CreateInstance(type,true);
   var win=(Window)type.GetField("win",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(s);
   win.Opacity=0;win.ShowInTaskbar=win.ShowActivated=false;win.Show();
   win.Dispatcher.Invoke(new Action(()=>{}),DispatcherPriority.ApplicationIdle);
   string code=((TextBox)win.FindName("Device")).Text;
   Console.WriteLine("release: "+win.Title+" / "+code+" / "+((TextBlock)win.FindName("Count")).Text);
   if(win.Title!="Buds Studio v1.1"||code!=""||((Button)win.FindName("Apply")).IsEnabled||!((Button)win.FindName("Scan")).IsEnabled)throw new Exception("release init");
   foreach(int w in new[]{396,480,556,570,750,770,800,904,1120}){
    win.Width=w;win.Height=(w<810)?510:666;
    win.UpdateLayout();win.Dispatcher.Invoke(new Action(()=>{}),DispatcherPriority.ApplicationIdle);
    var scroll=(ScrollViewer)win.FindName("Scroll");
    var field=(Button)win.FindName("Scan");
    if(scroll.ScrollableWidth>0||field.ActualWidth<105)throw new Exception("overflow");
    Console.WriteLine(w+" logical : "+field.ActualWidth+" CTA width, no horizontal overflow");
   }
   win.Width=904;win.Height=722;win.UpdateLayout();
   foreach(string key in new[]{"Locations","RefreshFiles","LocationBack","Updates","Offline","Repo","StayLocal","Refresh","Back","Guide","BeginGuide","Scan","Back","Advanced"}){
    var b=(Button)win.FindName(key);
    if(!b.IsVisible)throw new Exception(key+" hidden");
    b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));win.UpdateLayout();
    win.Dispatcher.Invoke(new Action(()=>{}),DispatcherPriority.ApplicationIdle);
   }
   if(!((TextBox)win.FindName("Device")).IsVisible)throw new Exception("advanced setting");
   if(!((Grid)win.FindName("Editor")).IsVisible||!((Border)win.FindName("Library")).IsVisible)throw new Exception("home hidden");
   if(assembly.GetName().Version.ToString()!="1.1.0.0")throw new Exception("assembly version");
   win.Close();return 0;
  }catch(Exception e){Console.WriteLine(e);return 1;}
 }
}
