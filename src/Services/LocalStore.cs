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

internal static class LocalStore {
 internal static readonly string legacy=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PipaFox.dat");
 internal static readonly string storage=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Dados");
 internal static string file=Path.Combine(storage,"PipaFox.dat");
 internal static string ReadSettings(string path){
  return Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(path),null,DataProtectionScope.CurrentUser));
 }
 internal static string Scratch(string extension){
  Directory.CreateDirectory(storage);
  return Path.Combine(storage,Guid.NewGuid().ToString("N")+extension);
 }
 internal static void Persist(Config c){
  var bytes=ProtectedData.Protect(Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(c)),null,DataProtectionScope.CurrentUser);
  string tmp=Scratch(".tmp");
  try{
   File.WriteAllBytes(tmp,bytes);
   if(File.Exists(file))File.Replace(tmp,file,null);else File.Move(tmp,file);
  }finally{if(File.Exists(tmp))File.Delete(tmp);}
 }
 internal static string LogFile {get{return Path.ChangeExtension(file,"chat");}}
 // Read a page backwards. The encrypted records are base64 lines.
 internal static List<string> Page(ref long cursor,int size,string path=null){
  var page=new List<string>(size);
  using(var stream=new FileStream(path??LogFile,FileMode.Open,FileAccess.Read,FileShare.ReadWrite)){
   if(cursor<0||cursor>stream.Length)cursor=stream.Length;
   long end=cursor,pos=end;
   var buffer=new byte[8192];
   while(pos>0&&page.Count<size){
    int count=(int)Math.Min(pos,buffer.Length);
    pos-=count;stream.Position=pos;
    int read=stream.Read(buffer,0,count);
    for(int i=read-1;i>=0&&page.Count<size;i--){
     if(buffer[i]!=10&&buffer[i]!=13)continue;
     long start=pos+i+1;
     if(end>start)page.Add(ReadLine(stream,start,end));
     end=start-1;
    }
   }
   if(page.Count<size&&end>0){page.Add(ReadLine(stream,0,end));end=0;}
   cursor=end;
  }
  return page;
 }
 static string ReadLine(FileStream stream,long start,long end){
  if(end-start>16777216)return "";
  stream.Position=start;
  var bytes=new byte[end-start];int total=0;
  while(total<bytes.Length){
   int n=stream.Read(bytes,total,bytes.Length-total);if(n==0)break;
   total+=n;
  }
  return Encoding.ASCII.GetString(bytes,0,total);
 }
 internal static void AppendChat(string text,bool user,string path=null){
  var clear=Encoding.UTF8.GetBytes((user?"U":"P")+text);
  var encrypted=ProtectedData.Protect(clear,null,DataProtectionScope.CurrentUser);
  File.AppendAllText(path??LogFile,Convert.ToBase64String(encrypted)+Environment.NewLine,Encoding.ASCII);
 }
 internal static string DecodeChat(string line){
  return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(line),null,DataProtectionScope.CurrentUser));
 }
}

