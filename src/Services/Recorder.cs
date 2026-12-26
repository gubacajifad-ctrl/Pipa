using System;
using System.IO;
using System.Text;
using System.Runtime.InteropServices;

internal static class Recorder {
 const string Core="pipa_core.dll";
 [DllImport(Core)] static extern int pipa_open();
 [DllImport(Core)] static extern int pipa_record();
 [DllImport(Core,EntryPoint="pipa_close")] internal static extern void Close();
 [DllImport(Core,CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int pipa_save(string path,int length);
 [DllImport(Core,CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int pipa_prepare(string path,int length);
 [DllImport(Core,CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int pipa_transcribe(string path,int length,int threads);
 [DllImport(Core,CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int pipa_options(long bytes,int threads,StringBuilder output,UIntPtr capacity);
 internal static bool PrepareSpeech(string path){
  var result=pipa_prepare(path,path.Length);
  if(result<0)throw new IOException("Não foi possível processar a gravação.");
  return result==1;
 }
 internal static string DecodeOptions(long bytes){
  var args=new StringBuilder(64);
  if(pipa_options(bytes,Environment.ProcessorCount,args,(UIntPtr)64)!=0)throw new InvalidOperationException();
  return args.ToString();
 }
 internal static string LocalSpeech(string path){
  path=Path.GetFullPath(path);
  string output=path+".txt";
  try{
   int status=pipa_transcribe(path,path.Length,Environment.ProcessorCount);
   if(status==2)throw new Exception("Tempo de transcrição excedido.");
   if(status!=0||!File.Exists(output))throw new Exception("Não consegui transcrever. Confira a pasta voz.");
   return File.ReadAllText(output,Encoding.UTF8).Trim();
  }finally{if(File.Exists(output))File.Delete(output);}
 }
 static void Check(int status){
  if(status!=0)throw new Exception("Falha na gravação. Confira o microfone e as permissões do Windows.");
 }
 internal static void BeginAudio(){
  Directory.CreateDirectory(LocalStore.storage);
  var tmp=Environment.GetEnvironmentVariable("TMP");
  var temp=Environment.GetEnvironmentVariable("TEMP");
  try{
   Environment.SetEnvironmentVariable("TMP",LocalStore.storage);
   Environment.SetEnvironmentVariable("TEMP",LocalStore.storage);
   Check(pipa_open());
  }finally{
   Environment.SetEnvironmentVariable("TMP",tmp);
   Environment.SetEnvironmentVariable("TEMP",temp);
  }
  Check(pipa_record());
 }
 internal static void FinishAudio(string path){Check(pipa_save(path,path.Length));}
}
