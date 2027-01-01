using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;

internal static class ManagerExit {
 static readonly string[] Names={"XiaomiPcManager","PcControlCenter","MiSmartShareDevice","MiSmartShare","MiSmartShareHandoff"};
#if TEST
 internal static string TestRoot=null;
 static string BaseDirectory {
  get{
   Rules.Ok(!String.IsNullOrEmpty(TestRoot)&&Path.GetFullPath(TestRoot).StartsWith(Path.GetFullPath("QA\\sandbox")+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase),"Only test fixtures are allowed.");
   return TestRoot;
  }
 }
#else
 static string BaseDirectory{get{return Manager.Folder;}}
#endif
 internal sealed class Target {
  internal readonly int id;
  internal readonly long start;
  internal readonly string name,reason;
  internal bool Verified {get{return start!=0&&reason==null;}}
  internal string Label{get{return name+".exe  ·  PID "+id+(Verified?"":"  ·  "+reason);}}
  internal Target(string n,int pid,long birth,string issue){name=n;id=pid;start=birth;reason=issue;}
  internal bool Same(Target other){
   return Verified&&other!=null&&other.Verified&&other.id==id&&other.start==start&&other.name==name;
  }
 }
 static Target Identify(Process p,string name){
  int id=p.Id;
  try{
   if(p.HasExited)return null;
   string expected=Path.Combine(BaseDirectory,name+".exe");
   string actual=Path.GetFullPath(p.MainModule.FileName);
   if(!String.Equals(actual,expected,StringComparison.OrdinalIgnoreCase)){
    // Ignore unrelated programs with the same filename. Never act on another installed version.
    if(!actual.StartsWith(Manager.Root+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))return null;
    return new Target(name,id,0,"路径不匹配");
   }
   Rules.Real(actual);
   using(var self=Process.GetCurrentProcess()){
    if(p.SessionId==0||p.SessionId!=self.SessionId)return new Target(name,id,0,"其他会话");
   }
   return new Target(name,id,p.StartTime.ToUniversalTime().Ticks,null);
  }catch{
   try{if(p.HasExited)return null;}catch{}
   return new Target(name,id,0,"无法核验");
  }
 }
 internal static Target[] Scan(){
  var found=new List<Target>();
  foreach(var name in Names){
   foreach(var p in Process.GetProcessesByName(name)){
    using(p){var item=Identify(p,name);if(item!=null)found.Add(item);}
   }
  }
  return found.ToArray();
 }
 internal static string[] Pending(){return Scan().Select(t=>t.Label).ToArray();}
 static bool WithVerified(Target t,Action<Process> action){
  if(!t.Verified||!Names.Contains(t.name))return false;
  try{
   using(var p=Process.GetProcessById(t.id)){
    // Hold a handle while checking identity and acting, so a recycled PID cannot be targeted.
    if(p.Handle==IntPtr.Zero||!t.Same(Identify(p,t.name))||p.HasExited)return false;
    action(p);return true;
   }
  }catch{return false;}
 }
 internal static bool StillRunning(Target t){return WithVerified(t,p=>{});}
 internal static void Normal(Target[] initial,CancellationToken stop){
  var manager=initial.FirstOrDefault(t=>t.Verified&&t.name=="XiaomiPcManager");
#if !TEST
  if(manager!=null&&StillRunning(manager)&&!stop.IsCancellationRequested){
   try{if(TrayExit.TryExit(manager,stop))return;}catch{ /* No supported tray control. */ }
  }
#endif
  foreach(var item in initial){
   if(stop.IsCancellationRequested)return;
   WithVerified(item,p=>{
    if(!stop.IsCancellationRequested&&p.MainWindowHandle!=IntPtr.Zero)p.CloseMainWindow();
   });
  }
 }
 internal static bool SameBatch(Target[] expected,Target[] live){
  return expected.Length>0&&expected.All(x=>x.Verified)&&live.All(t=>expected.Any(t.Same));
 }
 internal static void EndConfirmed(Target[] approved){
#if !TEST
  Manager.RequireVersion();Rules.Ok(Rules.Admin(),"请先以管理员身份运行。");
#endif
  if(!SameBatch(approved,Scan()))return;
  foreach(var item in approved){
   WithVerified(item,p=>{if(!p.HasExited)p.Kill();});
  }
 }
}
