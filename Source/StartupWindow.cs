using System;
using System.Windows;
using System.Windows.Interop;
using System.Runtime.InteropServices;
using System.Windows.Threading;

internal static class StartupWindow {
 [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);
 internal static void Arm(Window window){
  // Only the first frame of a launch is raised. Leave subsequent focus changes up to Windows.
  window.ShowActivated=true;
  window.Topmost=true;
  bool done=false;
  var fallback=new DispatcherTimer(DispatcherPriority.Normal,window.Dispatcher){Interval=TimeSpan.FromMilliseconds(850)};
  Action release=()=>{
   if(done)return;
   done=true;fallback.Stop();
   window.Topmost=false;
  };
  fallback.Tick+=(s,e)=>release();
  window.SourceInitialized+=(s,e)=>fallback.Start();
  window.Closed+=(s,e)=>release();
  window.Deactivated+=(s,e)=>release();
  Action finish=()=>{
   if(done)return;
   try{
    if(window.IsVisible&&window.IsEnabled&&window.WindowState!=WindowState.Minimized&&!window.IsActive){
     if(!window.Activate())SetForegroundWindow(new WindowInteropHelper(window).Handle);
    }
   }finally{release();}
  };
  window.ContentRendered+=(s,e)=>finish();
  window.Loaded+=(s,e)=>window.Dispatcher.BeginInvoke(finish,DispatcherPriority.ContextIdle);
 }
}