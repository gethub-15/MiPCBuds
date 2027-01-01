using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

// A short rising open-case cue, synthesized locally. No files or Windows sound scheme required.
internal static class ScanChime {
 const int Rate=44100;
 internal static readonly byte[] Wave=MakeWave();
 [DllImport("winmm.dll",EntryPoint="PlaySoundW")]
 static extern bool PlaySound(byte[] data,IntPtr module,uint flags);
 internal static void Play(){
  ThreadPool.QueueUserWorkItem(delegate{
   // SND_MEMORY | SND_NODEFAULT, synchronous on this worker so the buffer stays pinned.
   try{PlaySound(Wave,IntPtr.Zero,0x0004|0x0002);}catch(DllNotFoundException){}catch(EntryPointNotFoundException){}
  });
 }
 static double Tone(double t,double frequency,double decay){
  if(t<=0)return 0;
  double x=2*Math.PI*frequency*t;
  double envelope=(1-Math.Exp(-t*500))*Math.Exp(-t*decay);
  return envelope*(Math.Sin(x)+.23*Math.Sin(2.005*x)*Math.Exp(-t*14)+.08*Math.Sin(3.01*x)*Math.Exp(-t*23));
 }
 static byte[] MakeWave(){
  int count=Rate*82/100;
  using(var ms=new MemoryStream())using(var w=new BinaryWriter(ms)){
   w.Write(0x46464952);w.Write(36+2*count);w.Write(0x45564157);w.Write(0x20746D66);
   w.Write(16);w.Write((short)1);w.Write((short)1);w.Write(Rate);w.Write(Rate*2);
   w.Write((short)2);w.Write((short)16);w.Write(0x61746164);w.Write(count*2);
   for(int i=0;i<count;i++){
    double t=(double)i/Rate;
    double sample=.37*Tone(t,659.255,15)+.28*Tone(t-.087,830.609,17)+.43*Tone(t-.167,987.767,8.6);
    sample+=.065*Tone(t-.237,987.767,10);
    w.Write((short)(32767*sample*Math.Min(1,(count-1-i)/2205.0)));
   }
   return ms.ToArray();
  }
 }
}
