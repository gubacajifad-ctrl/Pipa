using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;

internal static class LocalStore {
 internal static readonly string legacy=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PipaFox.dat");
 internal static readonly string storage=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Dados");
 internal static string file=Path.Combine(storage,"PipaFox.dat");
 internal static string LogFile {get{return Path.ChangeExtension(file,"chat");}}
 internal static string Scratch(string extension){
  Directory.CreateDirectory(storage);
  return Path.Combine(storage,Guid.NewGuid().ToString("N")+extension);
 }
 enum Op { Read,Save,Append,Decode,Page,Index,RemoveChat,Title,Messages }
 delegate void Sink(IntPtr buffer,int length);
 [DllImport("pipa_core.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
 static extern long pipa_store(Op op,string path,UIntPtr n,string temp,UIntPtr m,byte[] bytes,UIntPtr size,long cursor,int count,Sink sink);
 static long Call(Op op,string path,Action<string> accept=null,byte[] bytes=null,string temp=null,long cursor=0,int count=0){
  var next=pipa_store(op,path,(UIntPtr)path.Length,temp,(UIntPtr)(temp==null?0:temp.Length),bytes,(UIntPtr)(bytes==null?0:bytes.Length),cursor,count,(ptr,len)=>{
   var data=new byte[len];
   if(len>0)Marshal.Copy(ptr,data,0,len);
   try{accept(Encoding.UTF8.GetString(data));}finally{Array.Clear(data,0,len);}
  });
  if(next<0)throw new IOException("Não foi possível acessar os dados locais da Pipa. Confira o arquivo e as permissões da conta do Windows.");
  return next;
 }
 internal static List<string> ChatIndex(){
  var rows=new List<string>();Call(Op.Index,file,rows.Add);return rows;
 }
 internal static string Title(string text){
  string title=null;Call(Op.Title,file,s=>title=s,Encoding.UTF8.GetBytes(text));return title;
 }
 internal static void RemoveChat(string path){Call(Op.RemoveChat,path);}
 internal static void SaveMetadata(string path,string data){
  Call(Op.Save,path+".meta",null,Encoding.UTF8.GetBytes(data),Scratch(".tmp"));
 }
 internal static string ReadSettings(string path){
  string result=null;Call(Op.Read,path,s=>result=s);return result;
 }
 internal static void Persist(Config c){
  Call(Op.Save,file,null,Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(c)),Scratch(".tmp"));
 }
 internal static List<string> Page(ref long cursor,int size,string path=null){
  var page=new List<string>(size);
  if(size>0)cursor=Call(path==null?Op.Page:Op.Messages,path??LogFile,page.Add,null,null,cursor,size);
  return page;
 }
 internal static void AppendChat(string text,bool user,string path=null){
  Call(Op.Append,path??LogFile,null,Encoding.UTF8.GetBytes((user?"U":"P")+text));
 }
 internal static string DecodeChat(string line){
  string result=null;Call(Op.Decode,LogFile,s=>result=s,Encoding.ASCII.GetBytes(line.Trim()));return result;
 }
}
