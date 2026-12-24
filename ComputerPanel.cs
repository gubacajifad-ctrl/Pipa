using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

partial class Fox {
 readonly Dictionary<string,ComboBox> policies=new Dictionary<string,ComboBox>();
 Dictionary<string,string> programs;
 void SetupComputer(){
  var c=cfg.computer;
  programs=new Dictionary<string,string>(c.programs,StringComparer.OrdinalIgnoreCase);
  T("workFolder").Text=c.folder;
  Get<CheckBox>("autonomous").IsChecked=c.autonomous;
  T("vision").Text=c.visionModel;
  projects=new List<string>(c.projects);
  if(c.folder!=""&&!projects.Contains(c.folder))projects.Add(c.folder);
  Get<ComboBox>("engine").SelectedIndex=c.engine;
  foreach(var tool in DesktopTools.All){
   var row=new DockPanel{Margin=new Thickness(0,5,0,6)};
   var choice=new ComboBox{Width=116,Padding=new Thickness(6),ItemsSource=new[]{"Bloquear","Perguntar","Permitir"},SelectedIndex=c.Permission(tool.Id)};
   choice.SetValue(System.Windows.Automation.AutomationProperties.NameProperty,tool.Label);
   policies[tool.Id]=choice;
   DockPanel.SetDock(choice,Dock.Right);row.Children.Add(choice);
   var info=new StackPanel();
   info.Children.Add(new TextBlock{Text=tool.Label,FontWeight=FontWeights.SemiBold});
   info.Children.Add(new TextBlock{Text=tool.Example,Opacity=.75,FontSize=12,TextWrapping=TextWrapping.Wrap});
   row.Children.Add(info);Get<StackPanel>("policyRows").Children.Add(row);
  }
  ShowApprovals();
  B("tryInput").Click+=delegate{TestControls();};
  B("chooseFolder").Click+=delegate{
   using(var picker=new System.Windows.Forms.FolderBrowserDialog{Description="Pasta de trabalho da Pipa"}){
    if(picker.ShowDialog()!=System.Windows.Forms.DialogResult.OK)return;
    try{T("workFolder").Text=WorkspaceFiles.Root(picker.SelectedPath);}catch(Exception e){Status(e.Message);}
   }
  };
  B("forgetFolder").Click+=delegate{T("workFolder").Clear();};
  B("addProgram").Click+=delegate{
   var picker=new Microsoft.Win32.OpenFileDialog{Filter="Aplicativos Windows|*.exe",CheckFileExists=true,Multiselect=false};
   if(picker.ShowDialog(full?studio:w)!=true)return;
   string path=picker.FileName;
   string name=Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
   if(DesktopTools.BuiltIn.ContainsKey(name)||path.StartsWith(@"\\")||!path.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)){Status("Use outro aplicativo local com nome único.");return;}
   if(programs.ContainsKey(name)){Status("Nome já cadastrado. Remova o cadastro anterior primeiro.");return;}
   programs.Add(name,path);ProgramList();
  };
  ProgramList();
 }
 void ProgramList(){
  var stack=Get<StackPanel>("registered");stack.Children.Clear();
  foreach(var pair in programs){
   var row=new DockPanel{Margin=new Thickness(0,3,0,3)};
   var remove=new Button{Content="Remover",Background=neutral,Padding=new Thickness(8,4,8,4)};
   remove.Click+=delegate{programs.Remove(pair.Key);ProgramList();};
   DockPanel.SetDock(remove,Dock.Right);row.Children.Add(remove);
   row.Children.Add(new TextBlock{Text=pair.Key+"   ·   "+pair.Value,ToolTip=pair.Value,TextTrimming=TextTrimming.CharacterEllipsis,VerticalAlignment=VerticalAlignment.Center});
   stack.Children.Add(row);
  }
 }
 ComputerSettings ReadComputer(){
  var c=new ComputerSettings{autonomous=Get<CheckBox>("autonomous").IsChecked==true,visionModel=T("vision").Text.Trim(),projects=new List<string>(projects),folder=T("workFolder").Text.Trim(),engine=Get<ComboBox>("engine").SelectedIndex,programs=new Dictionary<string,string>(programs)};
  if(c.folder!=""&&c.folder!=cfg.computer.folder)c.folder=WorkspaceFiles.Root(c.folder);
  if(c.folder!=""&&!c.projects.Contains(c.folder))c.projects.Add(c.folder);
  foreach(var pair in policies)c.rules[pair.Key]=pair.Value.SelectedIndex;
  return c;
 }
 bool ConfirmComputer(string details){
  var dialog=new Window{Owner=full?studio:w,Title="Pipa • Autorizar ação",WindowStartupLocation=WindowStartupLocation.CenterScreen,
   Width=488,SizeToContent=SizeToContent.Height,ResizeMode=ResizeMode.NoResize,Background=neutral,Foreground=Brushes.White,FontSize=15};
  var body=new StackPanel{Margin=new Thickness(22)};dialog.Content=body;
  body.Children.Add(new TextBlock{Text="Permitir esta ação uma vez?",FontSize=21,FontWeight=FontWeights.SemiBold});
  body.Children.Add(new ScrollViewer{MaxHeight=300,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Margin=new Thickness(0,18,0,18),
   Content=new TextBlock{Text=details,TextWrapping=TextWrapping.Wrap}});
  var row=new System.Windows.Controls.Primitives.UniformGrid{Rows=1};
  row.Children.Add(new Button{IsCancel=true,Content="Cancelar",Padding=new Thickness(10)});
  var ok=new Button{Content="Permitir uma vez",Background=Brushes.PeachPuff,Padding=new Thickness(10)};
  ok.Click+=delegate{dialog.DialogResult=true;};row.Children.Add(ok);body.Children.Add(row);
  return dialog.ShowDialog()==true;
 }
 async Task<string> ExecuteComputer(DesktopTool tool,string arg,Func<Task<string>> step=null){
  string outcome="Falhou";
  try{
   string result=await DesktopTools.Dispatch(cfg,tool,arg,ConfirmComputer,step??(()=>Interactive(tool.Id,arg)));
   outcome=result.StartsWith("Operação cancelada")?"Cancelada":result.StartsWith("Ação bloqueada")?"Bloqueada":"Processada";
   return result;
  }finally{
   ActivityLog.Add(cfg,tool.Label,outcome);Activity();
   try{LocalStore.Persist(cfg);}catch(Exception){logError="Não foi possível registrar a atividade.";}
  }
 }
}
