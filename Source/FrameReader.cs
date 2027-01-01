using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

// Use WIC directly so each native WebP decoder and its stream end with the frame.
internal static class FrameReader {
 [ComImport,Guid("ec5ec8a9-c395-4314-9c77-54d7a935ff70"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Factory {
  void FromFile();
  void FromStream(IntPtr stream,IntPtr vendor,uint options,out Decoder decoder);
 }
 [ComImport,Guid("9edde9e7-8dee-47ea-99df-e6faf2ed44bf"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Decoder {
  void Capability();void Init();void Format();void Info();void Palette();void Metadata();void Preview();void Colors();void Thumbnail();void Count();
  void GetFrame(uint index,out Source frame);
 }
 [ComImport,Guid("00000120-a8f2-4877-ba0a-fd2b6645fb94"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Source {
  void Size(out uint w,out uint h);void Format();void Resolution();void Palette();
  void Copy(IntPtr rect,uint stride,uint size,[Out,MarshalAs(UnmanagedType.LPArray,SizeParamIndex=2)] byte[] bytes);
 }
 [DllImport("shlwapi.dll")]static extern IntPtr SHCreateMemStream(byte[] data,uint length);
 [DllImport("windowscodecs.dll",PreserveSig=false)]static extern void WICConvertBitmapSource(ref Guid format,Source src,out Source target);
 static readonly Guid clsid=new Guid("cacaf262-9370-4615-a13b-9f5539da4c0a");
 internal static byte[] Pixels(byte[] data){
  Factory factory=null;Decoder decoder=null;Source frame=null,bgra=null;
  var stream=SHCreateMemStream(data,(uint)data.Length);
  if(stream==IntPtr.Zero)throw new OutOfMemoryException();
  try{
   factory=(Factory)Activator.CreateInstance(Type.GetTypeFromCLSID(clsid));
   factory.FromStream(stream,IntPtr.Zero,0,out decoder);decoder.GetFrame(0,out frame);
   uint w,h;frame.Size(out w,out h);
   Rules.Ok(w>0&&h>0&&w<=2048&&h<=2048,"原帧尺寸超限。");
   var format=new Guid("6fddc324-4e03-4bfe-b185-3d77768dc90f");
   WICConvertBitmapSource(ref format,frame,out bgra);
   var bytes=new byte[w*h*4];bgra.Copy(IntPtr.Zero,w*4,(uint)bytes.Length,bytes);
   if(w==150&&h==150)return bytes;
   var handle=GCHandle.Alloc(bytes,GCHandleType.Pinned);
   try{
    using(var src=new Bitmap((int)w,(int)h,(int)w*4,PixelFormat.Format32bppArgb,handle.AddrOfPinnedObject()))
    using(var dst=new Bitmap(150,150,PixelFormat.Format32bppArgb)){
     var scale=150d/Math.Max(w,h);int width=Math.Max(1,(int)Math.Round(w*scale)),height=Math.Max(1,(int)Math.Round(h*scale));
     using(var g=Graphics.FromImage(dst)){
      g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
      g.PixelOffsetMode=System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
      g.DrawImage(src,(150-width)/2,(150-height)/2,width,height);
     }
     var result=new byte[90000];
     var locked=dst.LockBits(new Rectangle(0,0,150,150),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
     try{Marshal.Copy(locked.Scan0,result,0,result.Length);}finally{dst.UnlockBits(locked);}
     return result;
    }
   }finally{handle.Free();}
  }catch(COMException ex){
   throw new InvalidOperationException("无法解码原帧，请检查 Windows WebP 图像扩展或导入四段 GIF。"+ex.ErrorCode.ToString("X8"));
  }finally{
   foreach(object obj in new object[]{bgra,frame,decoder,factory})if(obj!=null)Marshal.ReleaseComObject(obj);
   Marshal.Release(stream);
  }
 }
}