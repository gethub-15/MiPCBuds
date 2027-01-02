using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Mono.Cecil;
using Mono.Cecil.Cil;

// Keep the published application a single file. Only resolve the bundled dependency.
internal static class EmbeddedLibrary {
 internal static void Init(){
  AppDomain.CurrentDomain.AssemblyResolve+=(sender,args)=>{
   if(args.Name!="Mono.Cecil, Version=0.11.4.0, Culture=neutral, PublicKeyToken=50cebf1cceb9d05e")return null;
   using(var input=typeof(EmbeddedLibrary).Assembly.GetManifestResourceStream("Mono.Cecil.dll"))
   using(var buffer=new MemoryStream()){
    input.CopyTo(buffer);var data=buffer.ToArray();
    Rules.Ok(Rules.Sha(data)=="E122AE63817EE1175C0D275BA2B36386D6D3BFA118E0371EFBCA5E65591A05B6","界面组件库校验失败。");
    return System.Reflection.Assembly.Load(data);
   }
  };
 }
}

// Only the 5.8.1.140 display model is supported. The paired Bluetooth name remains intact.
// Resolve the label by the exact asset directory shared by all four popup states.
internal static class PopupTitle {
 internal const string Suffix=".RB3-UI-original.bak";
 internal static bool Custom(Pod p){
  return !ModelEntry.All.Any(x=>(x.Code==p.Id||x.id==p.Id)&&x.name==p.Name);
 }
 internal static string Key(Store store,Pod p){
  return "Assets/earphone/"+p.ManagedKey(store.Native(p.Id))+"/";
 }
 internal static byte[] Stock(string root){
  var path=Path.Combine(root,Snapshot.Ui);
  if(File.Exists(path+Suffix))path+=Suffix;
  Rules.Check(path,UIBack.Stock);
  Rules.Ok(Trust.Verify(path)==0,"管家控制中心原厂签名校验失败。");
  return Rules.Read(path);
 }
 internal static byte[] Build(string root,Store store,IEnumerable<Pod> entries,bool camera=false){
  var input=Stock(root);
  var names=entries.Where(Custom).OrderBy(p=>p.Id,StringComparer.Ordinal).ToArray();
  if(names.Length==0&&!camera)return input;
  Rules.Ok(names.Length<=Store.Max&&names.Select(p=>Key(store,p)).Distinct().Count()==names.Length,"耳机名称映射冲突。");
  return Format(input,store,names,camera);
 }
 // The template is always the verified local stock assembly. No code or libraries
 // from .buds files or backup ZIPs are evaluated or merged into the UI.
 static byte[] Format(byte[] stock,Store store,Pod[] names,bool camera){
  Rules.Ok(Rules.Sha(stock)==UIBack.Stock,"不支持的管家控制中心。");
  return FormatLabels(stock,store,names,camera);
 }
#if TEST
 internal static bool CheckFixture(Store store){
  using(var input=typeof(PopupTitle).Assembly.GetManifestResourceStream("PopupModelFixture.dll"))
  using(var buf=new MemoryStream()){
   input.CopyTo(buf);
   var mock=FormatLabels(buf.ToArray(),store,new[]{new Pod("01010605","测试耳机"),new Pod("020101007D","测试耳夹")});
   var fixture=System.Reflection.Assembly.Load(mock);
   return (bool)fixture.GetType("PcControlCenter.Model.DeviceModels.DisplayTests").GetMethod("Run").Invoke(null,null);
  }
 }
#endif
 static byte[] FormatLabels(byte[] stock,Store store,Pod[] names,bool camera=false){
  using(var resolver=new DefaultAssemblyResolver())
  using(var input=new MemoryStream(stock,false))
  using(var output=new MemoryStream()){
   foreach(string d in resolver.GetSearchDirectories())resolver.RemoveSearchDirectory(d);
   resolver.AddSearchDirectory(Manager.Folder);
   using(var module=ModuleDefinition.ReadModule(input,new ReaderParameters{AssemblyResolver=resolver})){
    if(camera)CameraFilter.Insert(module);
    if(names.Length!=0){
    var model=module.GetType("PcControlCenter.Model.DeviceModels.DeviceModel");
    var ear=module.GetType("PcControlCenter.Model.DeviceModels.DeviceEarphoneModel");
    var title=model.Methods.Single(x=>x.Name=="get_Name");
    var picture=ear.Fields.Single(x=>x.Name=="_devicePicture");
    var contains=module.GetMemberReferences().OfType<MethodReference>().Single(x=>x.FullName=="System.Boolean System.String::Contains(System.String)");
    // Add a pure display formatter to the earphone model so its private picture
    // field is read without invoking Path.Combine on an uninitialised property.
    var alias=new MethodDefinition("BudsStudioDisplayName",MethodAttributes.Assembly|MethodAttributes.HideBySig,module.TypeSystem.String);
    ear.Methods.Add(alias);
    var il=alias.Body.GetILProcessor();
    var none=il.Create(OpCodes.Ldnull);
    il.Emit(OpCodes.Ldarg_0);il.Emit(OpCodes.Ldfld,picture);il.Emit(OpCodes.Brfalse,none);
    foreach(var p in names){
     var next=il.Create(OpCodes.Nop);
     il.Emit(OpCodes.Ldarg_0);il.Emit(OpCodes.Ldfld,picture);
     il.Emit(OpCodes.Ldstr,Key(store,p));il.Emit(OpCodes.Callvirt,contains);il.Emit(OpCodes.Brfalse,next);
     il.Emit(OpCodes.Ldstr,p.Name);il.Emit(OpCodes.Ret);il.Append(next);
    }
    il.Append(none);il.Emit(OpCodes.Ret);
    var getter=title.Body.GetILProcessor();var original=title.Body.Instructions[0];
    var fallback=getter.Create(OpCodes.Pop);
    foreach(var op in new[]{getter.Create(OpCodes.Ldarg_0),getter.Create(OpCodes.Isinst,ear),getter.Create(OpCodes.Dup),
       getter.Create(OpCodes.Brfalse,fallback),getter.Create(OpCodes.Call,alias),getter.Create(OpCodes.Dup),
       getter.Create(OpCodes.Brfalse,fallback),getter.Create(OpCodes.Ret),fallback})getter.InsertBefore(original,op);
    }
    module.Write(output,new WriterParameters{Timestamp=0,DeterministicMvid=true});
    var result=output.ToArray();
    using(var check=ModuleDefinition.ReadModule(new MemoryStream(result,false))){
     if(camera)CameraFilter.Verify(check);
     if(names.Length!=0){
     var labels=check.GetType("PcControlCenter.Model.DeviceModels.DeviceEarphoneModel").Methods.Single(x=>x.Name=="BudsStudioDisplayName").Body.Instructions
       .Where(i=>i.OpCode==OpCodes.Ldstr).Select(i=>(string)i.Operand);
     Rules.Ok(labels.SequenceEqual(names.SelectMany(p=>new[]{Key(store,p),p.Name}))&&
      check.AssemblyReferences.Count==module.AssemblyReferences.Count,"管家弹窗名称校验失败。");
     }
    }
    return result;
   }
  }
 }
 internal static bool Matches(string root,Store store,string hash){
  bool camera,aliases;
  return Identify(root,store,store.pods,hash,out camera,out aliases)!=null&&aliases;
 }
 // Reconstruct only supported combinations from signed stock. Never trust a marker in an unknown file.
 internal static byte[] Identify(string root,Store store,IEnumerable<Pod> entries,string hash,out bool camera,out bool aliases){
  camera=aliases=false;
  var list=entries.Where(Custom).ToArray();
  foreach(bool mute in new[]{false,true}){
   foreach(bool titles in new[]{true,false}){
    if(titles&&list.Length==0||!mute&&!titles)continue;
    var bytes=Build(root,store,titles?list:new Pod[0],mute);
    if(Rules.Sha(bytes)==hash){camera=mute;aliases=titles;return bytes;}
   }
  }
  return null;
 }

#if TEST
 internal static bool SimulateFailure;
#endif
 internal static void Commit(Store store,IEnumerable<Pod> next,Action savePods){
  var list=next.ToList();
  var file=Path.Combine(store.folder,Snapshot.Ui);
  string live=Rules.Sha(Rules.Read(file));
  if(live==UIBack.Stock&&!list.Any(Custom)){savePods();return;}
  if(live==UIBack.Enhanced){
   Rules.Ok(!list.Any(Custom),"仍在使用早期自动详情适配。请先备份并还原管家界面，再应用自定义名称。");
   savePods();return;
  }
  bool camera=false,aliases;
  Rules.Ok(live==UIBack.Stock||Identify(store.folder,store,store.pods,live,out camera,out aliases)!=null,"控制中心包含其他改动，已停止应用。");
  Write(store,live,list,camera,savePods);
 }
 internal static void SetCamera(string root,string expected,bool enable){
#if TEST
  Rules.Ok(Path.GetFullPath(root).StartsWith(Path.GetFullPath(@"QA\sandbox")+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase),"仅测试隔离副本。");
#else
  Rules.Ok(root==Manager.Folder,"管家目录不匹配。");Manager.RequireVersion();Rules.NeedExit();
#endif
  var state=new Health(root);
  Rules.Ok((state.ready||state.stock)&&state.identity==expected,"组件已变化或未通过校验，请重新检测。");
  Rules.Ok(state.camera!=enable&&!state.legacyUi,"当前控制中心状态不适用此操作。");
  if(enable)CameraFilter.CheckWrapper();
  var store=state.data??new Store(root);
  string live=state.identity.Split(':')[1];
  Rules.Check(store.file,state.identity.Split(':')[0]);
  Write(store,live,state.aliases?store.pods:new List<Pod>(),enable,()=>{
   Rules.Check(store.file,store.current);
   var after=new Health(root);
   Rules.Ok((after.ready||after.stock)&&after.camera==enable&&after.aliases==state.aliases,"摄像头弹窗设置复核失败。");
   if(after.stock)Rules.Ok(Trust.Verify(Path.Combine(root,Snapshot.Ui))==0,"原厂签名复核失败。");
  });
 }
 static void Write(Store store,string live,List<Pod> list,bool camera,Action savePods){
  var file=Path.Combine(store.folder,Snapshot.Ui);string bak=file+Suffix;
  if(live==UIBack.Stock&&!File.Exists(bak)){
   Rules.Check(file,UIBack.Stock);
   Rules.Ok(Trust.Verify(file)==0,"管家控制中心签名校验失败。");
   File.Copy(file,bak,false);
  }
  Rules.Check(bak,UIBack.Stock);
  byte[] replacement=Build(store.folder,store,list,camera);
  string wanted=Rules.Sha(replacement);
  if(wanted==live){savePods();return;}
  var tmp=Path.Combine(store.folder,"BudsTitle-"+Guid.NewGuid().ToString("N")+".tmp");
  string undo=tmp+".prev";bool staged=false,changed=false;
  try{
   using(var target=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
    staged=true;target.Write(replacement,0,replacement.Length);target.Flush(true);
   }
   Rules.Check(tmp,wanted);Rules.Check(file,live);Rules.Check(bak,UIBack.Stock);
   File.Replace(tmp,file,undo);changed=true;staged=false;
   Rules.Check(file,wanted);Rules.Check(undo,live);
#if TEST
   if(SimulateFailure)throw new IOException("Test rollback");
#endif
   savePods();
  }catch{
   if(changed){
    Rules.Check(undo,live);File.Replace(undo,file,null);Rules.Check(file,live);
   }
   throw;
  }finally{if(staged&&File.Exists(tmp))File.Delete(tmp);}
  try{File.Delete(undo);}catch(IOException){}catch(UnauthorizedAccessException){}
 }
}
