using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Globalization;
using System.Diagnostics;
using System.Security;
using System.Security.Principal;
using System.Runtime.InteropServices;
using System.Threading;
using System.Web.Script.Serialization;


internal static class WindowsAgenda {
 internal static readonly string Exe=Executable();
 static string Executable(){using(var process=Process.GetCurrentProcess())return process.MainModule.FileName;}
 internal static readonly bool Test=Path.GetFileName(Exe).Equals("PipaTeste.exe",StringComparison.OrdinalIgnoreCase);
 static readonly string suffix=Test?"Test":"";
 internal static readonly string Scheme="pipa-agenda"+suffix.ToLowerInvariant();
 [DllImport("pipa_core.dll")] static extern int pipa_register(int test);
 [DllImport("pipa_core.dll",CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int pipa_schedule(string name,string start,string end);
 [DllImport("pipa_core.dll",CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int pipa_toast(int test,string xml,string tag);
 internal static void Register(){Marshal.ThrowExceptionForHR(pipa_register(Test?1:0));}
 static void Schedule(DateTime? date){
  string name;
  using(var user=WindowsIdentity.GetCurrent())name="Pipa - Agenda"+suffix+" - "+user.User.Value;
  string start=null,end=null;
  if(date.HasValue){
   var earliest=DateTime.Now.AddSeconds(3);
   var at=date.Value<earliest?earliest:date.Value;
   const string format="yyyy-MM-dd'T'HH:mm:ss";
   start=at.ToString(format,inv);
   end=at.Date.AddDays(2).ToString(format,inv);
  }
  Marshal.ThrowExceptionForHR(pipa_schedule(name,start,end));
 }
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
 [System.Runtime.InteropServices.DllImport("pipa_core.dll")]
 static extern long pipa_next(long start,long from,int daily,int done,[System.Runtime.InteropServices.In, System.Runtime.InteropServices.Out] int[] skip,int count);
 static int DayIndex(string day){
  DateTime value;
  return DateTime.TryParseExact(day,"yyyy-MM-dd",inv,DateTimeStyles.None,out value)?(int)(value.Ticks/TimeSpan.TicksPerDay):-1;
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
   int[] skip=null;
   if(i.daily&&i.completed.Count!=0||!string.IsNullOrEmpty(i.snoozeDay)){
    int n=i.daily?i.completed.Count:0;
    skip=new int[n+(string.IsNullOrEmpty(i.snoozeDay)?0:1)];
    for(int k=0;k<n;k++)skip[k]=DayIndex(i.completed[k]);
    if(n<skip.Length)skip[n]=DayIndex(i.snoozeDay);
   }
   long next=pipa_next(start.Ticks,from.Ticks,i.daily?1:0,i.done?1:0,skip,skip==null?0:skip.Length);
   if(next>=0){
    var at=new DateTime(next,i.daily&&start.Date<from.Date?from.Kind:start.Kind);
    yield return new Due{Item=i,Day=Agenda.Key(at),At=at};
   }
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
  if(due==null){Schedule(null);File.Delete(nextFile);return;}
  var tmp=nextFile+".tmp";
  File.WriteAllText(tmp,Stamp(due.At));
  try{
   Schedule(due.At);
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
 internal static void Deliver(){

  Locked(()=>{
   if(!File.Exists(nextFile)){Plan(Load(),ReadStamp(Stamp(DateTime.Now)));return;}
   var stamp=File.ReadAllText(nextFile);
   var at=ReadStamp(stamp);
   if(at>DateTime.Now){Schedule(at);return;}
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
    Marshal.ThrowExceptionForHR(pipa_toast(Test?1:0,xml,token.Substring(0,16)));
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
 internal static int RegisterAgenda(){
  Register();
  Initialize(File.Exists(LocalStore.file)?Load():new Config());
  return Error==null?0:1;
 }
 internal static int ApplyNotification(string uri){
   if(!Queue(uri))return 2;
   using(var gate=new Mutex(false,Single)){
    bool owned;
    try{owned=gate.WaitOne(300);}catch(AbandonedMutexException){owned=true;}
    if(owned)try{Drain(Load());}finally{gate.ReleaseMutex();}
    else using(var signal=new EventWaitHandle(false,EventResetMode.AutoReset,Single+"Pending"))signal.Set();
   }
   return Error==null?0:1;
 }
}
