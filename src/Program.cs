using System;
using System.Windows;
using System.Threading;

partial class Fox {
 [STAThread] static int Main(string[] args){
  if(args.Length==1&&args[0]=="--plugin-worker")return Addon.Worker();
  try{
   System.Net.ServicePointManager.SecurityProtocol=System.Net.SecurityProtocolType.Tls12;
   if(args.Length==2&&args[0]=="--agenda-action"&&args[1]==WindowsAgenda.Scheme+":open")args=new[]{"--open-agenda"};
   if(args.Length==1&&args[0]=="--agenda-deliver"||args.Length==2&&args[0]=="--agenda-action")return WindowsAgenda.Command(args);
   WindowsAgenda.Active=true;
   bool created;
   using(var mutex=new Mutex(true,WindowsAgenda.Single,out created)){
    if(!created){if(args.Length==1&&args[0]=="--open-agenda"){using(var signal=new EventWaitHandle(false,EventResetMode.AutoReset,WindowsAgenda.Single+"Open"))signal.Set();return 0;}MessageBox.Show("A Pipa já está aberta. Clique duas vezes na raposa para abrir a tela cheia.","Pipa");return 0;}
    if(args.Length==1&&args[0]=="--agenda-init")return WindowsAgenda.Command(args);
    var ui=new Fox{openAgenda=args.Length==1&&args[0]=="--open-agenda"};
    bool check=args.Length==1&&args[0]=="--check-ui";
    ui.Start(check);
    if(check&&!ui.renderVerified)return 4;
    return 0;
   }
  }catch(Exception e){MessageBox.Show(e.Message,"Pipa");return 1;}
 }
}
