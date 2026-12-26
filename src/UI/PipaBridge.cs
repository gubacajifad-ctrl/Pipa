using System;
using System.Windows;

// Temporary .NET boundary. The native host selects the entry point.
public static class PipaBridge {
 public static int Plugin(string unused){return Addon.Worker();}
 public static int Register(string unused){return Agenda(WindowsAgenda.RegisterAgenda);}
 public static int Deliver(string unused){return Agenda(()=>{WindowsAgenda.Deliver();return 0;});}
 public static int Action(string uri){return Agenda(()=>WindowsAgenda.ApplyNotification(uri));}
 static int Agenda(Func<int> work){
  WindowsAgenda.Active=true;
  try{return work();}catch(Exception e){Console.Error.WriteLine(e.Message);return 3;}
 }
 public static int Window(string mode){
  try{
   System.Net.ServicePointManager.SecurityProtocol=System.Net.SecurityProtocolType.Tls12;
   WindowsAgenda.Active=true;
   return Fox.ShowPipa(mode);
  }catch(Exception e){
   if(mode=="check")Console.Error.WriteLine(e);else MessageBox.Show(e.Message,"Pipa");
   return 1;
  }
 }
}
partial class Fox {
 internal static int ShowPipa(string mode){
  var ui=new Fox{openAgenda=mode=="agenda"};
  ui.Start(mode=="check");
  return mode=="check"&&!ui.renderVerified?4:0;
 }
}
