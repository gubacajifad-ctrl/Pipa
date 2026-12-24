using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Text.RegularExpressions;

internal static class WorkspaceFiles {
 static readonly UTF8Encoding utf8=new UTF8Encoding(false,true);
 static readonly string[] editable={".txt",".md",".log",".csv"};
 static readonly string[] readable={".txt",".md",".log",".csv",".pdf",".png",".jpg",".jpeg",".docx",".xlsx",".pptx",".webp",".mp3",".mp4"};
 internal static string Root(string folder){
  if(string.IsNullOrWhiteSpace(folder)||!Regex.IsMatch(folder,@"^[A-Za-z]:[\\/]")||folder.Contains(".."))
   throw new ArgumentException("Escolha uma pasta local dedicada.");
  var root=new DirectoryInfo(folder);
  if(root.Parent==null||!root.Exists)throw new ArgumentException("A pasta precisa existir e não pode ser uma unidade inteira.");
  foreach(var reserved in new[]{Environment.SystemDirectory,Environment.GetFolderPath(Environment.SpecialFolder.Windows),LocalStore.storage,AppDomain.CurrentDomain.BaseDirectory}){
   string dir=reserved.TrimEnd('\\')+"\\";
   if((root.FullName.TrimEnd('\\')+"\\").StartsWith(dir,StringComparison.OrdinalIgnoreCase))throw new ArgumentException("Escolha uma pasta fora da instalação e do Windows.");
  }
  for(var d=root;d!=null;d=d.Parent)if((d.Attributes&FileAttributes.ReparsePoint)!=0)throw new ArgumentException("Use uma pasta sem links ou junções.");
  return root.FullName.TrimEnd('\\');
 }
 static string Target(string root,string name,bool folder=false){
  name=name.Trim().Replace('/','\\');
  if(name.Length==0||Path.IsPathRooted(name))throw new ArgumentException("Informe um nome relativo à pasta selecionada.");
  string path=root;
  foreach(string part in name.Split('\\')){
   if(part.Length==0||part.StartsWith(".")||part.EndsWith(".")||part.Trim()!=part||part.IndexOfAny(Path.GetInvalidFileNameChars())>=0||
     Regex.IsMatch(part,@"(?i)^(con|nul|aux|prn|lpt\d|com\d)(\.|$)|[\u202a-\u202e\u2066-\u2069]"))
    throw new ArgumentException("Nome de arquivo ou pasta inválido.");
   path=Path.Combine(path,part);
   if((path+"\\").StartsWith(AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase))
    throw new ArgumentException("A pasta de instalação da Pipa é protegida.");
   try{
    if((File.GetAttributes(path)&(FileAttributes.ReparsePoint|FileAttributes.Hidden|FileAttributes.System))!=0)
     throw new ArgumentException("Links e itens de sistema ou ocultos estão bloqueados.");
   }catch(FileNotFoundException){}catch(DirectoryNotFoundException){}
  }
  if(!Path.GetFullPath(path).StartsWith(root+"\\",StringComparison.OrdinalIgnoreCase))throw new ArgumentException("Fora da pasta escolhida.");
  if(!folder&&!readable.Contains(Path.GetExtension(path).ToLowerInvariant()))throw new ArgumentException("Tipo de arquivo não permitido.");
  return path;
 }
 internal static void CheckText(string folder,string name){
  var path=Target(Root(folder),name);
  if(!editable.Contains(Path.GetExtension(path).ToLowerInvariant())||!File.Exists(path))
   throw new ArgumentException("Use arquivos existentes .txt, .md, .csv ou .log dentro do projeto.");
 }
 internal static string Run(string folder,string action,string arg){
  string root=Root(folder);
  var parts=arg.Split(new[]{'|'},2);
  string name=parts[0].Trim();
  if(action=="list"){
   string dir=name==""?root:Target(root,name,true);
   var files=new DirectoryInfo(dir).EnumerateFileSystemInfos()
    .Where(f=>(f.Attributes&(FileAttributes.Hidden|FileAttributes.System|FileAttributes.ReparsePoint))==0&&!f.Name.StartsWith("."))
    .Take(51).Select(f=>f.Name+(f is DirectoryInfo?"/":"")).ToArray();
   return files.Length==0?"Pasta vazia.":string.Join("\n",files.Take(50))+(files.Length>50?"\n… mostrando os primeiros 50.":"");
  }
  string path=Target(root,name,action=="mkdir");
  if(action=="mkdir"){Directory.CreateDirectory(path);return "Pasta disponível: "+name;}
  string ext=Path.GetExtension(path).ToLowerInvariant();
  string content=parts.Length==2?parts[1].Trim():"";
  if(action=="move"||action=="copy"){
   string dest=Target(root,content);
   if(!string.Equals(ext,Path.GetExtension(dest),StringComparison.OrdinalIgnoreCase))throw new ArgumentException("Mantenha a extensão original.");
   if(action=="copy"&&new FileInfo(path).Length>104857600)throw new ArgumentException("Limite de 100 MB por cópia.");
   if(action=="copy")File.Copy(path,dest,false);else File.Move(path,dest);
   return (action=="copy"?"Arquivo copiado para ":"Arquivo movido para ")+content;
  }
  if(!editable.Contains(ext))throw new ArgumentException("Texto somente em .txt, .md, .csv ou .log.");
  if(action=="read"){
   using(var reader=new StreamReader(path,utf8,true)){
    char[] buffer=new char[6001];int count=reader.ReadBlock(buffer,0,buffer.Length);
    return name+"\n"+new string(buffer,0,Math.Min(count,6000))+(count>6000?"\n… prévia limitada.":"");
   }
  }
  if(action=="create"){
   using(var file=new FileStream(path,FileMode.CreateNew,FileAccess.Write))
   using(var writer=new StreamWriter(file,utf8))writer.Write(content);
   return "Arquivo criado: "+name;
  }
  if(action=="append"&&content.Length>0){
   if(new FileInfo(path).Length>1048576)throw new ArgumentException("Para adicionar texto, use um arquivo de até 1 MB.");
   string tmp=Path.Combine(Path.GetDirectoryName(path),Guid.NewGuid()+".tmp");
   try{
    var data=File.ReadAllBytes(path);
    utf8.GetCharCount(data);
    using(var output=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write)){
     output.Write(data,0,data.Length);
     byte[] tail=utf8.GetBytes((data.Length==0||data[data.Length-1]==10?"":Environment.NewLine)+content);
     output.Write(tail,0,tail.Length);
    }
    File.Replace(tmp,path,null);
   }finally{if(File.Exists(tmp))File.Delete(tmp);}
   return "Texto adicionado: "+name;
  }
  throw new ArgumentException("Use /anexar notas.txt | Texto a adicionar.");
 }
}
