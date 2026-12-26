using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

partial class Fox {
 delegate void NativeText(IntPtr bytes,int len);
 [DllImport("pipa_core.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
 static extern int pipa_chat(int op,string input,int len,NativeText output);
 [DllImport("pipa_core.dll")]
 static extern int pipa_settings(byte[] input,int len,NativeText output);
 static string TextFromNative(IntPtr ptr,int length){
  var bytes=new byte[length];Marshal.Copy(ptr,bytes,0,length);
  return Encoding.UTF8.GetString(bytes);
 }
 static bool QuickQuestion(string s){
  return s.Length<=180&&pipa_chat(1,s,s.Length,delegate{})!=0;
 }
 static string Instant(string s){
  if(s.Length>100)return null;
  string reply=null;
  pipa_chat(0,s,s.Length,(ptr,n)=>reply=TextFromNative(ptr,n));
  if(reply=="@time")return "Agora são "+DateTime.Now.ToString("HH:mm")+".";
  if(reply=="@date")return "Hoje é "+DateTime.Today.ToString("dddd, d 'de' MMMM 'de' yyyy",new System.Globalization.CultureInfo("pt-BR"))+".";
  return reply;
 }
 public sealed class ProviderSettings {
  public int seconds{get;set;}
  public int font{get;set;}
  public List<string> models{get;set;}
  public string lightModel{get;set;}
  public string reserveModel{get;set;}
 }
 void ApplyProviderSettings(Config c){
  var uri=new Uri(c.url);
  var data=Encoding.UTF8.GetBytes(json.Serialize(new {
   host=uri.Host,local=uri.IsLoopback,nvidia=c.key.StartsWith("nvapi-",StringComparison.OrdinalIgnoreCase),
   hasKey=c.key!="",same=c.url==cfg.url&&c.key==cfg.key,c.model,
   remoteVoice=c.mic&&c.voice!="",transcription=c.stt!="",
   seconds=T("seconds").Text,font=T("font").Text,
   models=providerOpen==null&&cfg.url==c.url&&!System.Linq.Enumerable.Any(Choices())?cfg.models:Selected(),
   cfg.lightModel,cfg.reserveModel
  }));
  string result=null;
  if(pipa_settings(data,data.Length,(ptr,n)=>result=TextFromNative(ptr,n))!=1)
   throw new ArgumentException(result??"Configuração inválida.");
  var saved=json.Deserialize<ProviderSettings>(result);
  c.models=saved.models;c.seconds=saved.seconds;c.font=saved.font;
  c.lightModel=saved.lightModel;c.reserveModel=saved.reserveModel;
 }
}
