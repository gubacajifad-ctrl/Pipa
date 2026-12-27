using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Web.Script.Serialization;

// Only the window binding remains here. Scheduling and notifications run in Rust.
internal static class WindowsAgenda {
 internal static readonly string Exe=Executable();
 static string Executable(){using(var p=System.Diagnostics.Process.GetCurrentProcess())return p.MainModule.FileName;}
 static readonly bool Test=Path.GetFileName(Exe).Equals("PipaTeste.exe",StringComparison.OrdinalIgnoreCase);
 internal static readonly string Single=@"Local\PipaDesktop_v2"+(Test?"Test":"");
 internal static bool Active;
 internal static string Error;
 [DllImport("pipa_core.dll")] static extern int pipa_register(int test);
 [DllImport("pipa_core.dll")] static extern int pipa_agenda(int op,int test,byte[] input,int len);
 static int Call(int op,string input=null){
  var bytes=input==null?null:Encoding.UTF8.GetBytes(input);
  int result=pipa_agenda(op,Test?1:0,bytes,bytes==null?0:bytes.Length);
  if(result<0)throw new IOException("O Windows não conseguiu atualizar os lembretes.");
  return result;
 }
 internal static void Initialize(Config cfg){
  if(!Active)return;
  try{
   if(!cfg.agendaIds&&cfg.items.Exists(i=>i.time!="")){
    cfg.agendaIds=true;
    try{LocalStore.Persist(cfg);}catch{cfg.agendaIds=false;throw;}
   }
   Refresh(cfg);
  }catch(Exception e){Error="Não foi possível iniciar a agenda. "+e.Message;}
 }
 internal static void Refresh(Config cfg){
  if(!Active)return;
  try{
   Call(3,new JavaScriptSerializer().Serialize(new {cfg.reminders,cfg.items}));
   Error=null;
  }catch(Exception e){Error=e.Message;}
 }
 internal static bool Drain(Config cfg){
  if(Call(4)==0)return false;
  cfg.items=new JavaScriptSerializer().Deserialize<Config>(LocalStore.ReadSettings(LocalStore.file)).items;
  return true;
 }
 internal static string Stamp(DateTime t){return t.ToString("yyyyMMddHHmm",System.Globalization.CultureInfo.InvariantCulture);}
 internal static void Register(){Marshal.ThrowExceptionForHR(pipa_register(Test?1:0));}
 internal static int RegisterAgenda(){return Call(0);}
 internal static void Deliver(){Call(1);}
 internal static int ApplyNotification(string uri){return Call(2,uri);}
}
