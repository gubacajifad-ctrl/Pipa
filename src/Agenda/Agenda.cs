using System;
using System.Linq;
using System.Globalization;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;

internal static class Agenda {
 internal static readonly CultureInfo Pt=new CultureInfo("pt-BR");
 internal static string Key(DateTime d){return d.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);}
 internal static string Today{get{return Key(DateTime.Today);}}
 internal static void CheckTime(string value){
  DateTime parsed;
  if(value!=""&&!DateTime.TryParseExact(value,"HH:mm",CultureInfo.InvariantCulture,DateTimeStyles.None,out parsed))
   throw new ArgumentException("Use um horário de 00:00 a 23:59.");
 }
 internal static void Validate(Proposal p){
  DateTime d;
  p.date=(p.date??"").Trim();p.time=(p.time??"").Trim();
  if(p.date==""&&(p.daily||p.time!=""))p.date=Today;
  if(p.date!=""&&!DateTime.TryParseExact(p.date,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out d))throw new ArgumentException("Data inválida.");
  CheckTime(p.time);
  p.category=string.IsNullOrWhiteSpace(p.category)?"Pessoal":p.category.Trim();
  if(p.category.Length>32||p.category.Any(char.IsControl))throw new ArgumentException("Use até 32 caracteres na categoria.");
  if(string.IsNullOrWhiteSpace(p.title)||p.title.Length>240||p.title.Any(char.IsControl))throw new ArgumentException("Informe um título de até 240 caracteres.");
 }
 internal static Item Make(Proposal p){
  Validate(p);
  return new Item{title=p.title.Trim(),date=p.date,time=p.time,category=p.category,daily=p.daily};
 }
}
partial class Fox {
 DateTime day=DateTime.Today;
 string filter="",lastDay=Agenda.Today;
 bool editing,allDates;
 Action agendaIdle;
 static readonly Brush blue=new SolidColorBrush(Color.FromRgb(45,102,199));
 static TextBlock Caption(string s,int size=14,bool strong=false){
  return new TextBlock{Text=s,FontSize=size,Foreground=strong?Brushes.White:Brushes.LightGray,FontWeight=strong?FontWeights.SemiBold:FontWeights.Normal,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(2,5,2,5)};
 }
 static Button Act(string label,Action click,bool primary=false){
  var b=new Button{Content=label,Padding=new Thickness(10,8,10,8),Margin=new Thickness(2),HorizontalContentAlignment=HorizontalAlignment.Center};
  if(primary)b.Background=blue;
  b.Click+=delegate{click();};return b;
 }
 static TextBox Field(StackPanel p,string label,string value,int limit){
  p.Children.Add(Caption(label));
  var box=new TextBox{Text=value,MaxLength=limit,Padding=new Thickness(9),Background=neutral,Foreground=Brushes.White,CaretBrush=Brushes.White,BorderThickness=new Thickness(0),Margin=new Thickness(2,0,2,9)};
  box.SetValue(System.Windows.Automation.AutomationProperties.NameProperty,label);
  p.Children.Add(box);return box;
 }
 bool openAgenda=false;
 void OpenAgenda(){
  if(!full)EnterStudio();
  Page("taskScroll");studio.Activate();
 }
 void StartAgenda(){
  var pending=new System.Threading.EventWaitHandle(false,System.Threading.EventResetMode.AutoReset,WindowsAgenda.Single+"Pending");
  var open=new System.Threading.EventWaitHandle(false,System.Threading.EventResetMode.AutoReset,WindowsAgenda.Single+"Open");
  Action process=()=>{
   try{if(WindowsAgenda.Drain(cfg)){Tasks();Status(WindowsAgenda.Error??"Agenda atualizada pelo Windows.");}}
   catch(Exception){Status("Não foi possível atualizar a agenda.");}
  };
  process();
  WindowsAgenda.Initialize(cfg);
  w.Loaded+=delegate{if(openAgenda)w.Dispatcher.BeginInvoke(new Action(OpenAgenda));};
  bool deferred=false,show=false;
  agendaIdle=()=>{
   if(busy||recording||closing)return;
   if(deferred){deferred=false;process();}
   if(show){show=false;OpenAgenda();}
  };
  var onAction=System.Threading.ThreadPool.RegisterWaitForSingleObject(pending,(state,timedOut)=>
   w.Dispatcher.BeginInvoke(new Action(()=>{deferred=true;agendaIdle();})),null,-1,false);
  var onOpen=System.Threading.ThreadPool.RegisterWaitForSingleObject(open,(state,timedOut)=>
   w.Dispatcher.BeginInvoke(new Action(()=>{show=true;agendaIdle();})),null,-1,false);
  // Update the displayed calendar at midnight. Delivery belongs to Task Scheduler.
  var midnight=new DispatcherTimer();
  Action renew=()=>{
   var now=DateTime.Now;
   midnight.Interval=now.Date.AddDays(1).AddSeconds(1)-now;
   if(lastDay==Agenda.Today)return;
   if(!editing&&Agenda.Key(day)==lastDay)day=now.Date;
   lastDay=Agenda.Today;Tasks();
  };
  midnight.Tick+=delegate{renew();};renew();midnight.Start();
  w.Closed+=delegate{
   midnight.Stop();onAction.Unregister(null);onOpen.Unregister(null);
   pending.Dispose();open.Dispose();process();
  };
 }
 bool SaveTasks(Action change){
  if(busy||recording){Status("Aguarde o fim da conversa.");return false;}
  var old=cfg.items;var hide=cfg.hideDone;var alerts=cfg.reminders;var time=cfg.defaultTime;
  try{
   cfg.items=new List<Item>(old);change();cfg.localOnly=!ready;LocalStore.Persist(cfg);
   WindowsAgenda.Refresh(cfg);
   Status(WindowsAgenda.Error??"Agenda salva.");return true;
  }catch(Exception ex){cfg.items=old;cfg.hideDone=hide;cfg.reminders=alerts;cfg.defaultTime=time;Status(ex.Message);return false;}
 }
 void ToggleDone(Item item,string key){
  SaveTasks(()=>{var copy=item.Copy();copy.SetDone(key,!item.Finished(key));cfg.items[cfg.items.IndexOf(item)]=copy;});
  Tasks();
 }
 void Tasks(){
  if(panelPending)return;
  if(full&&!editing&&Desk<ScrollViewer>("taskScroll").IsVisible)ShowAgenda();
 }
 StackPanel AgendaBody{get{return Desk<StackPanel>("taskBody");}}
 void ShowAgenda(){
  DrawQueue();
  editing=false;
  var panel=AgendaBody;panel.Children.Clear();
  string key=Agenda.Key(day);
  var month=new DateTime(day.Year,day.Month,1);
  var cal=Desk<StackPanel>("calendar");cal.Children.Clear();
  var top=new DockPanel();
  Action<int> shift=n=>{if(day.Year==1&&n<0||day.Year==9999&&n>0)return;day=day.AddMonths(n);allDates=false;ShowAgenda();};
  var next=Act("›",()=>shift(1));var prev=Act("‹",()=>shift(-1));
  next.ToolTip="Próximo mês";prev.ToolTip="Mês anterior";
  DockPanel.SetDock(next,Dock.Right);DockPanel.SetDock(prev,Dock.Right);
  top.Children.Add(next);top.Children.Add(prev);
  top.Children.Add(Caption(Agenda.Pt.TextInfo.ToTitleCase(month.ToString("MMMM yyyy",Agenda.Pt)),16,true));cal.Children.Add(top);
  var grid=new UniformGrid{Columns=7,Margin=new Thickness(0,12,0,8)};
  foreach(string label in new[]{"D","S","T","Q","Q","S","S"})grid.Children.Add(new TextBlock{Text=label,Foreground=Brushes.Silver,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,6,0,9)});
  for(int j=0;j<(int)month.DayOfWeek;j++)grid.Children.Add(new Border());
  for(int j=0;j<DateTime.DaysInMonth(day.Year,day.Month);j++){
   var date=month.AddDays(j);string iso=Agenda.Key(date);
   var b=Act(date.Day.ToString(),()=>{day=date;allDates=false;ShowAgenda();},date==day);
   b.Padding=new Thickness(0);b.Height=35;b.Margin=new Thickness(1);
   var mark=new StackPanel();
   mark.Children.Add(new TextBlock{Text=date.Day.ToString(),HorizontalAlignment=HorizontalAlignment.Center,FontSize=14,FontWeight=date==DateTime.Today?FontWeights.Bold:FontWeights.Normal});
   int count=cfg.items.Count(i=>i.date!=""&&(filter==""||i.category==filter)&&i.On(iso)&&!i.Finished(iso));
   mark.Children.Add(new Border{Width=4,Height=4,CornerRadius=new CornerRadius(2),Background=count>0?Brushes.PeachPuff:Brushes.Transparent});
   b.Content=mark;b.ToolTip=date.ToString("dd/MM")+" · "+count+" pendentes";b.SetValue(System.Windows.Automation.AutomationProperties.NameProperty,b.ToolTip);
   if(date==DateTime.Today&&date!=day)b.Background=neutral;
   grid.Children.Add(b);
  }
  cal.Children.Add(grid);
  var links=new UniformGrid{Rows=1};cal.Children.Add(links);
  links.Children.Add(Act("Hoje",()=>{day=DateTime.Today;allDates=false;ShowAgenda();}));
  links.Children.Add(Act("Todas",()=>{allDates=true;day=DateTime.Today;ShowAgenda();},allDates));
  cal.Children.Add(new Border{Height=1,Background=neutral,Margin=new Thickness(0,12,0,12)});
  cal.Children.Add(Caption("Categoria",14,true));
  var names=cfg.items.Select(i=>i.category).Distinct().OrderBy(x=>x).ToList();
  if(!names.Contains(filter))filter="";
  names.Insert(0,"Todas as categorias");
  var pick=new ComboBox{ItemsSource=names,SelectedIndex=filter==""?0:names.IndexOf(filter),MinHeight=36};
  pick.SelectionChanged+=delegate{filter=pick.SelectedIndex<=0?"":(string)pick.SelectedItem;ShowAgenda();};
  cal.Children.Add(pick);
  cal.Children.Add(Act("Preferências da agenda",()=>EditTask(null,true)));
  var rows=cfg.items.Where(i=>(allDates||i.On(key))&&(filter==""||filter==i.category)).OrderBy(i=>i.Finished(key)).ThenBy(i=>allDates?i.date:"").ThenBy(i=>i.time==""?"99":i.time).ToList();
  panel.Children.Add(Caption(allDates?"Todas as tarefas":(day==DateTime.Today?"Hoje":Agenda.Pt.TextInfo.ToTitleCase(day.ToString("dddd",Agenda.Pt)))+", "+day.ToString("d 'de' MMMM",Agenda.Pt),23,true));
  int done=rows.Count(i=>i.Finished(key));
  panel.Children.Add(Caption((rows.Count-done)+" pendentes    ·    "+done+" concluídas"));
  if(rows.Count==0||cfg.hideDone&&done==rows.Count)panel.Children.Add(Caption("Nenhuma tarefa pendente. Use Nova tarefa para agendar uma atividade."));
  foreach(var item in rows){
   string when=allDates&&item.daily&&!item.On(key)?item.date:key;
   bool closed=item.Finished(when);
   if(closed&&cfg.hideDone)continue;
   var row=new DockPanel();
   var check=Act(closed?"✓":"○",()=>ToggleDone(item,when));check.FontSize=21;check.Foreground=closed?Brushes.LightGreen:Brushes.LightGray;
   check.ToolTip=closed?"Reabrir":"Concluir";row.Children.Add(check);
   var edit=Act("Editar",()=>EditTask(item,false));DockPanel.SetDock(edit,Dock.Right);row.Children.Add(edit);
   var info=new StackPanel();var title=Caption(item.title,16,true);
   if(closed){title.TextDecorations=TextDecorations.Strikethrough;title.Opacity=.6;}
   info.Children.Add(title);
   info.Children.Add(Caption(string.Join("   ·   ",new[]{item.snoozeDay==when&&item.snooze.Length==12?"Adiada até "+item.snooze.Substring(8,2)+":"+item.snooze.Substring(10,2):item.time,item.category,item.daily?"Diariamente":item.date==""?"Sem data":"Uma vez",allDates?item.date:""}.Where(x=>x!="")),13));
   row.Children.Add(info);
   panel.Children.Add(new Border{Child=row,Background=new SolidColorBrush(Color.FromRgb(37,37,46)),CornerRadius=new CornerRadius(12),Padding=new Thickness(6,8,9,8),Margin=new Thickness(0,10,0,0)});
  }
  Desk<Border>("calFrame").IsEnabled=true;D("create").IsEnabled=true;
 }
 void EditTask(Item original,bool settings){
  editing=true;Desk<Border>("calFrame").IsEnabled=false;D("create").IsEnabled=false;
  Desk<ScrollViewer>("taskScroll").ScrollToTop();
  var p=AgendaBody;p.Children.Clear();
  p.Children.Add(Caption(settings?"Preferências da agenda":original==null?"Nova tarefa":"Editar tarefa",22,true));
  var item=original??new Item{date=Agenda.Key(day),time=cfg.defaultTime,category=filter==""?"Pessoal":filter};
  TextBox title=null,date=null,category=null;
  if(!settings){
   title=Field(p,"Título",item.title,240);
   category=Field(p,"Categoria",item.category,32);
   date=Field(p,"Data ou início da rotina · DD/MM/AAAA",item.date==""?day.ToString("dd/MM/yyyy",Agenda.Pt):DateTime.ParseExact(item.date,"yyyy-MM-dd",CultureInfo.InvariantCulture).ToString("dd/MM/yyyy",Agenda.Pt),10);
   title.Focus();
  }
  var time=Field(p,settings?"Horário padrão · HH:mm (opcional)":"Horário · HH:mm (opcional)",settings?cfg.defaultTime:item.time,5);
  var repeat=new CheckBox{Content=settings?"Notificar pelo Windows mesmo com a Pipa fechada":"Repetir diariamente a partir desta data",IsChecked=settings?cfg.reminders:item.daily,Foreground=Brushes.White,Margin=new Thickness(2,9,2,10)};
  p.Children.Add(repeat);
  var hide=new CheckBox{Content="Ocultar tarefas concluídas",IsChecked=cfg.hideDone,Foreground=Brushes.White,Margin=new Thickness(2,9,2,10)};
  if(settings){p.Children.Add(hide);p.Children.Add(Caption("O Windows mostra o título da tarefa e permite adiar por 10 minutos ou concluir. Requer uma sessão iniciada neste computador.",13));if(WindowsAgenda.Error!=null)p.Children.Add(Caption(WindowsAgenda.Error));}
  else p.Children.Add(Caption("Sem repetição, a tarefa vale apenas para a data escolhida.",13));
  var error=Caption("");error.Foreground=Brushes.LightSalmon;p.Children.Add(error);
  var buttons=new WrapPanel();p.Children.Add(buttons);
  buttons.Children.Add(Act("Salvar",()=>{
   try{
    string at=time.Text.Trim();Agenda.CheckTime(at);
    if(settings){
     if(SaveTasks(()=>{cfg.reminders=repeat.IsChecked==true;cfg.hideDone=hide.IsChecked==true;cfg.defaultTime=at;}))ShowAgenda();
     return;
    }
    DateTime start=day;
    if(!DateTime.TryParseExact(date.Text.Trim(),"dd/MM/yyyy",Agenda.Pt,DateTimeStyles.None,out start)){error.Text="Informe a data no formato DD/MM/AAAA.";return;}
    var created=Agenda.Make(new Proposal{title=title.Text,date=Agenda.Key(start),time=at,daily=repeat.IsChecked==true,category=category.Text});
    if(original!=null&&original.daily==created.daily){created.completed=original.completed;created.done=original.done;}
    if(SaveTasks(()=>{if(original==null)cfg.items.Add(created);else cfg.items[cfg.items.IndexOf(original)]=created;})){
     day=start;filter="";allDates=false;ShowAgenda();
    }
   }catch(Exception ex){error.Text=ex.Message;}
  },true));
  buttons.Children.Add(Act("Cancelar",ShowAgenda));
  if(original!=null){
   var remove=Act("Excluir",()=>{
    if(MessageBox.Show(studio,original.daily?"Excluir toda a rotina e suas conclusões?":"Excluir esta tarefa?","Pipa",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes&&SaveTasks(()=>cfg.items.Remove(original)))ShowAgenda();
   });remove.Foreground=Brushes.LightSalmon;buttons.Children.Add(remove);
  }
 }
}
