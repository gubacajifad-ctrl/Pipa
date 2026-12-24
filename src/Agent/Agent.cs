using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

internal sealed class Proposal {
 public string action {get;set;}
 public string title,date="",time="",category="Pessoal";
 public bool daily;
 public override string ToString(){return (action=="create"?"Criar  ·  ":"Concluir  ·  ")+title+(daily?" · diariamente":"")+" "+date+" "+time;}
}
internal static class Agent {
 internal static readonly string[] Names={"Conversar","Planejar","Agir"};
 internal static readonly string[] Hints={
  "Responde a perguntas sem executar ações.",
  "Divide um objetivo em etapas sem alterar as tarefas.",
  "Planeja tarefas e executa comandos conforme as permissões em Computador."
 };
 internal static bool Intent(string text){
  return SpokenTasks.IsRequest(text)||Regex.IsMatch(text,@"(?i)\b(tarefas?|pendências?|lembrete|lembre|anote|agende|conclua|finalize|organize|planeje|planejar|plano|divida|etapas|checklist|adicione|inclua)\b");
 }
 internal static string Preference(Config c){
  if(!c.adapt)return "Adaptação desativada.";
  return (c.detailScore<0?"Prefere respostas breves.":c.detailScore>0?"Prefere explicações detalhadas.":"Detalhamento automático.")+" "+
   (c.exampleScore>0?"Gosta de exemplos.":c.exampleScore<0?"Prefere evitar exemplos.":"Exemplos quando úteis.");
 }
 internal static string Personality(Config c){
  string tone=string.IsNullOrWhiteSpace(c.style)||c.style=="Responda em português, com simpatia e brevidade."?
   "Fale em português com carinho e atenção de mãe, sem infantilizar, julgar ou presumir gênero. Evite apelidos, saudações repetitivas e despedidas automáticas. Respeite a autonomia, escute antes de aconselhar e ofereça ajuda prática quando útil.":c.style;
  return tone+" "+(c.adapt?Preference(c):"")+" Priorize o pedido atual.";
 }
 internal static string Instructions(Config c,string input){
  string prompt="Você é Pipa. "+Personality(c)+" Seja direta. Não afirme que executou uma ação. ";
  if(c.useMemory)prompt+="Preferências do usuário: "+c.memory+"\n";
  if(c.mode==1)return prompt+"Proponha um plano com etapas concretas e ordenadas em português. Não execute ações.";
  if(c.mode!=2||!Intent(input)||(!c.allowCreate&&!c.allowComplete))return c.mode==2?prompt:prompt+"Apenas converse. Não emita comandos.";
  prompt+=SchedulePrompt();
  if(Native(c,input))return prompt+"Para modificar tarefas use propose_tasks uma vez com até oito etapas, somente se solicitado. Para concluir, use o título exato informado pelo usuário.";
  return prompt+"Se houver pedido de organização ou de mudança de tarefas, proponha somente um JSON no formato {\"actions\":[{\"action\":\"create\",\"title\":\"título curto\"}]}. Até 8 etapas. "+
   (c.allowCreate?"Use create para novas tarefas. ":"Não crie tarefas. ")+
   (c.allowComplete?"Use complete apenas quando solicitado, com o título exato informado pelo usuário. ":"Não conclua tarefas. ")+
   "Para outras perguntas responda normalmente.";
 }
 internal static string SchedulePrompt(){
  return "Hoje é "+DateTime.Today.ToString("yyyy-MM-dd")+". Para criar tarefas inclua date (yyyy-MM-dd), time (HH:mm), daily (booleano) e category quando solicitado. Use hoje como início de uma rotina sem data. ";
 }
 internal static bool Native(Config c,string input){
  return c.nativeTools&&c.mode==2&&Intent(input)&&(c.allowCreate||c.allowComplete);
 }
 internal static object Request(Config c,string input,List<object> messages,string model=null){
  model=model??c.model;
  if(!Native(c,input))return new {model,messages};
  var allowed=new List<string>();
  if(c.allowCreate)allowed.Add("create");
  if(c.allowComplete)allowed.Add("complete");
  var step=new {type="object",additionalProperties=false,required=new[]{"action","title"},properties=new {
   action=new {type="string",@enum=allowed},title=new {type="string",maxLength=240},date=new {type="string"},time=new {type="string"},daily=new {type="boolean"},category=new {type="string"}
  }};
  var parameters=new {type="object",additionalProperties=false,required=new[]{"actions"},properties=new {
   actions=new {type="array",minItems=1,maxItems=8,items=step}
  }};
  var tool=new {type="function",function=new {name="propose_tasks",description="Propor alterações na lista local para revisão do usuário.",parameters}};
  return new {model,messages,tools=new[]{tool},tool_choice="auto"};
 }
 internal static string Response(Dictionary<string,object> message,bool native){
  object calls;
  if(message.TryGetValue("tool_calls",out calls)&&calls!=null){
   var array=calls as object[];
   if(array==null||array.Length>1)throw new ArgumentException("Envie somente um plano por vez.");
   if(array.Length==1){
    if(!native)throw new ArgumentException("Ferramentas não habilitadas.");
    var call=(Dictionary<string,object>)array[0];var fn=(Dictionary<string,object>)call["function"];
    if((string)call["type"]!="function"||(string)fn["name"]!="propose_tasks")throw new ArgumentException("Ferramenta não permitida.");
    string arguments=fn["arguments"] as string;
    if(arguments==null||!arguments.TrimStart().StartsWith("{"))throw new ArgumentException("A proposta não contém um plano válido.");
    return arguments;
   }
  }
  object content;return message.TryGetValue("content",out content)?content as string:null;
 }
 internal static List<Proposal> Parse(string text){
  if(text.StartsWith("```"))text=Regex.Replace(text,@"^\x60{3}(?:json)?\s*|\s*\x60{3}$","",RegexOptions.IgnoreCase);
  if(text.Length>8000)throw new ArgumentException("Plano muito longo. Peça até oito ações.");
  var obj=new JavaScriptSerializer{RecursionLimit=5}.Deserialize<Dictionary<string,List<Proposal>>>(text);
  if(obj==null||obj.Count!=1||!obj.ContainsKey("actions")||obj["actions"]==null)throw new ArgumentException();
  return obj["actions"];
 }
 internal static void Check(Config c,List<Proposal> plan){
  if(c.mode!=2||plan.Count<1||plan.Count>8)throw new ArgumentException("A Pipa só executa de 1 a 8 ações no modo Agir.");
  var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  foreach(var op in plan){
   if(op==null||string.IsNullOrWhiteSpace(op.title)||op.title.Length>240||op.title.Any(char.IsControl)||Regex.IsMatch(op.title,@"[\u202A-\u202E\u2066-\u2069]"))throw new ArgumentException("Título inválido.");
   op.title=op.title.Trim();
   if(!seen.Add(op.title))throw new ArgumentException("Há etapas repetidas. Reformule o pedido.");
   bool create=op.action=="create";
   if(!(create&&c.allowCreate||op.action=="complete"&&c.allowComplete))throw new ArgumentException("Ação não autorizada nas configurações.");
   if(create)Agenda.Validate(op);
   int matches=c.items.Count(i=>!i.Finished(Agenda.Today)&&(create||!i.daily||i.On(Agenda.Today))&&string.Equals(i.title,op.title,StringComparison.OrdinalIgnoreCase));
   if(create&&matches!=0)throw new ArgumentException("Tarefa já pendente: "+op.title);
   if(!create&&matches!=1)throw new ArgumentException("Informe o título exato de uma única tarefa pendente: "+op.title);
  }
 }
 internal static string Apply(Config c,List<Proposal> plan,Action<Config> save){
  Check(c,plan);
  var old=c.items;var activity=c.activity;
  c.items=old.Select(i=>i.Copy()).ToList();
  foreach(var op in plan){
   if(op.action=="create")c.items.Add(Agenda.Make(op));
   else c.items.Single(i=>!i.Finished(Agenda.Today)&&(!i.daily||i.On(Agenda.Today))&&string.Equals(i.title,op.title,StringComparison.OrdinalIgnoreCase)).SetDone(Agenda.Today,true);
  }
  int n=plan.Count(p=>p.action=="create");
  string report="Criadas: "+n+"   ·   Concluídas: "+(plan.Count-n);
  ActivityLog.Add(c,"Agenda",report);
  try{save(c);}catch{c.items=old;c.activity=activity;throw;}
  return report+"\n"+string.Join("\n",plan.Select(p=>"✓ "+p.title+(p.date!=""?" · "+p.date+" "+p.time:"")+(p.daily?" · diariamente":"")));
 }
}
partial class Fox {
 int chosenMode;
 static readonly Brush neutral=new SolidColorBrush(Color.FromRgb(61,59,69));
 static readonly Brush selected=new SolidColorBrush(Color.FromRgb(103,86,157));
 static readonly string[] sections={"agent","computer","api","privacy","audio"};
 string activeSection="agent";
 void Section(string name){
  if(name!="api"&&providerOpen!=null&&ready)providerOpen.IsExpanded=false;
  if(name=="api")Providers();
  activeSection=name;
  Visible("extraGroup",!sections.Contains(name));
  if(full)Highlight(name);
  foreach(string id in sections){
   Visible(id+"Group",id==name);
   B(id+"Tab").Background=id==name?selected:neutral;
  }
  Get<ScrollViewer>("prefs").ScrollToTop();
 }
 void ChooseMode(int mode){
  chosenMode=mode;
  Get<CheckBox>("canCreate").IsEnabled=Get<CheckBox>("canComplete").IsEnabled=mode==2;
 }
 void Activity(){
  if(panelPending)return;
  Get<TextBlock>("activity").Text=cfg.activity.Count==0?"O registro local de ações aparecerá aqui.":string.Join("\n",cfg.activity);
 }
 void SetupAgent(){
  SetupComputer();
  foreach(string section in sections)B(section+"Tab").Click+=delegate{Section(section);};
  Get<CheckBox>("tools").IsChecked=cfg.nativeTools;
  Get<CheckBox>("canCreate").IsChecked=cfg.allowCreate;
  Get<CheckBox>("canComplete").IsChecked=cfg.allowComplete;
  Get<CheckBox>("keepChat").IsChecked=cfg.saveHistory;
  Get<CheckBox>("remember").IsChecked=cfg.useMemory;
  T("memory").Text=cfg.memory;
  SetupNotes();
  Get<CheckBox>("dailyBrief").IsChecked=cfg.dailyBrief;
  Get<CheckBox>("quiet").IsChecked=cfg.quiet;
  T("silenceStart").Text=cfg.silenceStart;T("silenceEnd").Text=cfg.silenceEnd;
  B("clearActivity").Click+=delegate{
   if(cfg.activity.Count>0&&ConfirmComputer("Limpar o registro local de atividades? As tarefas e conversas serão preservadas.")&&Change(()=>cfg.activity.Clear()))Activity();
  };
  ChooseMode(cfg.mode);Activity();Section(ready?"agent":"api");
 }
 string ApplyPlan(List<Proposal> plan){
  string result=Agent.Apply(cfg,plan,LocalStore.Persist);
  WindowsAgenda.Refresh(cfg);
  Tasks();Activity();return WindowsAgenda.Error==null?result:result+"\n"+WindowsAgenda.Error;
 }
 string Review(List<Proposal> plan){
  Agent.Check(cfg,plan);
  var dialog=new Window{Title="Pipa • Revisar ações",Owner=full?studio:w,WindowStartupLocation=WindowStartupLocation.CenterScreen,Width=490,SizeToContent=SizeToContent.Height,ResizeMode=ResizeMode.NoResize,Background=new SolidColorBrush(Color.FromRgb(34,34,39)),Foreground=Brushes.White,FontSize=15};
  var stack=new StackPanel{Margin=new Thickness(22)};dialog.Content=stack;
  stack.Children.Add(new TextBlock{Text="O que devo aplicar?",FontSize=21,FontWeight=FontWeights.SemiBold});
  stack.Children.Add(new TextBlock{Text="Revise as alterações na lista local.",Margin=new Thickness(0,5,0,14)});
  var list=new StackPanel();stack.Children.Add(new ScrollViewer{Content=list,MaxHeight=310,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
  foreach(var op in plan)list.Children.Add(new CheckBox{Content=new TextBlock{Text=op.ToString(),TextWrapping=TextWrapping.Wrap,MaxWidth=380},Tag=op,Foreground=Brushes.White,IsChecked=true,Margin=new Thickness(0,8,0,8)});
  var row=new System.Windows.Controls.Primitives.UniformGrid{Rows=1,Margin=new Thickness(0,18,0,0)};
  var cancel=new Button{Content="Cancelar",IsCancel=true,Padding=new Thickness(10)};
  var ok=new Button{Content="Aplicar seleção",Background=Brushes.PeachPuff,Padding=new Thickness(10)};
  ok.Click+=delegate{dialog.DialogResult=true;};
  row.Children.Add(cancel);row.Children.Add(ok);stack.Children.Add(row);
  if(dialog.ShowDialog()!=true)return "Plano cancelado. Nenhuma alteração.";
  var approved=list.Children.Cast<CheckBox>().Where(b=>b.IsChecked==true).Select(b=>(Proposal)b.Tag).ToList();
  return approved.Count==0?"Nenhuma ação selecionada.":ApplyPlan(approved);
 }
}
