// A stand-alone UI test model. No Xiaomi assemblies or Bluetooth devices are loaded.
namespace PcControlCenter.Model.DeviceModels {
 public class DeviceModel {
  string _name;
  public string Name{get{return _name;}set{_name=value;}}
 }
 public class DeviceEarphoneModel:DeviceModel {
  string _devicePicture;
  public string DevicePicture{get{return _devicePicture;}set{_devicePicture=value;}}
  public bool HasPicture(string token){return _devicePicture!=null&&_devicePicture.Contains(token);}
 }
 public static class DisplayTests {
  public static bool Run(){
   var speaker=new DeviceModel{Name="Speaker"};
   if(speaker.Name!="Speaker")return false;
   var device=new DeviceEarphoneModel{Name="Bluetooth"};
   if(device.Name!="Bluetooth")return false;
   foreach(var file in new[]{"find.gif","linking.gif","reset.gif","linkon.gif"}){
    device.DevicePicture="Assets/earphone/BS01010605/"+file;
    device.Name="Redmi Buds 3";
    if(device.Name!="测试耳机")return false;
   }
   device.DevicePicture="Assets/earphone/01007D/find.gif";
   if(device.Name!="测试耳夹")return false;
   device.DevicePicture="Assets/earphone/BS01010606/find.gif";
   return device.Name=="Redmi Buds 3";
  }
 }
}
