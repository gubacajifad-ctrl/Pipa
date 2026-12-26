using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;

partial class Fox {
 // Only keep a dirty form alive. The composer and report form have lightweight drafts.
 string savedInput="",reportTitle="",reportSources="";
 bool urgentDraft,projectDraft,settingsDirty;
 int pendingCatalogs;
 [System.Runtime.InteropServices.DllImport("psapi.dll")]
 static extern bool EmptyWorkingSet(IntPtr process);
 [System.Runtime.InteropServices.DllImport("kernel32.dll")]
 static extern IntPtr GetCurrentProcess();
 long lastRelease=-60000;
 DispatcherTimer reclaim;
 void ReclaimAfterClose(){
  if(reclaim==null){
   reclaim=new DispatcherTimer(DispatcherPriority.ApplicationIdle){Interval=TimeSpan.FromSeconds(3)};
   reclaim.Tick+=delegate{
    reclaim.Stop();
    if(closing||busy||recording||full||!panelPending||reading!=null||rise!=0||
       Get<Border>("panel").IsVisible||Get<Border>("bubble").IsVisible)return;
    long now=animationClock.ElapsedMilliseconds;
    if(now-lastRelease<60000){
     reclaim.Interval=TimeSpan.FromMilliseconds(60000-(now-lastRelease));
     reclaim.Start();return;
    }
    lastRelease=now;
    // WPF releases its references asynchronously. Avoid a full collection on small chats.
    if(GC.GetTotalMemory(false)>=7L*1024*1024)
     GC.Collect(GC.MaxGeneration,GCCollectionMode.Optimized,true);
    // Offer cold pages back to Windows once per transition, never on a polling loop.
    EmptyWorkingSet(GetCurrentProcess());
   };
   w.Closed+=delegate{reclaim.Stop();};
  }
  reclaim.Stop();reclaim.Interval=TimeSpan.FromSeconds(3);reclaim.Start();
 }
 void GuardSettings(){
  var prefs=Get<ScrollViewer>("prefs");
  prefs.AddHandler(TextBoxBase.TextChangedEvent,new TextChangedEventHandler((o,e)=>settingsDirty=true),true);
  prefs.AddHandler(PasswordBox.PasswordChangedEvent,new RoutedEventHandler((o,e)=>settingsDirty=true),true);
  prefs.AddHandler(Selector.SelectionChangedEvent,new SelectionChangedEventHandler((o,e)=>settingsDirty=true),true);
  RoutedEventHandler changed=(o,e)=>{if(e.OriginalSource is CheckBox)settingsDirty=true;};
  prefs.AddHandler(ToggleButton.CheckedEvent,changed,true);
  prefs.AddHandler(ToggleButton.UncheckedEvent,changed,true);
  prefs.AddHandler(ButtonBase.ClickEvent,new RoutedEventHandler((o,e)=>{
   if(e.OriginalSource is Button)settingsDirty=true;
  }),true);
 }
 void ParkPanel(){
  if(panelPending||settingsDirty||pendingCatalogs!=0||providerOpen!=null||!ready||studio!=null)return;
  savedInput=T("input").Text;
  var prefs=Get<ScrollViewer>("prefs");
  var groups=(StackPanel)prefs.Content;
  panelPending=true;
  System.Windows.Input.FocusManager.SetFocusedElement(w,null);
  ((Border)w.FindName("panel")).Child=null;
  prefs.Content=null;
  groups.Children.Clear();
  NameScope.SetNameScope(panelRoot,null);
  ((StackPanel)panelRoot).Children.Clear();
  panelRoot=null;
  policies.Clear();
  programs=null;projects=null;
  noteDraft=null;editingNote=null;
  providerListDirty=true;
  revision++;
 }
 void ReleaseChatWhenHidden(){
  if(full||busy||recording||panelPending||closing||Get<Border>("panel").IsVisible)return;
  // Closing the chat ends the awake period without cutting off a voice reply.
  if(!Get<Border>("bubble").IsVisible)awake=0;
  w.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(delegate{
   if(full||busy||recording||closing||panelPending||Get<Border>("panel").IsVisible)return;
   var cards=Get<StackPanel>("messages").Children;

   foreach(Border b in cards)parkedCards.Add(Tuple.Create((string)b.DataContext,(bool)b.Tag,b.ToolTip!=null));
   cards.Clear();
   if(studio!=null){
    if(editing)return;
    reportTitle=Desk<TextBox>("reportName").Text;
    reportSources=Desk<TextBox>("reportUrls").Text;
    urgentDraft=Desk<CheckBox>("urgentReport").IsChecked==true;
    projectDraft=Desk<CheckBox>("projectReport").IsChecked==true;
    closing=true;
    try{
     System.Windows.Input.FocusManager.SetFocusedElement(studio,null);
     studio.Close();
     ((Grid)studio.Content).Children.Clear();
     studio.Content=null;
     NameScope.SetNameScope(studio,null);
     studio=null;navigation.Clear();
     // A full studio teardown releases a large visual tree even after a recent nap.
     lastRelease=-60000;
    }
    finally{closing=false;}
   }
   ParkPanel();
   if(panelPending)ReclaimAfterClose();
  }));
 }
}
