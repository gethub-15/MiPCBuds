using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Mono.Cecil;
using Mono.Cecil.Cil;

// Only use this version's signed wrapper to confirm the meaning of the UI event.
internal static class CameraFilter {
 const string Wrapper="709D2BC54073206F0ACD727A677D8929499AB8D5B05CF5D1834E8D0AE2FABA20";
 const string EnumType="MiSmartShareClrWrapper.CameraExceptionId";
 internal static void CheckWrapper(){
  string path=Path.Combine(Manager.Folder,"MiSmartShareClrWrapper.dll");
  Rules.Check(path,Wrapper);
  Rules.Ok(Trust.Verify(path)==0,"相机接口组件签名验证失败。");
  using(var module=ModuleDefinition.ReadModule(path)){
   var type=module.GetType(EnumType);
   Rules.Ok(type!=null&&type.IsEnum&&type.Fields.Any(x=>x.Name=="kLOCAL_CAMERA_DISABLED"&&x.HasConstant&&Convert.ToInt32(x.Constant)==3),"无法确认相机异常编号。");
  }
 }
 static Instruction Anchor(ModuleDefinition module,out MethodDefinition callback){
  var type=module.GetType("PcControlCenter.Services.UI.MainView.Instances.SynergyUIService");
  callback=type.Methods.Single(x=>x.Name=="MiSmartShareClrWrapper.ICameraCooperationWrapperUI.ExceptionCallback");
  Rules.Ok(callback.HasThis&&callback.ReturnType.FullName=="System.Void"&&callback.Parameters.Count==2&&
   callback.Parameters[0].ParameterType.FullName==EnumType&&callback.Parameters[1].ParameterType.FullName=="System.String"&&
   !callback.Body.HasExceptionHandlers,"无法确认摄像头回调。");
  var code=callback.Body.Instructions;
  var log=code.Single(x=>x.OpCode==OpCodes.Call&&((MethodReference)x.Operand).FullName==
   "System.Void PcManagerSharedLib.LogHelper::Debug(System.String,System.String,System.String,System.Int32)");
  var branches=(Instruction[])code.Single(x=>x.OpCode==OpCodes.Switch).Operand;
  var branch=branches[3];
  Rules.Ok(branch.Offset>log.Offset&&branch.OpCode==OpCodes.Ldstr&&(string)branch.Operand=="CameraCheckStateTitle"&&
    (branch.Next.Next.Next.Operand as string)=="CameraDriverError"&&code.Any(x=>x.Operand is FieldReference&&((FieldReference)x.Operand).Name=="_cameraExceptionToastModel")&&
    code.Any(x=>x.Operand is MethodReference&&((MethodReference)x.Operand).Name=="ShowCommonToast"),"摄像头提示分支与已核对版本不符。");
  return log;
 }
 internal static void Insert(ModuleDefinition module){
  MethodDefinition callback;
  var original=Anchor(module,out callback).Next;
  Rules.Ok(original.OpCode==OpCodes.Ldstr,"相机回调已发生变化。");
  var il=callback.Body.GetILProcessor();
  foreach(var item in new[]{il.Create(OpCodes.Ldarg_1),il.Create(OpCodes.Ldc_I4_3),il.Create(OpCodes.Bne_Un_S,original),il.Create(OpCodes.Ret)})
   il.InsertBefore(original,item);
 }
 internal static void Verify(ModuleDefinition module){
  MethodDefinition callback;
  var a=Anchor(module,out callback).Next;
  var branch=a.Next.Next;
  Rules.Ok(a.OpCode==OpCodes.Ldarg_1&&a.Next.OpCode==OpCodes.Ldc_I4_3&&branch.OpCode==OpCodes.Bne_Un_S&&
   branch.Next.OpCode==OpCodes.Ret&&branch.Operand==branch.Next.Next&&branch.Next.Next.OpCode==OpCodes.Ldstr,"摄像头提示过滤校验失败。");
 }
}

internal sealed class CameraReport {
 internal enum Outcome {Unknown,Passed,Disabled}
 internal Outcome outcome;
 internal DateTime launch,eventTime;
 internal string device="",reason="缺少本次启动的相机记录。请重新启动小米电脑管家，等待初始化完成后重新检测。";
 internal string Title{get{return outcome==Outcome.Passed?"检测通过":outcome==Outcome.Disabled?"检测未通过":"暂时无法确认";}}
 internal string When{get{return launch==DateTime.MinValue?"未找到管家启动记录":"最近启动  "+launch.ToString("yyyy-MM-dd HH:mm:ss")+
  (eventTime==DateTime.MinValue?"":"     检测记录  "+eventTime.ToString("HH:mm:ss"));}}
 static IEnumerable<string> Tail(string path){
  if(!File.Exists(path))yield break;
  using(var fs=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
   const long cap=4*1024*1024;
   if(fs.Length>cap)fs.Seek(-cap,SeekOrigin.End);
   using(var rd=new StreamReader(fs,Encoding.UTF8,true)){
    if(fs.Length>cap)rd.ReadLine();
    string line;
    while((line=rd.ReadLine())!=null)if(line.Length<=4096)yield return line;
   }
  }
 }
 static bool Stamp(string line,out DateTime time){
  time=DateTime.MinValue;
  return line.Length>23&&DateTime.TryParseExact(line.Substring(0,23).Replace(',','.'),"yyyy-MM-dd HH:mm:ss.fff",CultureInfo.InvariantCulture,DateTimeStyles.None,out time);
 }
 static readonly Regex Add=new Regex(@"OnAddLocalCamera[,:]\s*(?:OnAddLocalCamera:)?\s*(?:devicename|device_name)\s*:\s*([^,\r\n]+)",RegexOptions.IgnoreCase);
 static readonly Regex Failed=new Regex(@"\bOnException,\s*exception_id:\s*3\b",RegexOptions.IgnoreCase);
 internal static CameraReport Parse(IEnumerable<string> app,IEnumerable<string> share,IEnumerable<string> camera){
  var r=new CameraReport();
  var entries=new List<string>();
  DateTime t;
  foreach(var line in app){
   if(!Stamp(line,out t))continue;
   if(line.IndexOf("App-OnLaunched, createdNew: True",StringComparison.OrdinalIgnoreCase)>=0){r.launch=t;entries.Clear();}
   else if(line.Contains("ICameraCooperationWrapperUI.")||line.Contains("SynergyUIService")&&line.Contains("kLOCAL_CAMERA_DISABLED"))entries.Add(line);
  }
  if(r.launch==DateTime.MinValue)return r;
  DateTime begin=r.launch;
  foreach(var line in camera){
   if(!Stamp(line,out t)||t<r.launch)continue;
   if(line.Contains("GetlocalCamera begin"))begin=t;
   if(Failed.IsMatch(line))entries.Add(line);
  }
  foreach(var line in share){
   if(line.IndexOf("multicamera",StringComparison.OrdinalIgnoreCase)<0&&!line.Contains("camera_cooperation"))continue;
   if(line.Contains("OnAddLocalCamera")||Failed.IsMatch(line))entries.Add(line);
  }
  // Do not equate a zero resolution count or a Windows removal policy with exception 3.
  foreach(var line in entries){
   if(!Stamp(line,out t)||t<begin||t<r.eventTime)continue;
   bool bad=line.Contains("ExceptionCallback")&&Regex.IsMatch(line,@"\bkLOCAL_CAMERA_DISABLED\b")||Failed.IsMatch(line);
   var match=Add.Match(line);
   if(!bad&&(!match.Success||String.IsNullOrWhiteSpace(match.Groups[1].Value)))continue;
   if(t==r.eventTime&&r.outcome==Outcome.Disabled)continue;
   r.eventTime=t;
   r.outcome=bad?Outcome.Disabled:Outcome.Passed;
   r.device=bad?"":match.Groups[1].Value.Trim();
   if(r.device.Length>70)r.device=r.device.Substring(0,70)+"…";
   r.reason=bad?"管家报告本机摄像头不可用（异常 3）。即使 Windows 能识别 USB 摄像头，管家也可能显示「请确认摄像头状态」。":
    "管家已识别本机摄像头「"+r.device+"」。";
  }
  return r;
 }
 internal static CameraReport Read(){
  string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),"MI");
  try{
   var r=Parse(Tail(Path.Combine(root,@"XiaomiPcManager\Log\XiaomiPcManager_Log.txt")),Tail(Path.Combine(root,@"AIoT\Log\smart_share_log.txt")),Tail(Path.Combine(root,@"AIoT\Log\MiDistCameraClient.log")));
   foreach(var process in System.Diagnostics.Process.GetProcessesByName("XiaomiPcManager")){
    using(process){
     if(process.HasExited)continue;
     if(!String.Equals(process.MainModule.FileName,Path.Combine(Manager.Folder,"XiaomiPcManager.exe"),StringComparison.OrdinalIgnoreCase))
      return new CameraReport{reason="正在运行的管家目录与适配版本不一致。"};
     if(process.StartTime.AddSeconds(-1)>r.launch)return new CameraReport();
    }
   }
   return r;
  }catch(Exception){return new CameraReport{reason="无法读取管家日志或核对运行路径。请重新启动管家后重试。"};}
 }
}
