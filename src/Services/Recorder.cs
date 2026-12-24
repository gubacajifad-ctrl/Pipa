using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Markup;
using System.Windows.Threading;
using System.Xml;

internal static class Recorder {
 [DllImport("winmm.dll",CharSet=CharSet.Unicode)]
 private static extern int mciSendString(string command,StringBuilder output,int size,IntPtr hwnd);
 internal static void Audio(string cmd){
  if(mciSendString(cmd,null,0,IntPtr.Zero)!=0)throw new Exception("Falha na gravação. Confira o microfone e as permissões do Windows.");
 }
 // Input is mono 16-bit PCM at 16 kHz. Require at least 100 ms above the noise floor.
 internal static bool PrepareSpeech(string path){
  using(var stream=File.Open(path,FileMode.Open,FileAccess.ReadWrite))
  using(var reader=new BinaryReader(stream)){
   stream.Position=12;
   while(stream.Position+8<=stream.Length){
    string id=Encoding.ASCII.GetString(reader.ReadBytes(4));
    uint length=reader.ReadUInt32();
    if(id!="data"){stream.Position+=length+(length%2);continue;}
    long start=stream.Position;
    int count=(int)(Math.Min(length,stream.Length-start)/2);
    if(count<4000)return false;
    // Scan in 20 ms blocks. Keep quiet consonants on both sides of a phrase.
    int peak=0,active=0,first=-1,last=0;
    byte[] block=new byte[12800];
    int frame=0;
    for(int pos=0;pos<count;){
     int n=Math.Min(count-pos,block.Length/2);
     if(reader.Read(block,0,n*2)!=n*2)return false;
     for(int offset=0;offset<n;offset+=320,frame++){
      int end=Math.Min(n,offset+320);
      long energy=0;
      for(int i=offset;i<end;i++){
       int v=(short)(block[2*i]|block[2*i+1]<<8);
       peak=Math.Max(peak,Math.Abs(v));energy+=v*v;
      }
      if(energy>(end-offset)*90*90){
       if(first<0)first=frame;
       last=frame;active++;
      }
     }
     pos+=n;
    }
    if(active<5||peak<280)return false;
    int begin=0,endSample=count;
    // Only rewrite lengths for a final, unpadded PCM data chunk.
    if(start+length==stream.Length&&length%2==0){
     begin=Math.Max(0,(first-15)*320);
     endSample=Math.Min(count,(last+21)*320);
     if(endSample-begin<4000||count-(endSample-begin)<6400){begin=0;endSample=count;}
    }
    double gain=peak<10000?Math.Min(6.0,16000.0/peak):1;
    if(begin!=0||gain!=1){
     for(int pos=begin;pos<endSample;){
      int n=Math.Min(endSample-pos,block.Length/2);
      stream.Position=start+2L*pos;
      if(reader.Read(block,0,n*2)!=n*2)return false;
      if(gain!=1)for(int i=0;i<n;i++){
       int sample=(int)((short)(block[2*i]|block[2*i+1]<<8)*gain);
       block[2*i]=(byte)sample;block[2*i+1]=(byte)(sample>>8);
      }
      stream.Position=start+2L*(pos-begin);stream.Write(block,0,n*2);pos+=n;
     }
    }
    if(begin!=0||endSample!=count){
     int size=2*(endSample-begin);
     stream.SetLength(start+size);
     stream.Position=start-4;stream.Write(BitConverter.GetBytes(size),0,4);
     stream.Position=4;stream.Write(BitConverter.GetBytes((uint)(stream.Length-8)),0,4);
    }
    return true;
   }
   return false;
  }
 }
 internal static string DecodeOptions(long bytes){
  // Whisper uses 50 frames/s. Round up with a safety margin and cap at 30s.
  long frames=(bytes+639)/640+48;
  int context=(int)Math.Min(1500,Math.Max(288,((frames+31)/32)*32));
  int threads=Math.Max(1,Math.Min(4,Environment.ProcessorCount));
  return "-t "+threads+(bytes<320000?" -bs 1 -bo 1 ":" -bs 2 -bo 2 ")+(context<1500?"-ac "+context+" ":"");
 }
 internal static string LocalSpeech(string path){
  string folder=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"voz");
  string output=path+".txt";
  try{
   var start=new System.Diagnostics.ProcessStartInfo{
    FileName=Path.Combine(folder,"whisper-cli.exe"),WorkingDirectory=folder,
    Arguments="-m ggml-base-q5_1.bin -l pt "+DecodeOptions(new FileInfo(path).Length)+"--prompt \"Pipa, por favor.\" -nt -otxt -of \""+path+"\" -f \""+path+"\"",
    UseShellExecute=false,CreateNoWindow=true
   };
   using(var p=System.Diagnostics.Process.Start(start)){
    if(!p.WaitForExit(120000)){p.Kill();throw new Exception("Tempo de transcrição excedido.");}
    if(p.ExitCode!=0||!File.Exists(output))throw new Exception("Não consegui transcrever. Confira a pasta voz.");
   }
   return File.ReadAllText(output,Encoding.UTF8).Trim();
  }finally{if(File.Exists(output))File.Delete(output);}
 }
 internal static void BeginAudio(){
    // MCI creates its own scratch file before the explicit WAV save.
    Directory.CreateDirectory(LocalStore.storage);
    var tmp=Environment.GetEnvironmentVariable("TMP");
    var temp=Environment.GetEnvironmentVariable("TEMP");
    try{
     Environment.SetEnvironmentVariable("TMP",LocalStore.storage);
     Environment.SetEnvironmentVariable("TEMP",LocalStore.storage);
     Audio("open new type waveaudio alias pipa");
    }finally{
     Environment.SetEnvironmentVariable("TMP",tmp);
     Environment.SetEnvironmentVariable("TEMP",temp);
    }
    try{Audio("set pipa time format milliseconds bitspersample 16 channels 1 samplespersec 16000 bytespersec 32000 alignment 2");Audio("record pipa");}
    catch{mciSendString("close pipa",null,0,IntPtr.Zero);throw;}
 }
 internal static void FinishAudio(string path){
  try{Audio("stop pipa");Audio("save pipa \""+path+"\"");}
  finally{mciSendString("close pipa",null,0,IntPtr.Zero);}
 }
 internal static void Close(){mciSendString("close pipa",null,0,IntPtr.Zero);}
}

