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
[assembly:AssemblyVersion("1.1.0.0")]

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
  if(Mutex.TryOpenExisting(@"Local\PipaDesktop_v2",out running)){
   running.Dispose();throw new IOException("Feche a Pipa pelo botão X do chat pequeno e tente novamente.");
  }
 }
#if REMOVE
 static void Uninstall(){
  Available();CheckFolder(root);CheckFolder(Path.Combine(root,"voz"));
  {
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
  string tmp=Path.Combine(Path.GetTempPath(),"Pipa-removed-"+Guid.NewGuid().ToString("N")+".tmp");
  File.Move(Self.Location,tmp);
  try{File.Delete(tmp);}catch(IOException){}catch(UnauthorizedAccessException){}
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
     using(var src=entry.Open())using(var dest=File.Create(path)){
      byte[] buffer=new byte[65536];int n;
      long total=zip.Entries.Sum(item=>item.Length);
      long copied=zip.Entries.Take(names.Count).Sum(item=>item.Length);
      int last=-1;
      while((n=src.Read(buffer,0,buffer.Length))>0){
       dest.Write(buffer,0,n);copied+=n;
       int value=(int)(70*copied/total);
       if(value!=last){progress(value);last=value;}
      }
     }
     if(new FileInfo(path).Length!=entry.Length)throw new InvalidDataException();
     names.Add(name);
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
    key.SetValue("DisplayName","Pipa");key.SetValue("DisplayVersion","1.1.0");
    key.SetValue("InstallLocation",root);key.SetValue("DisplayIcon",App);
    key.SetValue("UninstallString","\""+Remove+"\"");
   }
   progress(95);
  }catch{
   undo.Reverse();foreach(var rollback in undo)try{rollback();}catch{clean=false;}
   throw;
  }finally{
   if(clean)try{Directory.Delete(stage,true);}catch(IOException){}
  }
 }
 static void InitializeAgenda(){
  using(var p=Process.Start(new ProcessStartInfo(App,"--agenda-init"){WorkingDirectory=root,UseShellExecute=false,CreateNoWindow=true})){
   if(!p.WaitForExit(30000)||p.ExitCode!=0)throw new IOException("Os arquivos foram instalados, mas o Windows não confirmou os lembretes. Feche a Pipa e tente novamente.");
  }
 }
 static int Setup(){
  var f=new Form{Text="Instalação da Pipa",ClientSize=new Size(680,430),StartPosition=FormStartPosition.CenterScreen,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,AutoScaleMode=AutoScaleMode.Dpi,AutoScaleDimensions=new SizeF(96,96),Font=new Font("Segoe UI",10),BackColor=Color.White,ForeColor=Color.FromArgb(28,26,37),Icon=Icon.ExtractAssociatedIcon(Self.Location)};
  var brand=new Panel{Width=218,Height=368,BackColor=Color.FromArgb(22,20,31)};
  var fox=new Bitmap(Self.GetManifestResourceStream("fox"));
  brand.Paint+=(sender,e)=>{
   var g=e.Graphics;
   g.ScaleTransform(brand.Width/218f,brand.Height/368f);
   using(var accent=new SolidBrush(Color.FromArgb(255,163,96)))
   using(var dim=new SolidBrush(Color.FromArgb(65,58,83)))
   using(var word=new Font("Segoe UI",29,FontStyle.Bold,GraphicsUnit.Pixel)){
    for(int y=0;y<24;y++)for(int x=0;x<19;x++){
     int size=(x*7+y*13)%5==0?3:1;
     g.FillRectangle(dim,x*12,y*12,size,size);
    }
    foreach(Point p in new[]{new Point(33,83),new Point(174,46),new Point(143,236)}){
     g.FillRectangle(accent,p.X-4,p.Y,11,3);g.FillRectangle(accent,p.X,p.Y-4,3,11);
    }
    g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
    g.PixelOffsetMode=System.Drawing.Drawing2D.PixelOffsetMode.Half;
    g.DrawImage(fox,13,53,192,192);
    g.FillRectangle(accent,28,320,10,10);
    g.DrawString("Pipa",word,Brushes.White,45,305);
   }
  };
  var title=new Label{Text="Pipa 1.1.0",Left=244,Top=24,Width=414,Height=48,Font=new Font("Segoe UI",18,FontStyle.Bold)};
  var note=new Label{Text="Converse por voz ou texto, pesquise na internet e organize seus lembretes.\n\nA instalação vale só para você e não exige senha de administrador. Suas conversas e preferências serão mantidas.",Left=246,Top=86,Width=403,Height=141};
  var path=new Label{Text="Pasta de instalação\n"+root,Left=246,Top=233,Width=412,Height=61,Font=new Font("Segoe UI",9),ForeColor=Color.FromArgb(89,87,102),AutoEllipsis=true};
  var check=new CheckBox{Text="Criar atalho na Área de Trabalho",Checked=true,Left=246,Top=294,Width=410,Height=30};
  var bar=new ProgressBar{Left=246,Top=331,Width=406,Height=12,Visible=false,AccessibleName="Progresso da instalação"};
  var footer=new Panel{Top=368,Width=680,Height=62,BackColor=Color.FromArgb(244,244,247)};
  var cancel=new Button{Text="Cancelar",Left=552,Top=14,Width=106,Height=34,DialogResult=DialogResult.Cancel};
  var button=new Button{Text="Instalar",Left=430,Top=14,Width=112,Height=34};
  footer.Controls.AddRange(new Control[]{button,cancel});
  f.Controls.AddRange(new Control[]{brand,title,note,path,check,bar,footer});
  bool working=false,done=false;
  f.FormClosing+=(s,e)=>{e.Cancel=working;};
  button.Click+=(s,e)=>{
   if(done){
    try{Process.Start(new ProcessStartInfo(App){WorkingDirectory=root});f.Close();}
    catch(Exception ex){MessageBox.Show(f,ex.Message,"Pipa");}
    return;
   }
   bool shortcut=check.Checked;
   working=true;check.Enabled=button.Enabled=cancel.Enabled=false;
   button.Text="Instalando…";bar.Visible=true;bar.Value=0;
   note.Text="Preparando os arquivos do aplicativo e o modelo de voz em português…";
   var worker=new Thread(()=>{
    try{
     Install(shortcut,n=>f.BeginInvoke(new Action(()=>{bar.Value=n;if(n>=85)note.Text="Criando atalhos e configurando os lembretes…";})));
     InitializeAgenda();
     f.BeginInvoke(new Action(()=>{
      working=false;done=true;button.Enabled=cancel.Enabled=true;bar.Value=100;
      title.Text="Pipa instalada";button.Text="Abrir Pipa";cancel.Text="Fechar";check.Visible=false;
      note.Text="Clique na raposa para falar. Use o botão direito para abrir o chat ou dois cliques para entrar em tela cheia.\n\nPara começar, escolha seu provedor de IA nas configurações.";
     }));
    }catch(Exception err){f.BeginInvoke(new Action(()=>{
     working=false;button.Enabled=check.Enabled=cancel.Enabled=true;
     button.Text="Repetir";note.Text="Instalação incompleta. "+err.Message;bar.Visible=false;
     MessageBox.Show(f,err.Message,"Pipa");
    }));}
   });
   worker.SetApartmentState(ApartmentState.STA);worker.Start();
  };
  f.AcceptButton=button;f.CancelButton=cancel;Application.Run(f);fox.Dispose();return done?0:1;
 }
#endif
 [STAThread] static int Main(string[] args){
  Application.EnableVisualStyles();
  test=args.Length==1&&args[0]=="--self-test";
  if(test){
   string home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Pipa.InstallTest");
   CheckFolder(home);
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
    if(test){Install(true,n=>{});InitializeAgenda();}else return Setup();
#endif
    return 0;
   }
  }catch(Exception e){Console.Error.WriteLine(e);if(!test)MessageBox.Show(e.Message,"Pipa");return 1;}
 }
}
