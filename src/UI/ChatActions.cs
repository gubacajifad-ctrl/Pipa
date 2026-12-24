using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Security.Cryptography;
using System.Web.Script.Serialization;
using System.Text;
internal sealed partial class ChatRecord {
 public bool Pinned {get;set;}
 public string Project {get;set;}
 public string Caption {get{return string.IsNullOrEmpty(Project)?Date:Path.GetFileName(Project)+"   ·   "+Date;}}
 string Meta {get{return FileName+".meta";}}
 internal ChatRecord Restore(){
  if(File.Exists(Meta)){
   var m=new JavaScriptSerializer().Deserialize<ChatRecord>(LocalStore.ReadSettings(Meta));
   if(string.IsNullOrWhiteSpace(m.Title))throw new InvalidDataException();
   Title=m.Title;Project=m.Project;Pinned=m.Pinned;
  }
  return this;
 }
 public ChatRecord(){}
 internal void Update(string title,bool pinned,string project){
  title=title.Trim();
  if(title==""||title.Any(char.IsControl)||title.Length>100)throw new ArgumentException("Use um título de até 100 caracteres.");
  var data=new JavaScriptSerializer().Serialize(new {Title=title,Pinned=pinned,Project=project});
  string tmp=LocalStore.Scratch(".tmp");
  try{
   File.WriteAllBytes(tmp,ProtectedData.Protect(Encoding.UTF8.GetBytes(data),null,DataProtectionScope.CurrentUser));
   if(File.Exists(Meta))File.Replace(tmp,Meta,null);else File.Move(tmp,Meta);
   Title=title;Pinned=pinned;Project=project;
  }finally{if(File.Exists(tmp))File.Delete(tmp);}
 }
 internal void Delete(){
  File.Delete(Meta);File.Delete(FileName);
 }
}
partial class Fox {
 void Archive(string folder){
  IndexChats();
  var filter=Desk<ComboBox>("chatProject");
  filter.ItemsSource=new[]{"Todos os projetos"}.Concat(cfg.computer.projects.Concat(chats.Select(x=>x.Project).Where(x=>!string.IsNullOrEmpty(x))).Distinct()).ToList();
  filter.SelectedItem=folder??"Todos os projetos";
  Desk<TextBox>("filterChats").Clear();FilterChats();Page("archive");
  Desk<TextBox>("filterChats").Focus();
 }
 void EditChat(ChatRecord c,Action edit){
  try{
   edit();Recent();
   if(returnPage=="archive")FilterChats();
   if(returnPage=="thread"&&activeChat==c)Desk<TextBlock>("title").Text=c.Title;
  }catch(Exception e){Status("Não foi possível atualizar a conversa. "+e.Message);}
 }
 void RenameChat(ChatRecord c){
  var dialog=new Window{Title="Renomear conversa",Owner=studio,Width=450,SizeToContent=SizeToContent.Height,WindowStartupLocation=WindowStartupLocation.CenterOwner,ResizeMode=ResizeMode.NoResize,Background=studio.Background,Foreground=Brushes.White};
  var body=new StackPanel{Margin=new Thickness(24)};dialog.Content=body;
  body.Children.Add(Line("Renomear conversa",true));
  var input=new TextBox{Text=c.Title,MaxLength=100,Padding=new Thickness(9),FontSize=15};body.Children.Add(input);
  var row=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,18,0,0)};
  row.Children.Add(new Button{Content="Cancelar",IsCancel=true,Padding=new Thickness(14,7,14,7)});
  var save=new Button{Content="Salvar",IsDefault=true,Margin=new Thickness(8,0,0,0),Padding=new Thickness(14,7,14,7)};
  save.Click+=delegate{if(!string.IsNullOrWhiteSpace(input.Text))dialog.DialogResult=true;};
  row.Children.Add(save);body.Children.Add(row);dialog.Loaded+=delegate{input.Focus();input.SelectAll();};
  if(dialog.ShowDialog()==true)EditChat(c,()=>c.Update(input.Text,c.Pinned,c.Project));
 }
 void ChatMenu(ChatRecord c,Button origin){
  var menu=new ContextMenu{PlacementTarget=origin,Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom,Background=neutral,Foreground=Brushes.White};
  menu.Template=(ControlTemplate)studio.Resources["ChatMenu"];
  var style=(Style)studio.Resources["ChatOption"];
  Func<string,string,Action,MenuItem> item=(label,icon,run)=>{
   var m=new MenuItem{Style=style,Header=label,Icon=Symbol(icon,16),Padding=new Thickness(8,7,14,7)};
   m.Click+=delegate{if(!busy&&!recording)run();};menu.Items.Add(m);return m;
  };
  item("Renomear","pencil-simple",()=>RenameChat(c));
  item(c.Pinned?"Desafixar":"Fixar",c.Pinned?"push-pin-slash":"push-pin",()=>EditChat(c,()=>c.Update(c.Title,!c.Pinned,c.Project)));
  var move=item("Mover para projeto","folder-open",()=>{});
  foreach(var dir in new[]{""}.Concat(cfg.computer.projects)){
   var option=new MenuItem{Style=style,Header=dir==""?"Sem projeto":Path.GetFileName(dir),ToolTip=dir,IsChecked=dir==(c.Project??"")};
   option.Click+=delegate{EditChat(c,()=>c.Update(c.Title,c.Pinned,dir));};
   move.Items.Add(option);
  }
  var add=new MenuItem{Style=style,Header="Adicionar projeto…"};add.Click+=delegate{
   using(var pick=new System.Windows.Forms.FolderBrowserDialog{Description="Escolha o projeto para esta conversa"}){
    if(pick.ShowDialog()!=System.Windows.Forms.DialogResult.OK)return;
    EditChat(c,()=>{
     var dir=WorkspaceFiles.Root(pick.SelectedPath);
     if(!cfg.computer.projects.Contains(dir)&&!Change(()=>cfg.computer.projects.Add(dir)))return;
     if(!projects.Contains(dir))projects.Add(dir);
     c.Update(c.Title,c.Pinned,dir);RefreshNavigation();
     if(returnPage=="archive")Archive(dir);
    });
   }
  };move.Items.Add(add);
  menu.Items.Add(new Separator{Opacity=.22});
  item("Excluir","trash",()=>{
   if(MessageBox.Show(studio,"Excluir permanentemente esta conversa e todas as suas mensagens?\n\n"+c.Title,"Excluir conversa",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
   EditChat(c,()=>{c.Delete();chats.Remove(c);if(c==activeChat){ResetConversation();if(returnPage=="thread")Page("welcome");}});
  }).Foreground=Brushes.Salmon;
  origin.ContextMenu=menu;
  menu.Closed+=delegate{origin.ContextMenu=null;};
  menu.IsOpen=true;
 }
}
