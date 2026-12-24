using System;
using System.IO;
using System.Globalization;
using System.Security.Principal;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using Windows.Data.Xml.Dom;
using Windows.UI.Notifications;

// The executable is installed per-user. No command line contains reminder content.
internal static class NativeAgenda {
 static string Name {get{return "Pipa - Agenda"+(WindowsAgenda.Test?"Test":"")+" - "+WindowsIdentity.GetCurrent().User.Value;}}
 internal static void Register(){
  using(var key=Registry.CurrentUser.CreateSubKey(@"Software\Classes\AppUserModelId\"+WindowsAgenda.AppId)){
   key.SetValue("DisplayName",WindowsAgenda.Test?"Pipa Teste":"Pipa");
   key.SetValue("CustomActivator",WindowsAgenda.Test?"{462A17D3-6445-4781-9D68-F26751FA2307}":"{98906F38-C460-41A6-88A8-7E53C1F2B9E1}");
  }
  using(var key=Registry.CurrentUser.CreateSubKey(@"Software\Classes\"+WindowsAgenda.Scheme)){
   key.SetValue("","URL:Pipa Agenda");key.SetValue("URL Protocol","");
   using(var cmd=key.CreateSubKey(@"shell\open\command"))cmd.SetValue("","\""+WindowsAgenda.Exe+"\" --agenda-action \"%1\"");
  }
  ToastNotificationManager.CreateToastNotifier(WindowsAgenda.AppId);
 }
 static void Release(object o){if(o!=null&&Marshal.IsComObject(o))Marshal.ReleaseComObject(o);}
 internal static void Schedule(DateTime? date){
  dynamic service=null,root=null,task=null,settings=null,trigger=null,action=null,registration=null;
  try{
   service=Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service"));
   service.Connect();
   root=service.GetFolder("\\");
   if(!date.HasValue){
    try{root.DeleteTask(Name,0);}
    catch(FileNotFoundException){}
    catch(COMException e){if((uint)e.HResult!=0x80070002)throw;}
    return;
   }
   var when=date.Value;
   var earliest=DateTime.Now.AddSeconds(3);
   if(when<earliest)when=earliest;
   task=service.NewTask(0);
   task.RegistrationInfo.Description="Pipa · Próximo lembrete. Sem repetição periódica.";
   settings=task.Settings;
   settings.DisallowStartIfOnBatteries=false;
   settings.StopIfGoingOnBatteries=false;
   settings.StartWhenAvailable=true;
   settings.ExecutionTimeLimit="PT3M";
   settings.MultipleInstances=1;
   settings.RestartInterval="PT1M";
   settings.RestartCount=2;
   trigger=task.Triggers.Create(1);
   trigger.StartBoundary=when.ToString("yyyy-MM-dd'T'HH:mm:ss",CultureInfo.InvariantCulture);
   trigger.EndBoundary=when.Date.AddDays(2).ToString("yyyy-MM-dd'T'HH:mm:ss",CultureInfo.InvariantCulture);
   action=task.Actions.Create(0);
   action.Path=WindowsAgenda.Exe;
   action.WorkingDirectory=Path.GetDirectoryName(WindowsAgenda.Exe);
   action.Arguments="--agenda-deliver";
   registration=root.RegisterTaskDefinition(Name,task,6,null,null,3);
  }finally{
   Release(registration);Release(action);Release(trigger);Release(settings);Release(task);Release(root);Release(service);
  }
 }
 internal static void Show(string xml,string tag){
  var doc=new XmlDocument();
  doc.LoadXml(xml);
  var toast=new ToastNotification(doc){Tag=tag.Substring(0,16)};
  ToastNotificationManager.CreateToastNotifier(WindowsAgenda.AppId).Show(toast);
 }
}
