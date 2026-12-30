using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Automation;
using System.Linq;

// Use the visible tray icon's own accessibility action. Do not move the pointer or synthesize keys.
internal static class TrayExit {
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr FindWindow(string cls,string title);
 [DllImport("user32.dll")]static extern IntPtr GetShellWindow();
 [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr h,out int pid);
 [StructLayout(LayoutKind.Sequential)]struct Point {public int x,y;}
 // Minimal projections of Windows UIAutomationCore interfaces. Unused members preserve the
 // vtable order from IUIAutomation / IUIAutomationElement3; only named members below are called.
 [ComImport,Guid("30CBE57D-D9D0-452A-AB13-7AC5AC4825EE"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Automation {
  void Slot3(); void Slot4(); void Slot5(); void Slot6();
  [PreserveSig]int ElementFromPoint(Point location,[MarshalAs(UnmanagedType.IUnknown)]out object element);
 }
 [ComImport,Guid("8471DF34-AEE0-4A01-A7DE-7DB9AF12C296"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Element3 {
  void Slot3(); void Slot4(); void Slot5(); void Slot6(); void Slot7(); void Slot8(); void Slot9(); 
  void Slot10(); void Slot11(); void Slot12(); void Slot13(); void Slot14(); void Slot15(); void 
  Slot16(); void Slot17(); void Slot18(); void Slot19();
  [PreserveSig]int GetCurrentProcessId(out int pid);
  void Slot21(); void Slot22();
  [PreserveSig]int GetCurrentName([MarshalAs(UnmanagedType.BStr)]out string name);
  void Slot24(); void Slot25(); void Slot26(); void Slot27(); void Slot28(); void Slot29(); void 
  Slot30(); void Slot31(); void Slot32(); void Slot33(); void Slot34(); void Slot35(); void Slot36(); 
  void Slot37(); void Slot38(); void Slot39(); void Slot40(); void Slot41(); void Slot42(); void 
  Slot43(); void Slot44(); void Slot45(); void Slot46(); void Slot47(); void Slot48(); void Slot49(); 
  void Slot50(); void Slot51(); void Slot52(); void Slot53(); void Slot54(); void Slot55(); void 
  Slot56(); void Slot57(); void Slot58(); void Slot59(); void Slot60(); void Slot61(); void Slot62(); 
  void Slot63(); void Slot64(); void Slot65(); void Slot66(); void Slot67(); void Slot68(); void 
  Slot69(); void Slot70(); void Slot71(); void Slot72(); void Slot73(); void Slot74(); void Slot75(); 
  void Slot76(); void Slot77(); void Slot78(); void Slot79(); void Slot80(); void Slot81(); void 
  Slot82(); void Slot83(); void Slot84(); void Slot85(); void Slot86(); void Slot87(); void Slot88(); 
  void Slot89(); void Slot90();
  [PreserveSig]int ShowContextMenu();
 }
 internal static bool IconName(string name){
  return name=="小米电脑管家"||name=="Xiaomi PC Manager"||name=="Xiaomi PCManager";
 }
 internal static bool ExitName(string value){
  return value=="退出"||value=="退出小米电脑管家"||value=="Exit"||value=="Exit Xiaomi PC Manager";
 }
 internal static bool ShowMenuAt(int x,int y,int shellPid,CancellationToken stop){
  var client=(Automation)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("E22AD333-B25F-460C-83D0-0581107395C9")));
  object obj;
  if(client.ElementFromPoint(new Point{x=x,y=y},out obj)<0)return false;
  var item=obj as Element3;int pid;string name;
  if(item==null||item.GetCurrentProcessId(out pid)<0||pid!=shellPid||
     item.GetCurrentName(out name)<0||!IconName(name)||stop.IsCancellationRequested)return false;
  return item.ShowContextMenu()>=0;
 }
 static Condition Named(params string[] names){
  return new OrCondition(names.Select(x=>(Condition)new PropertyCondition(AutomationElement.NameProperty,x)).ToArray());
 }
 static bool Open(CancellationToken stop){
  int shellPid;GetWindowThreadProcessId(GetShellWindow(),out shellPid);
  if(shellPid==0)return false;
  foreach(var cls in new[]{"Shell_TrayWnd","TopLevelWindowForOverflowXamlIsland","NotifyIconOverflowWindow"}){
   var hwnd=FindWindow(cls,null);int pid;
   if(hwnd==IntPtr.Zero||GetWindowThreadProcessId(hwnd,out pid)==0||pid!=shellPid)continue;
   var area=AutomationElement.FromHandle(hwnd);
   if(area==null||area.Current.IsOffscreen)continue;
   var icons=area.FindAll(TreeScope.Descendants,Named("小米电脑管家","Xiaomi PC Manager","Xiaomi PCManager"));
   foreach(AutomationElement icon in icons){
    if(stop.IsCancellationRequested)return false;
    if(icon.Current.ProcessId!=shellPid||icon.Current.IsOffscreen||!icon.Current.IsEnabled)continue;
    System.Windows.Point pt;
    if(icon.TryGetClickablePoint(out pt)&&ShowMenuAt((int)pt.X,(int)pt.Y,shellPid,stop))return true;
   }
  }
  return false;
 }
 internal static bool TryExit(ManagerExit.Target manager,CancellationToken stop){
  if(!Open(stop))return false;
  var byPid=new PropertyCondition(AutomationElement.ProcessIdProperty,manager.id);
  var menuName=Named("退出","退出小米电脑管家","Exit","Exit Xiaomi PC Manager");
  for(int attempt=0;attempt<10&&!stop.WaitHandle.WaitOne(120);attempt++){
   if(!ManagerExit.StillRunning(manager))return true;
   var windows=AutomationElement.RootElement.FindAll(TreeScope.Children,byPid);
   foreach(AutomationElement window in windows){
    if(stop.IsCancellationRequested)return false;
    if(window.Current.IsOffscreen||!window.Current.IsEnabled)continue;
    var items=window.FindAll(TreeScope.Descendants,new AndCondition(byPid,menuName));
    foreach(AutomationElement item in items){
     if(item.Current.IsOffscreen||!item.Current.IsEnabled)continue;
     AutomationElement action=item;
     for(int i=0;i<3&&action!=null;i++,action=TreeWalker.ControlViewWalker.GetParent(action)){
      var current=action.Current;
      if(current.ProcessId!=manager.id||current.IsOffscreen||!current.IsEnabled)break;
      if(current.ControlType!=ControlType.MenuItem&&current.ControlType!=ControlType.Button)continue;
      if(!ExitName(current.Name))break;
      object pattern;
      if(action.TryGetCurrentPattern(InvokePattern.Pattern,out pattern)&&ManagerExit.StillRunning(manager)&&!stop.IsCancellationRequested){
       ((InvokePattern)pattern).Invoke();return true;
      }
     }
    }
   }
  }
  return false;
 }
}