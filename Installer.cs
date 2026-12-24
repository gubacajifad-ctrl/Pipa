using System;
using System.IO;
using System.IO.Compression;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;
using System.Diagnostics;
using System.Security.Principal;
[assembly:AssemblyTitle("Pipa para Windows")]
[assembly:AssemblyProduct("Pipa")]
[assembly:AssemblyVersion("1.0.0.0")]

static class Installer {
 static readonly Assembly Self=Assembly.GetExecutingAssembly();
 static string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","Pipa");
 static string desktop=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
 static string menu=Environment.GetFolderPath(Environment.SpecialFolder.Programs);
 static string registration=@"Software\Microsoft\Windows\CurrentVersion\Uninstall\Pipa.Desktop";
 static string App {get{return Path.Combine(root,"Pipa.exe");}}
 static string Remove {get{return Path.Combine(root,"Remover-Pipa.exe");}}
 static bool test;
 static void CheckFolder(string dir){
  if(Directory.Exists(dir)&&(File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)
   throw new IOException("A pasta de destino é um link. Verifique "+dir);
 }
 static void Shortcut(string dir,bool remove,List<Action> undo){
  if(string.IsNullOrWhiteSpace(dir))return;
  Directory.CreateDirectory(dir);
  string path=Path.Combine(dir,"Pipa.lnk");
  dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
  dynamic link=shell.CreateShortcut(path);
  bool exists=File.Exists(path);
  if(exists&&!string.Equals((string)link.TargetPath,App,StringComparison.OrdinalIgnoreCase))return;
  if(remove){if(exists)File.Delete(path);return;}
  byte[] old=exists?File.ReadAllBytes(path):null;
  undo.Add(()=>{if(old==null)File.Delete(path);else File.WriteAllBytes(path,old);});
  link.TargetPath=App;link.WorkingDirectory=root;link.IconLocation=Path.Combine(root,"Pipa.ico")+",0";link.Save();
 }
 static void Available(){
  Mutex running;
  if(!test&&Mutex.TryOpenExisting(@"Local\PipaDesktop_v2",out running)){
   running.Dispose();throw new IOException("Feche a Pipa pelo botão X do chat pequeno e tente novamente.");
  }
 }
#if REMOVE
 static void Uninstall(){
  Available();CheckFolder(root);CheckFolder(Path.Combine(root,"voz"));
  if(!test){
   string scheme=@"Software\Classes\pipa-agenda";
   string cmd=Registry.GetValue(@"HKEY_CURRENT_USER\"+scheme+@"\shell\open\command","",null) as string;
   if(cmd!=null&&cmd.StartsWith("\""+App+"\"",StringComparison.OrdinalIgnoreCase)){
    dynamic scheduler=Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service"));
    scheduler.Connect();
    try{scheduler.GetFolder("\\").DeleteTask("Pipa - Agenda - "+WindowsIdentity.GetCurrent().User.Value,0);}
    catch(Exception e){if(e.HResult!=unchecked((int)0x80070002))throw;}
    Registry.CurrentUser.DeleteSubKeyTree(scheme,false);
    Registry.CurrentUser.DeleteSubKeyTree(@"Software\Classes\AppUserModelId\Pipa.Desktop.Agenda",false);
   }
  }
  using(var reader=new StreamReader(Self.GetManifestResourceStream("files"))){
   string name;
   while((name=reader.ReadLine())!=null)File.Delete(Path.Combine(root,name));
  }
  Shortcut(desktop,true,null);Shortcut(menu,true,null);
  Registry.CurrentUser.DeleteSubKeyTree(registration,false);
  string voice=Path.Combine(root,"voz");
  if(Directory.Exists(voice)&&!Directory.EnumerateFileSystemEntries(voice).Any())Directory.Delete(voice);
  File.Move(Self.Location,Path.Combine(Path.GetTempPath(),"Pipa-"+Guid.NewGuid().ToString("N")+".tmp"));
 }
#else
 static void Install(bool shortcut,Action<int> progress){
  Available();CheckFolder(root);CheckFolder(Path.Combine(root,"voz"));
  Directory.CreateDirectory(root);
  var stage=Directory.CreateDirectory(Path.Combine(root,".setup-"+Guid.NewGuid().ToString("N"))).FullName;
  var undo=new List<Action>();
  bool clean=true;
  try{
   var names=new List<string>();
   using(var zip=new ZipArchive(Self.GetManifestResourceStream("payload"),ZipArchiveMode.Read)){
    foreach(var entry in zip.Entries){
     string name=entry.FullName.Replace('/','\\');
     string parent=Path.GetDirectoryName(name);
     if((parent!=""&&parent!="voz")||name.Contains("..")||name.Contains(":")||name.StartsWith("\\"))throw new InvalidDataException();
     string path=Path.Combine(stage,name);
     Directory.CreateDirectory(Path.GetDirectoryName(path));
     using(var src=entry.Open())using(var dest=File.Create(path))src.CopyTo(dest);
     if(new FileInfo(path).Length!=entry.Length)throw new InvalidDataException();
     names.Add(name);progress(70*names.Count/zip.Entries.Count);
    }
   }
   using(var src=Self.GetManifestResourceStream("uninstall"))using(var dest=File.Create(Path.Combine(stage,"Remover-Pipa.exe")))src.CopyTo(dest);
   names.Add("Remover-Pipa.exe");
   Available();
   foreach(var name in names){
    string path=Path.Combine(root,name),backup=Path.Combine(stage,"old-"+undo.Count);
    Directory.CreateDirectory(Path.GetDirectoryName(path));
    if(File.Exists(path))File.Move(path,backup);
    undo.Add(()=>{File.Delete(path);if(File.Exists(backup))File.Move(backup,path);});
    File.Move(Path.Combine(stage,name),path);
   }
   progress(85);
   Directory.CreateDirectory(Path.Combine(root,"Dados"));
   Shortcut(menu,false,undo);if(shortcut)Shortcut(desktop,false,undo);
   using(var key=Registry.CurrentUser.CreateSubKey(registration)){
    key.SetValue("DisplayName","Pipa");key.SetValue("DisplayVersion","1.0.0");
    key.SetValue("InstallLocation",root);key.SetValue("DisplayIcon",App);
    key.SetValue("UninstallString","\""+Remove+"\"");
   }
   progress(100);
  }catch{
   undo.Reverse();foreach(var rollback in undo)try{rollback();}catch{clean=false;}
   throw;
  }finally{
   if(clean)try{Directory.Delete(stage,true);}catch(IOException){}
  }
 }
 static int Setup(){
  var f=new Form{Text="Instalar Pipa",ClientSize=new Size(492,294),StartPosition=FormStartPosition.CenterScreen,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,Font=new Font("Segoe UI",10),BackColor=Color.FromArgb(28,27,36),ForeColor=Color.White,Icon=Icon.ExtractAssociatedIcon(Self.Location)};
  var title=new Label{Text="Pipa para Windows",Left=88,Top=23,Width=380,Height=40,Font=new Font("Segoe UI",19,FontStyle.Bold)};
  var note=new Label{Text="Instalação para este usuário. Suas conversas e preferências serão mantidas.",Left=24,Top=80,Width=444,Height=48};
  var path=new Label{Text=root,Left=24,Top=130,Width=444,Height=40,AutoEllipsis=true,ForeColor=Color.LightGray};
  var check=new CheckBox{Text="Criar atalho na Área de Trabalho",Checked=true,Left=24,Top=172,Width=420,Height=32};
  var bar=new ProgressBar{Left=24,Top=211,Width=444,Height=5};
  var button=new Button{Text="Instalar",Left=290,Top=230,Width=178,Height=42,BackColor=Color.PeachPuff,ForeColor=Color.Black,FlatStyle=FlatStyle.Flat};
  f.Controls.AddRange(new Control[]{new PictureBox{Image=f.Icon.ToBitmap(),Left=23,Top=12,Width=60,Height=60,SizeMode=PictureBoxSizeMode.Zoom},title,note,path,check,bar,button});
  bool working=false,done=false;
  f.FormClosing+=(s,e)=>{e.Cancel=working;};
  button.Click+=(s,e)=>{
   if(done){Process.Start(new ProcessStartInfo(App){WorkingDirectory=root});f.Close();return;}
   bool shortcut=check.Checked;
   working=true;check.Enabled=button.Enabled=false;button.Text="Instalando…";
   var worker=new Thread(()=>{
    try{
     Install(shortcut,n=>f.BeginInvoke(new Action(()=>bar.Value=n)));
     using(var p=Process.Start(new ProcessStartInfo(App,"--agenda-init"){WorkingDirectory=root,UseShellExecute=false,CreateNoWindow=true})){
      if(!p.WaitForExit(30000)||p.ExitCode!=0)throw new IOException("A Pipa foi instalada, mas o Windows não confirmou os lembretes. Feche a Pipa e tente instalar novamente.");
     }
     f.BeginInvoke(new Action(()=>{working=false;done=true;button.Enabled=true;button.Text="Abrir Pipa";note.Text="Instalação concluída. Clique duas vezes na raposa para abrir a tela cheia.";check.Visible=false;}));
    }catch(Exception err){f.BeginInvoke(new Action(()=>{working=false;button.Enabled=check.Enabled=true;button.Text="Tentar novamente";MessageBox.Show(f,err.Message,"Pipa");}));}
   });
   worker.SetApartmentState(ApartmentState.STA);worker.Start();
  };
  f.AcceptButton=button;Application.Run(f);return done?0:1;
 }
#endif
 [STAThread] static int Main(string[] args){
  Application.EnableVisualStyles();
  test=args.Length==1&&args[0]=="--self-test";
  if(test){
   string home=Path.Combine(Path.GetTempPath(),"Pipa-Installer-Check");
   root=Path.Combine(home,"Pipa");desktop=Path.Combine(home,"Desktop");menu=Path.Combine(home,"Menu");registration=@"Software\PipaInstallerCheck";
  }
  try{
   bool first;
   using(var mutex=new Mutex(true,@"Local\Pipa.Setup"+(test?".Test":""),out first)){
    if(!first)return 2;
#if REMOVE
    if(!string.Equals(Remove,Self.Location,StringComparison.OrdinalIgnoreCase))return 3;
    if(test||MessageBox.Show("Remover a Pipa deste computador? As conversas e preferências ficarão salvas.","Pipa",MessageBoxButtons.YesNo)==DialogResult.Yes)Uninstall();
#else
    if(test)Install(true,n=>{});else return Setup();
#endif
    return 0;
   }
  }catch(Exception e){if(!test)MessageBox.Show(e.Message,"Pipa");return 1;}
 }
}
