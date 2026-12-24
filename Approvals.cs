using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

partial class Fox {
 static readonly string[] AccessNames={"Solicitar aprovação","Aprovar por mim","Acesso completo"};
 static readonly string[] AccessNotes={
  "Perguntar antes de cada ação no computador.",
  "Liberar buscas e Wikipédia. Perguntar nas demais ações.",
  "Agir sem perguntar nos limites configurados. Respeitar bloqueios individuais."
 };
 static int Policy(int level,string id){
  return level==2||level==1&&(id=="search"||id=="wiki")?2:1;
 }
 int AccessLevel(){
  if(cfg.mode!=2)return -1;
  for(int n=0;n<3;n++){
   int level=n;
   if(DesktopTools.All.All(t=>cfg.computer.Permission(t.Id)==0||cfg.computer.Permission(t.Id)==Policy(level,t.Id)))return level;
  }
  return -1;
 }
 string AccessLabel(){
  if(cfg.mode!=2)return Agent.Names[cfg.mode];
  if(DesktopTools.All.All(t=>cfg.computer.Permission(t.Id)==0))return "Ações bloqueadas";
  int level=AccessLevel();return level<0?"Personalizado":AccessNames[level];
 }
 FrameworkElement AccessRow(int index,bool current,double width){
  var row=new DockPanel{MaxWidth=width,LastChildFill=true};
  var tick=new TextBlock{Text=current?"✓":"",Margin=new Thickness(15,0,0,0),Width=22,VerticalAlignment=VerticalAlignment.Center,FontSize=17,Foreground=Brushes.PeachPuff};
  DockPanel.SetDock(tick,Dock.Right);row.Children.Add(tick);
  var words=new StackPanel();
  var name=Caption(AccessNames[index],15,true);name.Margin=new Thickness(0,0,0,2);
  var note=Caption(AccessNotes[index],13);note.Margin=new Thickness(0);
  if(current){name.Foreground=Brushes.PeachPuff;note.Foreground=Brushes.PeachPuff;}
  words.Children.Add(name);words.Children.Add(note);row.Children.Add(words);return row;
 }
 void ShowApprovals(){
  var panel=Get<StackPanel>("approvalRows");panel.Children.Clear();
  for(int n=0;n<3;n++){
   int index=n;var current=AccessLevel()==index;
   var b=Act("",()=>SetAccess(index,2));b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
   b.Content=AccessRow(index,current,660);b.Background=current?neutral:Brushes.Transparent;
   b.SetValue(System.Windows.Automation.AutomationProperties.NameProperty,AccessNames[index]);panel.Children.Add(b);
  }
 }
 void SetAccess(int level,int mode){
  if(busy||recording)return;
  if(level==2&&MessageBox.Show(full?studio:w,"Permitir ações sem confirmação, incluindo digitação, envio de conteúdo à IA e alterações na pasta autorizada? Os bloqueios individuais serão mantidos.","Pipa • Acesso completo",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
  if(!Change(()=>{
   cfg.mode=mode;
   if(level>=0)foreach(var pair in policies){
    if(cfg.computer.Permission(pair.Key)!=0&&pair.Value.SelectedIndex!=0)cfg.computer.rules[pair.Key]=Policy(level,pair.Key);
    else cfg.computer.rules[pair.Key]=0;
   }
  }))return;
  foreach(var pair in policies)pair.Value.SelectedIndex=cfg.computer.Permission(pair.Key);
  ChooseMode(mode);ShowApprovals();SyncStudio();ScheduleWatch();UpdateWatchLabel();RefreshQueue();
 }
 ContextMenu DarkMenu(Button origin){
  return new ContextMenu{PlacementTarget=origin,Placement=PlacementMode.Top,Template=(ControlTemplate)studio.Resources["ChatMenu"],Foreground=Brushes.White,MaxHeight=420};
 }
 MenuItem Option(object label){
  return new MenuItem{Header=label,Style=(Style)studio.Resources["ChatOption"]};
 }
 void AccessMenu(){
  var menu=DarkMenu(D("workMode"));
  var heading=Option(Caption("Como a Pipa deve aprovar ações?",14));heading.IsEnabled=false;menu.Items.Add(heading);
  for(int n=0;n<3;n++){
   int index=n;
   var entry=Option(AccessRow(index,AccessLevel()==index,410));
   entry.SetValue(System.Windows.Automation.AutomationProperties.NameProperty,AccessNames[index]);
   entry.Click+=delegate{SetAccess(index,2);};menu.Items.Add(entry);
  }
  var more=Option("Configurar permissões…");more.Click+=delegate{Go("computer");};menu.Items.Add(more);
  D("workMode").ContextMenu=menu;
  menu.Closed+=delegate{D("workMode").ContextMenu=null;};menu.IsOpen=true;
 }
}
