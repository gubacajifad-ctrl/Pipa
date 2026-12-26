using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;

internal sealed partial class ChatRecord {
 public string FileName {get;set;}
 public long Modified {get;set;}
 public bool Warning {get;set;}
 internal DateTime Changed;
 public string Title {get;set;}
 public string Date {get{return Changed.ToLocalTime().ToString("dd/MM/yyyy  HH:mm");}}
 internal static string Folder {get{return Path.ChangeExtension(LocalStore.file,"chats");}}
 internal static IEnumerable<ChatRecord> Read(){
  var parser=new System.Web.Script.Serialization.JavaScriptSerializer();
  foreach(var row in LocalStore.ChatIndex()){
   var c=parser.Deserialize<ChatRecord>(row);
   c.Changed=DateTime.FromFileTimeUtc(c.Modified);
   yield return c;
  }
 }
 internal static string Label(string s){return LocalStore.Title(s);}
}
partial class Fox {
 List<ChatRecord> chats=new List<ChatRecord>();
 ChatRecord activeChat;
 bool indexed;
 void IndexChats(){
  if(indexed)return;
  try{
   chats=ChatRecord.Read().OrderByDescending(c=>c.Changed).ToList();
   if(chats.Any(c=>c.Warning))logError="Não foi possível carregar dados de organização de uma conversa.";
   indexed=true;
  }
  catch(IOException){logError="Não foi possível ler a lista de conversas.";}
  catch(UnauthorizedAccessException){logError="Sem acesso à pasta de conversas.";}
 }
 void RecordMessage(string text,bool user){
  IndexChats();
  if(activeChat==null){
   if(!user)return;
   Directory.CreateDirectory(ChatRecord.Folder);
   activeChat=new ChatRecord{FileName=Path.Combine(ChatRecord.Folder,Guid.NewGuid().ToString("N")+".chat"),Title=ChatRecord.Label(text)};
  }
  LocalStore.AppendChat(text,user,activeChat.FileName);
  activeChat.Changed=DateTime.UtcNow;
  if(chats.Count==0||chats[0]!=activeChat){
   chats.Remove(activeChat);chats.Insert(0,activeChat);
   if(full)Recent();
  }
 }
 void ResetConversation(){
  ClearAddon();activeChat=null;history.Clear();parkedCards.Clear();earlier=0;
  Get<StackPanel>("messages").Children.Clear();Visible("older",false);
  T("input").Clear();if(studio!=null)Draft.Clear();
 }
 void ResumeChat(ChatRecord chat){
  if(busy||recording)return;
  if(!File.Exists(chat.FileName)){Status("Conversa indisponível.");return;}
  if(activeChat!=chat){
   ResetConversation();activeChat=chat;earlier=-1;
   LoadEarlier(true);
  }
  Recent();Page("thread");Draft.Focus();
 }
 void Recent(){
  IndexChats();
  var recent=Desk<StackPanel>("recents");recent.Children.Clear();
  foreach(var chat in chats.Where(c=>c.Pinned).Concat(chats.Where(c=>!c.Pinned)).Take(5)){
   var row=new ContentControl{Content=chat,ContentTemplate=(DataTemplate)studio.Resources["recentRow"],HorizontalContentAlignment=HorizontalAlignment.Stretch};
   if(chat==activeChat)row.Background=highlight;
   recent.Children.Add(row);
  }
  ShowDesk("noRecent",chats.Count==0);
 }
 void FilterChats(){
  var term=Desk<TextBox>("filterChats").Text.Trim();
  string folder=Desk<ComboBox>("chatProject").SelectedItem as string;
  var results=chats.Where(c=>(folder==null||folder=="Todos os projetos"||folder==c.Project)&&c.Title.IndexOf(term,StringComparison.CurrentCultureIgnoreCase)>=0).OrderByDescending(c=>c.Pinned).ToList();
  Desk<ListBox>("chatList").ItemsSource=results;
  ShowDesk("noMatches",results.Count==0);
  ShowDesk("chatHint",term.Length==0);
 }
 void SetupChats(){
  var search=Desk<TextBox>("filterChats");
  search.TextChanged+=delegate{FilterChats();};
  D("past").Click+=delegate{Archive(null);};
  Desk<ComboBox>("chatProject").SelectionChanged+=delegate{FilterChats();};
  D("fresh").Click+=delegate{
   if(busy||recording)return;
   ResetConversation();Recent();Page("welcome");Draft.Focus();
  };
  var list=Desk<ListBox>("chatList");
  foreach(FrameworkElement group in new FrameworkElement[]{list,Desk<StackPanel>("recents")}){
   group.AddHandler(Button.ClickEvent,new RoutedEventHandler((o,e)=>{
    var b=e.OriginalSource as Button;
    if(b==null||!(b.DataContext is ChatRecord)||busy||recording)return;
    var c=(ChatRecord)b.DataContext;
    if((string)b.Tag=="actions")ChatMenu(c,b);else ResumeChat(c);
   }));
  }
  list.PreviewKeyDown+=(o,e)=>{if(e.Key==Key.Enter&&!(e.OriginalSource is Button)&&list.SelectedItem is ChatRecord){ResumeChat((ChatRecord)list.SelectedItem);e.Handled=true;}};
 }
}
