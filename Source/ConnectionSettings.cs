using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

// Persisted user preferences in Xiaomi PC Manager 5.8.1.140.
// Runtime power_save_mode goes to 0 on AC even if the switch remains on.
internal sealed class ConnectionSettings {
 internal const string Location="小米电脑管家 → 设置 → 设备互联 → 更多功能";
 internal readonly bool? quick,saving;
 internal readonly PowerLineStatus power;
 internal static bool? Decode(object value){
  if(!(value is int))return null;
  if((int)value==0)return false;
  if((int)value==1)return true;
  return null;
 }
 static bool? ReadSwitch(string path,string name){
  try{
   using(var key=Registry.CurrentUser.OpenSubKey(path,false)){
    return key==null?null:Decode(key.GetValue(name,null,RegistryValueOptions.DoNotExpandEnvironmentNames));
   }
  }catch(System.Security.SecurityException){return null;}
   catch(UnauthorizedAccessException){return null;}
   catch(System.IO.IOException){return null;}
 }
 internal static ConnectionSettings Read(){
  var supply=PowerLineStatus.Unknown;
  try{ supply=SystemParameters.PowerLineStatus; }catch(System.ComponentModel.Win32Exception){}
  return new ConnectionSettings(ReadSwitch(@"Software\MI\AIoT\MiPods","twsoff"),
   ReadSwitch(@"Software\MI\XiaomiPCManager","InterconnectPowerSavingSwitchStatus"),supply);
 }
 internal ConnectionSettings(bool? twsOff,bool? powerSaving,PowerLineStatus supply){
  quick=!twsOff;saving=powerSaving;power=supply;
 }
 static string State(bool? enabled){return enabled==true?"已开启":enabled==false?"已关闭":"未确认";}
 internal string QuickLabel{get{return "耳机快连"+State(quick);}}
 internal string SavingLabel{get{return "互联节能模式"+State(saving);}}
 internal string PowerLabel{get{return power==PowerLineStatus.Online?"已接通电源":power==PowerLineStatus.Offline?"电池供电":"电源状态未知";}}
 internal string Title{get{return QuickLabel+"    ·    "+SavingLabel+"    ·    "+PowerLabel;}}
 internal bool Warning{get{return quick!=true||saving!=false;}}
 internal string Advice{get{
  string first=quick==false?"请开启「耳机快连」，否则开盖时管家不会弹窗。":
    quick==null?"请在管家中确认「耳机快连」已开启，才能显示弹窗。":"";
  if(saving==null)return first+"请核对「互联节能模式」。开启后，电池供电时管家可能暂停扫描，影响开盖弹窗。";
  if(saving==false)return first+"如需延长续航，可开启「互联节能模式」。开启后，未接通电源时管家可能暂停扫描，导致开盖不弹窗。";
  if(power==PowerLineStatus.Offline)
   return first+"电池供电时管家可能暂停耳机扫描，导致开盖不弹窗。建议关闭「互联节能模式」或接通电源。";
  return first+"建议关闭「互联节能模式」。"+(power==PowerLineStatus.Online?"拔掉电源后":"使用电池时")+"，管家可能暂停耳机扫描，导致开盖不弹窗。";
 }}
}

internal partial class Studio {
 string dismissedConnection,currentConnection;
 enum Risk {Ok,Caution,Problem,Unknown,Info}
 static string RiskColor(Risk risk){
  return risk==Risk.Ok?"#087459":risk==Risk.Problem?"#AD3036":risk==Risk.Caution?"#934D04":risk==Risk.Info?"#254FAF":"#506078";
 }
 static string RiskBackground(Risk risk){
  return risk==Risk.Ok?"#DDF6EC":risk==Risk.Problem?"#FFE7E7":risk==Risk.Caution?"#FFF0D4":risk==Risk.Info?"#E1EBFF":"#E8EDF5";
 }
 void StateMark(string key,Risk risk){
  Get<Border>(key+"Dot").Background=Ink(RiskColor(risk));
  string shape=risk==Risk.Ok?"M3.7,7.5 L6.3,10 L11.4,5":risk==Risk.Problem?"M5,5 L10,10 M10,5 L5,10":
   risk==Risk.Unknown?"M5,5.6 C5,2.5 10,2.5 10,5.5 Q10,7 7.5,8 V8.6 M7.5,11 V11.2":
   risk==Risk.Info?"M7.5,4 V4.2 M7.5,7 V11":"M7.5,3.7 V8 M7.5,11 V11.2";
  var glyph=Get<System.Windows.Shapes.Path>(key+"Glyph");
  glyph.Data=Geometry.Parse(shape);
  glyph.Width=glyph.Height=15;
  glyph.VerticalAlignment=VerticalAlignment.Center;glyph.HorizontalAlignment=HorizontalAlignment.Center;
 }
 void ConnectionBadge(string key,string title,Risk risk){
  Get<Border>(key+"Chip").Background=Ink(RiskBackground(risk));
  Label(key+"Label").Foreground=Ink(RiskColor(risk));Label(key+"Label").Text=title;StateMark(key,risk);
 }
 bool hasConnectionWarning;
 void InitConnectionSettings(){
  Bind("DismissConnection",()=>{
   dismissedConnection=currentConnection;
   Visible("ConnectionNotice",false);
  });
 }
 void RefreshConnectionSettings(){
  RenderConnectionSettings(detected==Manager.Target?ConnectionSettings.Read():null);
 }
 internal void RenderConnectionSettings(ConnectionSettings settings){
  bool available=settings!=null;
  hasConnectionWarning=available&&settings.Warning;
  Visible("HealthSettings",available);
  Visible("PrepSettings",hasConnectionWarning);
  Visible("ResultSettings",hasConnectionWarning&&Hits.Items.Count==0);
  if(!available){
   dismissedConnection=null;Visible("ConnectionNotice",false);return;
  }
  string title=settings.Title,advice=settings.Advice;
  if(dismissedConnection!=title)dismissedConnection=null;
  Visible("ConnectionNotice",dismissedConnection==null);
  currentConnection=title;
  bool battery=settings.power==PowerLineStatus.Offline;
  ConnectionBadge("Quick",settings.QuickLabel,settings.quick==null?Risk.Unknown:settings.quick==true?Risk.Ok:Risk.Problem);
  ConnectionBadge("Saving",settings.SavingLabel,settings.saving==null?Risk.Unknown:settings.saving==false?Risk.Ok:battery?Risk.Problem:Risk.Caution);
  ConnectionBadge("Power",settings.PowerLabel,settings.power==PowerLineStatus.Unknown?Risk.Unknown:!battery?Risk.Ok:settings.saving==false?Risk.Info:Risk.Caution);
  Get<Border>("ConnectionNotice").Background=Ink("#FFFFFF");
  Label("HealthConnectionTitle").Foreground=Ink(settings.Warning?"#8E4309":"#284E9F");
  Label("HealthConnectionTitle").Text=title;
  Label("ConnectionAdvice").Text=Label("HealthConnectionAdvice").Text=advice;
  Label("ConnectionPath").Text=Label("HealthConnectionPath").Text=ConnectionSettings.Location;
  Label("PrepSettings").Text=Label("ResultSettings").Text=title+"\n"+advice+"\n"+ConnectionSettings.Location;
 }
}
