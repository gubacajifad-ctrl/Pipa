using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

public sealed class Research {
 public string title="",state="Na fila",updated="";
 public List<string> urls=new List<string>(),parts=new List<string>();
 public bool priority;
 public string kind="web",root="";
 internal ReportSource Source{get{return kind=="web"?ReportSource.Web:kind=="project"?ReportSource.Project:null;}}
 internal bool Allowed(Config config){return config.mode==2&&Source!=null&&Source.Allowed(config,this);}
 internal const string Pending="Na fila",Paused="Em pausa",Finished="Concluído",Failed="Leitura indisponível",Cancelled="Cancelado";
 internal static Research Make(string name,string lines,bool urgent,string folder=null){
  var task=new Research{title=name.Trim(),priority=urgent};
  if(task.title.Length==0||task.title.Length>80||task.title.Any(char.IsControl))throw new ArgumentException("Dê um título de até 80 caracteres.");
  task.urls=lines.Split(new[]{'\n','\r'},StringSplitOptions.RemoveEmptyEntries).Select(x=>x.Trim()).Where(x=>x!="").Distinct().ToList();
  if(folder!=null){
   task.kind="project";task.root=WorkspaceFiles.Root(folder);
   if(task.urls.Count<1||task.urls.Count>5||task.urls.Any(s=>s.Contains("|")))throw new ArgumentException("Informe de 1 a 5 arquivos.");
   foreach(var input in task.urls)WorkspaceFiles.CheckText(task.root,input);
  }else if(task.urls.Count<1||task.urls.Count>5||!task.urls.All(PageWatch.Valid))throw new ArgumentException("Use de 1 a 5 páginas HTTPS públicas diretas, sem parâmetros, uma por linha.");
  return task;
 }
 internal static Research Next(Config config){
  return config.reports.Where(j=>j.state==Pending&&j.Allowed(config)).OrderByDescending(j=>j.priority).FirstOrDefault();
 }
 internal void Store(string text){
  if(string.IsNullOrWhiteSpace(text))throw new InvalidOperationException();
  string part=text.Trim();
  if(part.Length>1600)part=part.Substring(0,char.IsHighSurrogate(part[1599])?1599:1600)+"…";
  parts.Add(part);
  if(parts.Count==urls.Count)state=Finished;
 }
 internal string Report(){
  var result=new StringBuilder(title).AppendLine().AppendLine(kind=="project"?"Trechos dos arquivos do projeto":"Trechos das fontes • conteúdo externo");
  for(int i=0;i<parts.Count;i++)result.AppendLine().AppendLine((i+1)+" • "+urls[i]).AppendLine(parts[i]);
  return result.ToString();
 }
}

partial class Fox {
 Research reading;
 CancellationTokenSource researchCancel;
 bool researchHalted;
 string queueHint="";
 void DrawQueue(){
  if(!full||studio==null)return;
  var panel=Desk<StackPanel>("reportRows");
  panel.Children.Clear();
  Desk<TextBlock>("reportHint").Text=queueHint;
  foreach(var task in cfg.reports.OrderByDescending(x=>x==reading).ThenByDescending(x=>x.priority)){
   var label=Line(task.title+"   ·   "+(task==reading&&task.state==Research.Pending?"Lendo":task.state)+"   "+task.parts.Count+"/"+task.urls.Count+(task.priority?"   •   Alta":""));
   if(task.state==Research.Pending&&!task.Allowed(cfg))label.Text+="  •  Aguardando permissão ou projeto";
   label.ToolTip=string.Join("\n",task.urls)+"\n"+task.updated;
   panel.Children.Add(label);
   var row=new WrapPanel();panel.Children.Add(row);
   Action<string,Action> add=(name,action)=>row.Children.Add(Link(name,action));
   if(task.state==Research.Pending)add("Pausar",()=>SetJob(task,Research.Paused));
   if(task.state==Research.Paused||task.state==Research.Failed)add("Retomar",()=>SetJob(task,Research.Pending));
   if(task.parts.Count>0){
    add("Ver trechos",()=>ShowReport(task));
    add("Exportar .txt",()=>ExportReport(task));
   }
   if(task.state==Research.Finished||task.state==Research.Cancelled)add("Remover",()=>{
    if(ConfirmComputer("Remover este registro e seus trechos da Pipa? Arquivos exportados ficam no disco.\n"+task.title))SetJob(task,null);
   });
   else add("Cancelar",()=>SetJob(task,Research.Cancelled));
  }
 }
 void ShowReport(Research task){
  var text=new TextBox{Text=task.Report(),IsReadOnly=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Background=neutral,Foreground=Brushes.White,Padding=new Thickness(22),FontSize=16};
  new Window{Owner=studio,Title="Pipa • Relatório de fontes",Width=640,Height=510,Content=text,WindowStartupLocation=WindowStartupLocation.CenterOwner}.ShowDialog();
 }
 void ExportReport(Research task){
  var root=cfg.computer.folder;
  string name="Relatorio-Pipa-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".txt";
  try{
   if(cfg.mode!=2||cfg.computer.Permission("create")==0)throw new Exception("Criação de arquivos bloqueada.");
   if(task.kind=="project"&&!string.Equals(task.root,root,StringComparison.OrdinalIgnoreCase))throw new Exception("Volte ao projeto de origem para exportar.");
   WorkspaceFiles.Root(root);
   if(!ConfirmComputer("Criar um arquivo de texto com estes trechos?\n"+System.IO.Path.Combine(root,name)))return;
   queueHint=WorkspaceFiles.Run(root,"create",name+"|"+task.Report());
  }catch(Exception e){queueHint=e.Message;}
  DrawQueue();
 }
 void SetupQueue(){Desk<Expander>("watchFold").Expanded+=delegate{var p=Desk<StackPanel>("watchPanel");if(p.Children.Count==0)WatchSettings(p);};
  Desk<CheckBox>("projectReport").IsChecked=projectDraft;
  D("enqueue").Click+=delegate{
   try{
    if(cfg.reports.Count>=12)throw new Exception("Remova um registro antes de incluir outro. Limite de 12.");
    bool project=Desk<CheckBox>("projectReport").IsChecked==true;
    if(cfg.mode!=2||cfg.computer.Permission(project?"read":"browse")!=2)throw new Exception(project?"Selecione Agir e permita a leitura de arquivos.":"Selecione Agir e permita a navegação.");
    var title=Desk<TextBox>("reportName");var urls=Desk<TextBox>("reportUrls");
    var job=Research.Make(title.Text,urls.Text,Desk<CheckBox>("urgentReport").IsChecked==true,project?cfg.computer.folder:null);
    if(!Change(()=>cfg.reports.Add(job)))return;
    title.Clear();urls.Clear();Desk<CheckBox>("urgentReport").IsChecked=false;
    queueHint="";researchHalted=false;DrawQueue();PumpReports();
   }catch(Exception e){Desk<TextBlock>("reportHint").Text=e.Message;}
  };
  DrawQueue();
 }
 void SetJob(Research task,string state){
  if(!Change(()=>{if(state==null)cfg.reports.Remove(task);else task.state=state;}))return;
  if(task==reading&&researchCancel!=null)researchCancel.Cancel();
  queueHint="";researchHalted=false;DrawQueue();PumpReports();
 }
 void RefreshQueue(){
  if(researchCancel!=null&&(!reading.Allowed(cfg)||!cfg.reports.Contains(reading)))researchCancel.Cancel();
  DrawQueue();PumpReports();
 }
 async void PumpReports(){
  if(reading!=null||!ready||closing||researchHalted)return;
  while(!closing&&(reading=Research.Next(cfg))!=null){
   ResumeFrames();
   var task=reading;
   using(var cancel=new CancellationTokenSource(TimeSpan.FromSeconds(24))){
    researchCancel=cancel;DrawQueue();
    try{
     if(task.parts.Count>=task.urls.Count)throw new ArgumentException();
     var excerpt=await task.Source.Read(task.urls[task.parts.Count],task,cancel.Token);
     cancel.Token.ThrowIfCancellationRequested();
     if(closing||!cfg.reports.Contains(task)||task.state!=Research.Pending||!task.Allowed(cfg))continue;
     task.Store(excerpt);
    }catch(Exception){
     if(closing||task.state!=Research.Pending||!cfg.reports.Contains(task)||!task.Allowed(cfg))continue;
     task.state=Research.Failed;
    }finally{researchCancel=null;reading=null;}
    task.updated=DateTime.Now.ToString("dd/MM/yyyy HH:mm");
    ActivityLog.Add(cfg,"Relatório",task.state==Research.Pending?"Fonte lida":task.state);Activity();
    try{LocalStore.Persist(cfg);}
    catch(Exception){researchHalted=true;queueHint="Não foi possível salvar o progresso. Fila interrompida.";DrawQueue();return;}
    DrawQueue();
    if(task.state!=Research.Pending&&!ActivityLog.Quiet(cfg,DateTime.Now)&&!busy&&!recording){
     var text=task.title+" • "+task.state;
     if(full)Status(text);
     else if(cfg.show){React(task.state==Research.Finished?PetState.Reply:PetState.Trouble);Bubble(text,cfg.seconds*10);}
    }
   }
  }
  DrawQueue();
 }
}
