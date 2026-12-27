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
 delegate void Sink(IntPtr data,int size);
 [System.Runtime.InteropServices.DllImport("pipa_core.dll")]
 static extern int pipa_agent(int op,byte[] data,int length,Sink sink);
 internal static T Call<T>(int op,object input){
  var json=new JavaScriptSerializer{MaxJsonLength=16777216};
  var bytes=System.Text.Encoding.UTF8.GetBytes(json.Serialize(input));
  string result=null;
  var status=pipa_agent(op,bytes,bytes.Length,(ptr,n)=>result=SpokenTasks.ReadText(ptr,n));
  if(status!=1)throw new ArgumentException(result??"Dados inválidos para o agente.");
  return json.Deserialize<T>(result);
 }
 static object Permissions(Config c,string input){
  return new {c.mode,c.allowCreate,c.allowComplete,c.nativeTools,input};
 }
 internal static bool Intent(string text){return Call<bool>(0,text);}
 internal static string Preference(Config c){return Call<string>(1,new {c.adapt,c.detailScore,c.exampleScore});}
 internal static string Personality(Config c){return Call<string>(2,new {c.adapt,c.detailScore,c.exampleScore,c.style});}
 internal static string Instructions(Config c,string input){
  return Call<string>(3,new {c.adapt,c.detailScore,c.exampleScore,c.style,c.useMemory,memory=c.useMemory?c.memory:null,
    c.mode,c.allowCreate,c.allowComplete,c.nativeTools,input,day=Agenda.Today});
 }
 internal static string SchedulePrompt(){return Call<string>(4,Agenda.Today);}
 internal static bool Native(Config c,string input){return Call<bool>(5,Permissions(c,input));}
 internal static object Request(Config c,string input,List<object> messages,string model=null){
  model=model??c.model;
  var tool=Call<object>(6,Permissions(c,input));
  if(tool==null)return new {model,messages};
  return new {model,messages,tools=new[]{tool},tool_choice="auto"};
 }
 internal static string Response(Dictionary<string,object> message,bool native){
  return Call<string>(7,new {message,native});
 }
 internal sealed class Route { public string model{get;set;} public string fallback{get;set;} public bool fast{get;set;} }
 internal static Route SelectModel(Config c,string input){
  return Call<Route>(8,new {c.model,c.mode,c.models,c.lightModel,c.reserveModel,input});
 }
 internal static List<Proposal> Parse(string text){return Call<List<Proposal>>(9,text);}
 static object Changes(Config c,List<Proposal> plan){
  return new {day=Agenda.Today,c.mode,c.allowCreate,c.allowComplete,c.items,plan};
 }
 internal static void Check(Config c,List<Proposal> plan){
  var checkedPlan=Call<List<Proposal>>(10,Changes(c,plan));
  plan.Clear();plan.AddRange(checkedPlan);
 }
 sealed class ChangeSet {public string report{get;set;} public string lines{get;set;} public List<Item> items{get;set;}}
 internal static string Apply(Config c,List<Proposal> plan,Action<Config> save){
  var changes=Call<ChangeSet>(11,Changes(c,plan));
  var old=c.items;var activity=c.activity;
  c.items=changes.items;
  ActivityLog.Add(c,"Agenda",changes.report);
  try{save(c);}catch{c.items=old;c.activity=activity;throw;}
  return changes.report+changes.lines;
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
