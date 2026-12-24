using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Globalization;
using System.Diagnostics;
using System.Security;
using System.Threading;
using System.Web.Script.Serialization;


internal static class WindowsAgenda {
 internal static readonly string Exe=typeof(WindowsAgenda).Assembly.Location;
 internal static readonly bool Test=Path.GetFileName(Exe).Equals("PipaTeste.exe",StringComparison.OrdinalIgnoreCase);
 static readonly string suffix=Test?"Test":"";
 internal static readonly string Scheme="pipa-agenda"+suffix.ToLowerInvariant();
 internal static readonly string AppId="Pipa.Desktop.Agenda"+suffix;
 internal static readonly string Single=@"Local\PipaDesktop_v2"+suffix;
 static readonly string folder=Path.Combine(LocalStore.storage,"Agenda"+suffix);
 static readonly CultureInfo inv=CultureInfo.InvariantCulture;
 internal static string Stamp(DateTime t){return t.ToString("yyyyMMddHHmm",inv);}
 static DateTime ReadStamp(string value){return DateTime.ParseExact(value,"yyyyMMddHHmm",inv);}
 internal static bool Active;
 internal static string Error;
 static string nextFile{get{return Path.Combine(folder,"next.txt");}}
 internal sealed class Due {
  public Item Item;
  public string Day;
  public DateTime At;
 }
 internal static IEnumerable<Due> Upcoming(Config cfg,DateTime from){
  if(!cfg.reminders)yield break;
  foreach(var i in cfg.items){
   if(i.time=="")continue;
   DateTime start;
   if(!DateTime.TryParseExact(i.date+" "+i.time,"yyyy-MM-dd HH:mm",inv,DateTimeStyles.None,out start))continue;
   if(i.snooze!=""&&!i.Finished(i.snoozeDay)){
    var later=ReadStamp(i.snooze);
    if(later>=from)yield return new Due{Item=i,Day=i.snoozeDay,At=later};
   }
   if(i.daily&&start.Date<from.Date)start=from.Date+start.TimeOfDay;
   while(start<from||i.Finished(Agenda.Key(start))||i.snoozeDay==Agenda.Key(start)){
    if(!i.daily||start.Date==DateTime.MaxValue.Date){start=DateTime.MinValue;break;}
    start=start.AddDays(1);
   }
   if(start!=DateTime.MinValue)yield return new Due{Item=i,Day=Agenda.Key(start),At=start};
  }
 }
 static string Marker(Due d){return Path.Combine(folder,d.Item.id+"."+Stamp(d.At)+".sent");}
 static void Plan(Config cfg,DateTime from,bool retain=true){
  Directory.CreateDirectory(folder);
  if(retain&&File.Exists(nextFile)){
   DateTime earlier;
   if(DateTime.TryParseExact(File.ReadAllText(nextFile),"yyyyMMddHHmm",inv,DateTimeStyles.None,out earlier)&&earlier<from&&earlier>=from.AddDays(-1))from=earlier;
  }
  var due=Upcoming(cfg,from).OrderBy(x=>x.At).FirstOrDefault();
  if(due!=null&&File.Exists(Marker(due))){
   var after=due.At.AddMinutes(1);
   due=Upcoming(cfg,from).Where(x=>x.At<after&&!File.Exists(Marker(x))).Concat(Upcoming(cfg,after)).OrderBy(x=>x.At).FirstOrDefault();
  }
  if(due==null){NativeAgenda.Schedule(null);File.Delete(nextFile);return;}
  var tmp=nextFile+".tmp";
  File.WriteAllText(tmp,Stamp(due.At));
  try{
   NativeAgenda.Schedule(due.At);
   if(File.Exists(nextFile))File.Replace(tmp,nextFile,null);else File.Move(tmp,nextFile);
  }finally{if(File.Exists(tmp))File.Delete(tmp);}
 }
 static Config Load(){
  return new JavaScriptSerializer().Deserialize<Config>(LocalStore.ReadSettings(LocalStore.file));
 }
 static void Locked(Action run){
  using(var gate=new Mutex(false,Single+"Agenda")){
   try{if(!gate.WaitOne(15000))throw new TimeoutException();}catch(AbandonedMutexException){}
   try{run();}finally{gate.ReleaseMutex();}
  }
 }
 internal static void Initialize(Config cfg){
  if(!Active)return;
  try{
   if(cfg.items.Any(i=>i.time!="")&&!cfg.agendaIds){
    cfg.agendaIds=true;
    try{LocalStore.Persist(cfg);}catch{cfg.agendaIds=false;throw;}
   }
   Refresh(cfg);
  }catch(Exception e){Error="Não foi possível iniciar a agenda. "+e.Message;}
 }
 internal static void Refresh(Config cfg){
  if(!Active)return;
  try{
   Locked(()=>Plan(cfg,ReadStamp(Stamp(DateTime.Now))));
   Error=null;
  }catch(Exception e){if(Test)Console.Error.WriteLine(e);Error="O Windows não agendou os lembretes. "+e.Message;}
 }
 internal static string ToastXml(string title,string token,string time){
  var link=Scheme+":";
  return "<toast scenario=\"reminder\" activationType=\"protocol\" launch=\""+link+"open\"><visual><binding template=\"ToastGeneric\"><text>"+SecurityElement.Escape(title)+"</text><text>Agenda da Pipa · "+time+"</text></binding></visual><actions>"+
   "<action activationType=\"protocol\" content=\"Adiar 10 min\" arguments=\""+link+"later-"+token+"\"/>"+
   "<action activationType=\"protocol\" content=\"Concluir\" arguments=\""+link+"done-"+token+"\"/></actions></toast>";
 }
 static string Ticket(Due d){return d.Item.id+"|"+d.Day+"|"+Stamp(d.At);}
 static void Deliver(){

  Locked(()=>{
   if(!File.Exists(nextFile)){Plan(Load(),ReadStamp(Stamp(DateTime.Now)));return;}
   var stamp=File.ReadAllText(nextFile);
   var at=ReadStamp(stamp);
   if(at>DateTime.Now){NativeAgenda.Schedule(at);return;}
   var cfg=Load();Directory.CreateDirectory(folder);
   var now=ReadStamp(Stamp(DateTime.Now));
   if(at<now.AddDays(-1))at=now.AddDays(-1);
   foreach(var path in Directory.GetFiles(folder,"*.ticket"))if(File.GetLastWriteTime(path)<DateTime.Now.AddDays(-2))File.Delete(path);
   foreach(var d in Upcoming(cfg,at).Where(x=>x.At<=now)){
    var token=Guid.NewGuid().ToString("N");
    var marker=Marker(d);
    if(File.Exists(marker))continue;
    File.WriteAllText(Path.Combine(folder,token+".ticket"),Ticket(d));
    var xml=ToastXml(d.Item.title,token,d.At.ToString("dd/MM HH:mm",inv));
    NativeAgenda.Show(xml,token);
    File.WriteAllText(marker,"");
   }
   foreach(var path in Directory.GetFiles(folder,"*.sent"))if(File.GetLastWriteTime(path)<DateTime.Now.AddDays(-2))File.Delete(path);
   Plan(cfg,now.AddMinutes(1),false);
  });

 }
 internal static bool Queue(string uri){
  var match=Regex.Match(uri,"^"+Scheme+@":(done|later)-([a-f0-9]{32})\z");
  if(!match.Success)return false;
  string token=match.Groups[2].Value;
  var ticket=Path.Combine(folder,token+".ticket");
  if(!File.Exists(ticket)||File.GetLastWriteTime(ticket)<DateTime.Now.AddDays(-2))return false;
  File.Move(ticket,Path.Combine(folder,token+"."+match.Groups[1].Value+".request"));return true;
 }
 internal static bool Drain(Config cfg){
  if(!Directory.Exists(folder))return false;
  bool changed=false;
  foreach(var path in Directory.GetFiles(folder,"*.request")){
   var parts=File.ReadAllText(path).Split('|');
   if(parts.Length==3&&cfg.reminders){
    var at=ReadStamp(parts[2]);
    var hit=Upcoming(cfg,at).FirstOrDefault(x=>x.At==at&&Ticket(x)==string.Join("|",parts));
    if(hit!=null){
     var i=hit.Item;
     if(path.EndsWith(".done.request")){
      i.SetDone(hit.Day,true);
      if(i.snoozeDay==hit.Day)i.snooze=i.snoozeDay="";
     }else{
      i.snooze=Stamp(DateTime.Now.AddMinutes(10));i.snoozeDay=hit.Day;
     }
     LocalStore.Persist(cfg);changed=true;
    }
   }
   File.Delete(path);
  }
  if(changed)Refresh(cfg);
  return changed;
 }
 internal static int Command(string[] args){
  Active=true;
  try{
   if(args[0]=="--agenda-deliver"){Deliver();return 0;}
   if(args[0]=="--agenda-init"){
    NativeAgenda.Register();
    Initialize(File.Exists(LocalStore.file)?Load():new Config());
    return Error==null?0:1;
   }
   if(args.Length!=2||args[0]!="--agenda-action")return 2;
   if(!Queue(args[1]))return 2;
   using(var gate=new Mutex(false,Single)){
    bool owned;
    try{owned=gate.WaitOne(300);}catch(AbandonedMutexException){owned=true;}
    if(owned)try{Drain(Load());}finally{gate.ReleaseMutex();}
    else using(var signal=new EventWaitHandle(false,EventResetMode.AutoReset,Single+"Pending"))signal.Set();
   }
   return Error==null?0:1;
  }catch(Exception e){if(Test)Console.Error.WriteLine(e);return 3;}
 }
}
