using System;
using System.Windows;

// Temporary .NET boundary. The native host selects the entry point.
public static class PipaBridge {
 public static int Plugin(string unused){return Addon.Worker();}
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
