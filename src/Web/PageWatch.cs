using System;
using System.Text;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

public sealed class PageWatch {
 public string url="",digest="",status="",lastChange="";
 public int minutes=60;
 public long due;
 public bool enabled;
 internal static bool Valid(string raw){
  return !string.IsNullOrWhiteSpace(raw)&&raw.Length<=1024&&Reader.InformationLink(raw)&&!raw.Contains("?")&&!raw.Contains("#")&&!LitePage.SearchAddress(raw);
 }
 internal bool Allowed(Config config){
  return enabled&&config.mode==2&&config.computer.Permission("browse")==2&&Valid(url)&&minutes>=15&&minutes<=1440;
 }
 internal bool Accept(string text,DateTime now){
  if(string.IsNullOrWhiteSpace(text))throw new ArgumentException("Sem texto");
  string next;
  using(var hash=SHA256.Create())next=Convert.ToBase64String(hash.ComputeHash(Encoding.UTF8.GetBytes(text)));
  bool changed=digest!=""&&digest!=next;
  status=(digest==""?"Primeira leitura":changed?"Texto alterado":"Sem alteração")+" • "+now.ToString("dd/MM HH:mm");
  if(changed)lastChange=now.ToString("dd/MM/yyyy HH:mm");
  digest=next;
  return changed;
 }
}

partial class Fox {
 DispatcherTimer watchTimer;
 CancellationTokenSource watchRequest;
 string watchError="";
 void ScheduleWatch(){
  if(watchTimer!=null)watchTimer.Stop();
  if(watchRequest!=null){watchRequest.Cancel();watchRequest=null;}
  if(!WindowsAgenda.Active||!ready||closing||!cfg.watch.Allowed(cfg))return;
  if(watchTimer==null){
   watchTimer=new DispatcherTimer();
   watchTimer.Tick+=delegate{watchTimer.Stop();ReadWatch();};
  }
  long seconds=cfg.watch.due-DateTime.UtcNow.Ticks/TimeSpan.TicksPerSecond;
  watchTimer.Interval=TimeSpan.FromSeconds(Math.Max(1,Math.Min(seconds,86400)));
  watchTimer.Start();
 }
 async void ReadWatch(){
  var job=cfg.watch;
  if(!job.Allowed(cfg)||closing)return;
  using(var request=new CancellationTokenSource(TimeSpan.FromSeconds(25))){
   watchRequest=request;
   bool changed=false;
   try{
    var page=await LitePage.Fetch(job.url,request.Token,true);
    if(request.IsCancellationRequested||job!=cfg.watch||closing||!job.Allowed(cfg))return;
    changed=job.Accept(page.Text,DateTime.Now);
   }catch(Exception){
    if(watchRequest!=request||closing||job!=cfg.watch)return;
    job.status="Leitura indisponível • "+DateTime.Now.ToString("dd/MM HH:mm");
   }finally{if(watchRequest==request)watchRequest=null;}
   job.due=DateTime.UtcNow.AddMinutes(job.minutes).Ticks/TimeSpan.TicksPerSecond;
   if(changed||job.status.StartsWith("Leitura indisponível")){
    ActivityLog.Add(cfg,"Monitor",changed?"Texto alterado":"Leitura indisponível");Activity();
   }
   try{LocalStore.Persist(cfg);watchError="";}
   catch(Exception){watchError="Falha ao salvar a última leitura.";}
   ScheduleWatch();
   UpdateWatchLabel();
   if(changed&&!ActivityLog.Quiet(cfg,DateTime.Now)){
    string message="O texto de "+new Uri(job.url).Host+" mudou.";
    if(full||busy||recording)Status(message);
    else if(cfg.show){React(PetState.Reply);Bubble(message,cfg.seconds*10);}
   }
  }
 }
 WeakReference watchLabel;
 void UpdateWatchLabel(){
  var label=watchLabel==null?null:watchLabel.Target as TextBlock;
  if(label==null)return;
  var job=cfg.watch;
  label.Text=job.url==""?"Sem acompanhamento.":(job.enabled?(job.Allowed(cfg)?"Ativo":"Suspenso pelas permissões"):"Pausado")+" • "+job.url+"\n"+job.status+
    (job.lastChange==""?"":"\nÚltima mudança em "+job.lastChange)+(watchError==""?"":"\n"+watchError);
 }
 void WatchSettings(StackPanel panel){panel.Children.Clear();
  panel.Children.Add(Line("Acompanhar uma página",true));
  panel.Children.Add(Line("A Pipa compara o texto da página enquanto está aberta. Use um endereço HTTPS público direto, sem consulta ou redirecionamento. Requer Agir e navegação em Permitir. Ativar substitui a página anterior e salva na hora."));
  var label=Line("");watchLabel=new WeakReference(label);panel.Children.Add(label);UpdateWatchLabel();
  var url=new TextBox{Text=cfg.watch.url,MaxLength=1024};
  panel.Children.Add(Line("Endereço HTTPS"));panel.Children.Add(url);
  var delay=new TextBox{Text=cfg.watch.minutes.ToString(),MaxLength=4};
  panel.Children.Add(Line("Intervalo em minutos • 15 a 1440"));panel.Children.Add(delay);
  Action<PageWatch> apply=job=>{
   if(!Change(()=>cfg.watch=job))return;
   watchError="";ScheduleWatch();WatchSettings(panel);
  };
  panel.Children.Add(Link("Ativar e verificar agora",()=>{
   int minutes;
   if(!int.TryParse(delay.Text,out minutes)||minutes<15||minutes>1440){label.Text="Escolha de 15 a 1440 minutos.";return;}
   if(!PageWatch.Valid(url.Text.Trim())){label.Text="Confira o endereço HTTPS público.";return;}
   var job=new PageWatch{url=url.Text.Trim(),minutes=minutes,enabled=true};
   if(!job.Allowed(cfg)){label.Text="Ative Agir e permita a navegação em Computador primeiro.";return;}
   if(job.url==cfg.watch.url){job.digest=cfg.watch.digest;job.lastChange=cfg.watch.lastChange;}
   apply(job);
  }));
  if(cfg.watch.enabled)panel.Children.Add(Link("Pausar acompanhamento",()=>{
   if(Change(()=>cfg.watch.enabled=false)){ScheduleWatch();WatchSettings(panel);}
  }));
  if(cfg.watch.url!="")panel.Children.Add(Link("Remover acompanhamento",()=>apply(new PageWatch())));
 }
}
