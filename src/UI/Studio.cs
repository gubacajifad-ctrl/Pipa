using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Collections.Generic;

partial class Fox {
 Window studio,companion;
 bool full,closing;
 readonly Stack<Action> restore=new Stack<Action>();
 T Desk<T>(string name) where T:class{return (T)studio.FindName(name);}
 Button D(string name){return Desk<Button>(name);}
 TextBox Draft {get{return Desk<TextBox>("draft");}}
 void ShowDesk(string name,bool show){Desk<UIElement>(name).Visibility=show?Visibility.Visible:Visibility.Collapsed;}
 void ConnectStudio(){

  w.PreviewKeyDown+=(o,e)=>{if(e.Key==Key.F11){e.Handled=true;EnterStudio();}};
  w.Closed+=delegate{closing=true;if(studio!=null)studio.Close();};
 }
 void InitializeStudio(){
  using(var source=typeof(Fox).Assembly.GetManifestResourceStream("Studio.xaml"))studio=(Window)XamlReader.Load(source);
  Assets(studio);SetupNavigation();
  studio.WindowState=WindowState.Maximized;
  studio.MaxHeight=SystemParameters.PrimaryScreenHeight;
  studio.Closing+=(o,e)=>{if(!closing){e.Cancel=true;LeaveStudio();}};
  studio.PreviewKeyDown+=(o,e)=>{if(e.Key==Key.Escape&&stopping!=null){e.Handled=true;stopping.Cancel();return;}if(e.Key==Key.Escape&&Desk<Border>("options").IsVisible){e.Handled=true;Page(returnPage);return;}if(e.Key==Key.Escape||e.Key==Key.F11){e.Handled=true;LeaveStudio();}};
  studio.SizeChanged+=delegate{
   ShowDesk("projectName",cfg.computer.folder!=""&&studio.ActualWidth>=1150);
   if(studio.ActualWidth<840&&Desk<Border>("options").Visibility!=Visibility.Visible)ShowDesk("sidebar",false);
  };
  Art.Draw(Desk<Canvas>("logo"),6,4,false);
  Art.Draw(Desk<Canvas>("portrait"),6,4,false);
  D("exit").Click+=delegate{LeaveStudio();};
  D("menu").Click+=delegate{ShowDesk("sidebar",!Desk<Border>("sidebar").IsVisible);};
  D("settings").Click+=delegate{Section(ready?"agent":"api");Page("options");};
  D("tasks").Click+=delegate{Page("taskScroll");};
  SetupChats();SetupQueue();D("attachment").Click+=delegate{ClearAddon();};
  Desk<TextBox>("reportName").Text=reportTitle;
  Desk<TextBox>("reportUrls").Text=reportSources;
  Desk<CheckBox>("urgentReport").IsChecked=urgentDraft;
  D("workMode").Click+=delegate{AccessMenu();};
  D("create").Click+=delegate{EditTask(null,false);};
  D("submit").Click+=delegate{SendDraft();};
  D("voice").Click+=delegate{Run(true);};
  Draft.TextChanged+=delegate{ShowDesk("placeholder",Draft.Text.Length==0);};
  Draft.PreviewKeyDown+=(o,e)=>{if(e.Key==Key.Enter&&Keyboard.Modifiers==ModifierKeys.None){e.Handled=true;SendDraft();}};
  D("model").Click+=delegate{
   if(!ready){Page("options");return;}
   var menu=DarkMenu(D("model"));
   foreach(string id in cfg.models){
    var item=Option((id==cfg.model?"✓    ":"      ")+id);
    item.Click+=delegate{Get<ComboBox>("active").SelectedItem=id;SyncStudio();};
    menu.Items.Add(item);
   }
   menu.IsOpen=true;
  };
 }
 void Prompt(string text){ClearAddon();Page(activeChat!=null||history.Count>0?"thread":"welcome");Draft.Text=text;Draft.CaretIndex=text.Length;Draft.Focus();}
 void SendDraft(){
  if(busy||recording||string.IsNullOrWhiteSpace(Draft.Text))return;
  T("input").Text=Draft.Text;Run(false);
  Draft.Text=T("input").Text;
 }
 void SyncStudio(){
  if(!full)return;
  D("workMode").Content=AccessLabel();
  Desk<TextBlock>("notice").Text=Get<TextBlock>("status").Text;
  D("model").ToolTip=ready?cfg.model:"Conectar provedor";
  Desk<TextBlock>("modelLabel").Text=ready?cfg.model.Substring(cfg.model.LastIndexOf('/')+1):"Escolher IA   ⌄";
  D("submit").IsEnabled=D("workMode").IsEnabled=D("model").IsEnabled=D("fresh").IsEnabled=D("past").IsEnabled=!busy&&!recording;
  D("voice").IsEnabled=!busy;
  D("settings").IsEnabled=D("tasks").IsEnabled=!recording;
  D("voice").SetValue(System.Windows.Automation.AutomationProperties.NameProperty,recording?"Finalizar":"Falar");
  ShowDesk("voiceIcon",!recording);ShowDesk("stopIcon",recording);
 }
 void Page(string name){
  foreach(var id in new[]{"thread","taskScroll","welcome","options","archive"})ShowDesk(id,id==name);
  bool options=name=="options";
  if(!options)returnPage=name;
  ShowDesk("settingsNav",options);ShowDesk("normalNav",!options);
  if(options){ShowDesk("sidebar",true);Highlight(activeSection);}

  ShowDesk("composer",name=="thread"||name=="welcome");
  if(name=="taskScroll")ShowAgenda();
  if(name=="options"){Visible("prefs",true);Visible("save",activeSection!="server"&&activeSection!="extensions"&&activeSection!="shortcuts"&&activeSection!="models");}
  Desk<TextBlock>("title").Text=name=="options"?"Configurações":name=="taskScroll"?"Minhas tarefas":name=="archive"?"Histórico":name=="welcome"?"Nova conversa":activeChat==null?"Conversa":activeChat.Title;
  D("fresh").Background=name=="welcome"?highlight:Brushes.Transparent;
  D("past").Background=name=="archive"?highlight:Brushes.Transparent;
  D("tasks").Background=name=="taskScroll"?highlight:Brushes.Transparent;
  if(name=="thread")Get<ScrollViewer>("scroll").ScrollToEnd();
  SyncStudio();
 }
 void MoveTo(string control,string target){
  var child=Get<FrameworkElement>(control);
  var panel=child.Parent as Panel;
  var parent=child.Parent as ContentControl;
  var host=Desk<Panel>(target);
  int index=panel==null?0:panel.Children.IndexOf(child);
  var visibility=child.Visibility;
  double height=child.Height,max=child.MaxHeight;
  if(panel!=null)panel.Children.Remove(child);else parent.Content=null;
  child.Visibility=Visibility.Visible;child.Height=double.NaN;child.MaxHeight=double.PositiveInfinity;
  host.Children.Add(child);
  restore.Push(delegate{
   host.Children.Remove(child);
   child.Height=height;child.MaxHeight=max;child.Visibility=visibility;
   if(panel!=null)panel.Children.Insert(index,child);else parent.Content=child;
  });
 }
 void StyleMessage(Border b){
  bool user=(bool)b.Tag;
  b.Background=user?highlight:Brushes.Transparent;
  b.HorizontalAlignment=user?HorizontalAlignment.Right:HorizontalAlignment.Left;
  b.CornerRadius=new CornerRadius(16,16,user?4:16,user?16:4);
  b.Padding=new Thickness(full?15:9);
 }
 void RefreshColors(){
  foreach(Border b in Get<StackPanel>("messages").Children)StyleMessage(b);

 }
 readonly List<Tuple<string,bool,bool>> parkedCards=new List<Tuple<string,bool,bool>>();
 void RestoreCards(){
  for(int i=parkedCards.Count-1;i>=0;i--){
   var card=parkedCards[i];
   Message(card.Item1,card.Item2,true,card.Item3);
  }
  parkedCards.Clear();
 }
 void EnterStudio(){
  if(full)return;
  if(petClicks!=null)petClicks.Cancel();
  EnsurePanel();
  RestoreCards();
  if(studio==null)InitializeStudio();
  full=true;
  Visible("smallTabs",false);RefreshNavigation();
  Tasks();Draft.Text=T("input").Text;
  MoveTo("scroll","thread");
  DockPanel.SetDock(B("save"),Dock.Bottom);
  MoveTo("save","configHost");MoveTo("prefs","configHost");
  Get<TextBlock>("report").Foreground=Brushes.PeachPuff;
  RefreshColors();
  Page(recording||busy||activeChat!=null||history.Count>0?"thread":"welcome");
  Visible("bubble",false);
  studio.Show();w.Hide();companion.Hide();studio.Activate();Draft.Focus();
 }
 void LeaveStudio(){
  if(!full)return;
  ClearAddon();full=false;Visible("smallTabs",true);
  if(!System.Linq.Enumerable.Contains(sections,activeSection))Section("agent");
  T("input").Text=Draft.Text;
  while(restore.Count>0)restore.Pop()();
  Tasks();RefreshColors();
  Get<TextBlock>("report").Foreground=Brushes.PeachPuff;
  if(studio.IsKeyboardFocusWithin)Keyboard.ClearFocus();
  studio.Hide();w.Show();companion.Show();w.Activate();
  if(Get<Border>("panel").Visibility!=Visibility.Visible)w.Hide();
  ReleaseChatWhenHidden();
  Get<ScrollViewer>("scroll").ScrollToEnd();
 }
}
