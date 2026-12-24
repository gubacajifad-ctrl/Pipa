using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;

partial class Fox {
 List<string> projects;
 string returnPage="welcome";
 readonly Dictionary<string,Button> navigation=new Dictionary<string,Button>();
 readonly string[] pages={"agent","audio","privacy","shortcuts","api","models","extensions","projects","server","computer"};
 readonly string[] names={"Preferências","Aparência e voz","Persona","Atalhos","Provedores","Modelos","Extensões","Projetos","Servidor","Computador"};
 static readonly Brush highlight=new SolidColorBrush(Color.FromRgb(56,48,74));
 static Button Link(string label,Action run){
  var b=new Button{Content=label,HorizontalAlignment=HorizontalAlignment.Stretch,HorizontalContentAlignment=HorizontalAlignment.Left,ToolTip=label,Margin=new Thickness(0,2,0,2)};
  b.Click+=delegate{run();};return b;
 }
 static TextBlock Line(string label,bool title=false){
  return new TextBlock{Text=label,TextWrapping=TextWrapping.Wrap,FontSize=title?23:15,LineHeight=title?31:22,FontWeight=title?FontWeights.SemiBold:FontWeights.Normal,Opacity=title?1:.8,Margin=new Thickness(4,6,4,12)};
 }
 void Highlight(string name){
  foreach(var pair in navigation)pair.Value.Background=pair.Key==name?highlight:Brushes.Transparent;
 }
 void Go(string id){

  Section(id);Page("options");
  if(sections.Contains(id))return;
  var panel=Get<StackPanel>("extraGroup");
  panel.Children.Clear();panel.Children.Add(Line(names[Array.IndexOf(pages,id)],true));
  Action<string,Action> add=(label,click)=>panel.Children.Add(Link(label,click));
  if(id=="shortcuts"){
   panel.Children.Add(Line("F11     Tela cheia ou modo compacto\n\nEsc     Voltar ou parar a navegação\n\nEnter     Enviar mensagem\n\nShift + Enter     Nova linha\n\nCtrl + N     Novo chat\n\nCtrl + ,     Preferências"));
  }else if(id=="projects"){
   add("＋   Adicionar projeto",AddProject);
   var filter=new TextBox{ToolTip="Pesquisar projetos",Margin=new Thickness(0,10,0,10)};
   panel.Children.Add(Line("Pesquisar projetos"));panel.Children.Add(filter);
   var rows=new StackPanel();panel.Children.Add(rows);
   Action refresh=()=>{
    rows.Children.Clear();
    foreach(string dir in projects.Where(x=>x.IndexOf(filter.Text,StringComparison.CurrentCultureIgnoreCase)>=0)){
     var row=new DockPanel();
     var remove=Link("Remover",()=>{projects.Remove(dir);if(T("workFolder").Text==dir)T("workFolder").Clear();Go("projects");Status("Salve para desvincular. Os arquivos serão mantidos.");});
     DockPanel.SetDock(remove,Dock.Right);row.Children.Add(remove);
     row.Children.Add(Link((dir==T("workFolder").Text?"●   ":"")+Path.GetFileName(dir),()=>SelectProject(dir)));row.ToolTip=dir;
     rows.Children.Add(row);
    }
   };
   filter.TextChanged+=delegate{refresh();};refresh();
   panel.Children.Add(Line("Selecione uma pasta para ativá-la. Na barra lateral, clique no projeto para ver seus chats."));
  }else if(id=="server"){
   Servers(panel);
  }else if(id=="models"){
   panel.Children.Add(Line("Modelo atual     "+cfg.model));
   add("Gerenciar modelos do provedor",()=>Go("api"));
   ModelOptions(panel);
   panel.Children.Add(Line("Modelo principal",true));
   foreach(var model in cfg.models)add((cfg.model==model?"●   ":"○   ")+model,()=>{
    if(!busy&&!recording){Get<ComboBox>("active").SelectedItem=model;Go("models");}
   });
  }else if(id=="extensions"){
   Extensions(panel);
  }
 }
 IEnumerable<Profile> Profiles(){
  if(ready)yield return Profile.From(cfg);
  foreach(var p in cfg.profiles)yield return p;
 }
 void SelectProject(string path){
  if(busy||recording)return;
  try{
   T("workFolder").Text=WorkspaceFiles.Root(path);
   if(!projects.Contains(path))projects.Add(path);
   Go("computer");Get<Expander>("advancedComputer").IsExpanded=true;Get<Expander>("folderPanel").IsExpanded=true;Status("Salve para ativar o projeto. Confira as permissões da pasta.");
  }catch(Exception e){Status(e.Message);}
 }
 void AddProject(){
  using(var picker=new System.Windows.Forms.FolderBrowserDialog{Description="Selecione a pasta do projeto"}){
   if(picker.ShowDialog()==System.Windows.Forms.DialogResult.OK)SelectProject(picker.SelectedPath);
  }
 }
 void RefreshNavigation(){
  var dir=cfg.computer.folder;
  string project=dir==""?"Escolher projeto":Path.GetFileName(dir);
  Desk<TextBlock>("greeting").Text=dir==""?"Como posso ajudar?":"O que vamos fazer em "+project+"?";
  Desk<TextBlock>("projectLabel").Text=project;
  ShowDesk("projectName",dir!=""&&studio.ActualWidth>=1150);
  var links=Desk<StackPanel>("projectLinks");links.Children.Clear();
  foreach(string path in cfg.computer.projects){
   var b=Link(Path.GetFileName(path),()=>Archive(path));b.Content=Caption("folder-simple",Path.GetFileName(path));
   if(path==dir)b.Background=highlight;links.Children.Add(b);
  }
  if(links.Children.Count==0)links.Children.Add(Link("Escolher pasta",AddProject));
  Recent();
 }
 Reader personalBrowser;
 void OpenBrowser(){OpenBrowser(null);}
 async void OpenBrowser(string link){
  if(personalBrowser!=null){if(link==null)personalBrowser.Activate();else personalBrowser.OpenLink(link);return;}
  string initial=null;
  using(var liteStop=new System.Threading.CancellationTokenSource())
  using(var lite=new Reader(liteStop)){
   personalBrowser=lite;
   try{initial=await lite.LightWindow(cfg.computer,link);}
   catch(Exception ex){Status(ex.Message);}
   finally{personalBrowser=null;}
  }
  if(initial==null)return;
  using(var stop=new System.Threading.CancellationTokenSource())
  using(var reader=new Reader(stop)){
   personalBrowser=reader;
   try{await reader.Manual(cfg.computer,initial);}
   catch(Exception ex){if(!stop.IsCancellationRequested)Status(ex.Message);}
   finally{personalBrowser=null;}
  }
 }
 void SetupNavigation(){
  var icons=new[]{"sliders-horizontal","palette","brain","keyboard","plugs","sparkle","puzzle-piece","folder-simple","hard-drives","desktop"};
  for(int i=0;i<pages.Length;i++){
   string page=pages[i];var b=Link(names[i],()=>Go(page));
   var parts=new StackPanel{Orientation=Orientation.Horizontal};
   parts.Children.Add(Symbol(icons[i]));
   parts.Children.Add(new TextBlock{Text=names[i]});b.Content=parts;
   if(i==4||i==9)b.Margin=new Thickness(0,15,0,2);
   navigation.Add(page,b);Desk<StackPanel>("settingsList").Children.Add(b);
  }
  var filter=Desk<TextBox>("findSettings");
  filter.TextChanged+=delegate{ShowDesk("findHint",filter.Text=="");foreach(var entry in navigation)entry.Value.Visibility=entry.Value.ToolTip.ToString().IndexOf(filter.Text,StringComparison.CurrentCultureIgnoreCase)>=0?Visibility.Visible:Visibility.Collapsed;};
  D("back").Click+=delegate{Page(returnPage);};
  D("projectName").Click+=delegate{Go("projects");};
  D("addProject").Click+=delegate{AddProject();};
  D("more").Click+=delegate{
   var menu=DarkMenu(D("more"));
   Action<string,Action> item=(title,run)=>{var b=Option(title);b.Click+=delegate{run();};menu.Items.Add(b);};
   foreach(var key in cfg.skills.Keys.Where(x=>!cfg.disabledSkills.Contains(x)))item("Habilidade   ·   "+key,()=>SelectAddon(null,key));
   foreach(var extension in cfg.addons.Where(x=>x.Rule(cfg)>0))item((extension.Remote?"MCP":"Plugin")+"   ·   "+extension.name,()=>SelectAddon(extension,null));
   item("Nova tarefa",()=>{Page("taskScroll");EditTask(null,false);});
   item("Somente conversar",()=>SetAccess(-1,0));
   item("Planejar sem executar",()=>SetAccess(-1,1));
   item("Gerenciar extensões",()=>Go("extensions"));
   item("Navegador da Pipa",OpenBrowser);
   item("Escolher janela",()=>{if(!busy&&PickWindow())Status("Janela selecionada: "+target.Name);});
   item("Analisar janela",()=>Prompt("O que aparece na minha tela?"));
   item("Pesquisar na web",()=>Prompt("Pesquise sobre "));
   item("Pesquisar e resumir",()=>Prompt("Pesquise e resuma "));
   item("Projetos",()=>Go("projects"));
   menu.IsOpen=true;
  };
  studio.PreviewKeyDown+=(o,e)=>{
   if(Keyboard.Modifiers!=ModifierKeys.Control)return;
   if(e.Key==Key.N&&D("fresh").IsEnabled){D("fresh").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));e.Handled=true;}
   if(e.Key==Key.OemComma){Go("agent");e.Handled=true;}
  };
 }
}
