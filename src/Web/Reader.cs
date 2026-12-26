using System;
using System.Text;
using System.Collections.Generic;
using System.Windows.Media;
using System.Windows.Input;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Web.Script.Serialization;

internal sealed partial class Reader : IDisposable {
 TextBox address;
 DockPanel toolbar;
 readonly TaskCompletionSource<bool> closed=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
 readonly JavaScriptSerializer parser=new JavaScriptSerializer();
 string[] destinations=new string[0];
 Button Tool(string name,Action run,Dock side=Dock.Left){
  var b=new Button{Content=name,Padding=new Thickness(12,5,12,5),Margin=new Thickness(2,0,2,0),Background=new SolidColorBrush(Color.FromRgb(51,51,56)),Foreground=Brushes.White,BorderThickness=new Thickness(0)};
  DockPanel.SetDock(b,side);toolbar.Children.Add(b);b.Click+=delegate{run();};return b;
 }
 Action<string> navigate;
 internal void OpenLink(string link){
  Activate();
  if(navigate!=null)navigate(link);
 }
 internal void Activate(){
  if(browser!=null){browser.Window(4);return;}
  if(window==null)return;
  if(window.WindowState==WindowState.Minimized)window.WindowState=WindowState.Normal;
  window.Activate();
 }
 internal int[] Processes(){return browser.Processes();}
 public void Dispose(){done=true;if(browser!=null)browser.Dispose();if(window!=null&&!closed.Task.IsCompleted)window.Close();}
 internal async Task Manual(ComputerSettings settings,string initial){
  navigate=input=>{
   try{
    var q=input.Trim();if(q=="")return;
    if(!q.Contains("://")&&q.IndexOf(' ')<0&&q.Contains("."))q="https://"+q;
    if(!q.Contains("://"))q=DesktopTools.SearchUrl(settings,q);
    if(!InformationLink(q))throw new Exception("Use uma página HTTPS pública.");
    if(!browser.Command(3,q))throw new Exception("Navegador indisponível.");
   }catch(Exception e){browser.Window(2,e.Message);}
  };
  await Start(true);
  browser.Window(2,"Pipa  /  Privado     •     Digite uma busca ou um endereço HTTPS");
  if(initial!="")navigate(initial);
  await closed.Task;
 }
 internal string Link(string arg){
  int i;if(!int.TryParse(arg,out i)||i<1||i>destinations.Length)throw new ArgumentException("Link fora da página atual.");
  return destinations[i-1];
 }
 internal async Task<string> Observe(string url){
  if(!InformationLink(url))throw new ArgumentException("Página não permitida.");
  if(browser==null)await Start(false);else Activate();
  var page=parser.DeserializeObject(await Visit(url)) as Dictionary<string,object>;
  if(page==null)throw new Exception("Sem conteúdo legível.");
  var links=((object[])page["links"]).Cast<string>().Select(Destination).ToArray();
  destinations=links.Where(InformationLink).Distinct().Take(10).ToArray();
  PagesRead++;
  var labels=(object[])page["labels"];
  return browser.Source+"\n"+page["text"]+"\nLinks numerados:\n"+string.Join("\n",destinations.Select((u,i)=>(i+1)+" "+new Uri(u).Host+" "+labels[Array.IndexOf(links,u)]));
 }
 internal static bool PublicPage(string raw){
  Uri u;
  if(!Uri.TryCreate(raw,UriKind.Absolute,out u)||u.Scheme!="https"||!u.IsDefaultPort||u.IsLoopback||u.UserInfo.Length>0||u.HostNameType!=UriHostNameType.Dns)return false;
  return u.Host.Contains(".")&&!u.Host.EndsWith(".local")&&!u.Host.EndsWith(".internal");
 }
 internal static string Destination(string url){
  Uri u;
  if(!Uri.TryCreate(url,UriKind.Absolute,out u))return "";
  if((u.Host=="duckduckgo.com"||u.Host=="html.duckduckgo.com"||u.Host=="www.google.com")&&(u.AbsolutePath=="/l/"||u.AbsolutePath=="/url")){
   var m=System.Text.RegularExpressions.Regex.Match(u.Query,@"[?&](?:uddg|url|q)=([^&]+)");
   if(m.Success)return Uri.UnescapeDataString(m.Groups[1].Value);
  }
  if(u.Host=="www.bing.com"&&u.AbsolutePath=="/ck/a"){
   var m=System.Text.RegularExpressions.Regex.Match(u.Query,@"[?&]u=a1([A-Za-z0-9_-]+)");
   if(m.Success){
    string data=m.Groups[1].Value.Replace('-','+').Replace('_','/');
    try{return Encoding.UTF8.GetString(Convert.FromBase64String(data.PadRight((data.Length+3)/4*4,'=')));}catch(FormatException){}
   }
  }
  return url;
 }
 internal static bool InformationLink(string s){
  return PublicPage(s)&&!System.Text.RegularExpressions.Regex.IsMatch(s,@"(?i)(logout|signout|delete|checkout|login|subscribe|download|\.exe|\.zip|\.msi|\.pdf|/auth/|/account/)");
 }
 internal Action<string> Diagnostic {get;set;}
 internal int PagesRead {get; private set;}
 BrowserSurface browser;
 Window window;
 TextBlock status;
 bool done;
 readonly CancellationTokenSource cancel;
 internal Reader(CancellationTokenSource stop){
  cancel=stop;
 }
 void SetupTextWindow(){
  address=new TextBox{Padding=new Thickness(9,6,9,6),FontSize=14,Background=new SolidColorBrush(Color.FromRgb(49,49,52)),Foreground=Brushes.White,CaretBrush=Brushes.White,BorderThickness=new Thickness(0)};
  toolbar=new DockPanel{Margin=new Thickness(10,8,10,4)};
  window=new Window{Width=990,Height=690,MinWidth=540,MinHeight=360,Title="Pipa  /  Navegador privado",Background=new SolidColorBrush(Color.FromRgb(26,26,28)),Foreground=Brushes.WhiteSmoke,WindowStartupLocation=WindowStartupLocation.CenterScreen};
  status=new TextBlock{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(10),TextTrimming=TextTrimming.CharacterEllipsis};
  var grid=new DockPanel{Background=window.Background};
  DockPanel.SetDock(toolbar,Dock.Top);grid.Children.Add(toolbar);
  var button=new Button{Content="Fechar",Padding=new Thickness(15,6,15,6),Margin=new Thickness(10,0,12,6),Background=new SolidColorBrush(Color.FromRgb(47,47,50)),BorderThickness=new Thickness(0),Foreground=Brushes.WhiteSmoke};
  button.Click+=delegate{window.Close();};
  var bar=new DockPanel();DockPanel.SetDock(button,Dock.Right);bar.Children.Add(button);bar.Children.Add(status);
  DockPanel.SetDock(bar,Dock.Top);grid.Children.Add(bar);window.Content=grid;
  window.Closed+=delegate{if(!done)cancel.Cancel();closed.TrySetResult(true);};
 }
 async Task<string> Visit(string url){
  var token=cancel.Token;token.ThrowIfCancellationRequested();
  var completion=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
  browser.Navigation=completion;
  try{
   if(!browser.Command(3,url)||await Task.WhenAny(completion.Task,Task.Delay(18000,token))!=completion.Task||!await completion.Task)throw new Exception("A página não carregou a tempo.");
   await Task.Delay(url.Contains("/search?")?1000:400,token);
   var read=browser.Observe();
   if(await Task.WhenAny(read,Task.Delay(10000,token))!=read)throw new Exception("A página não respondeu.");
   return await read;
  }finally{browser.Navigation=null;}
 }
 async Task Start(bool manual){
  browser=new BrowserSurface();
  browser.Changed=(kind,data)=>{
   switch(kind){
    case 3:browser.Window(2,"Lendo   •   "+new Uri(data).Host);break;
    case 4:if(manual)browser.Window(3,data);break;
    case 5:browser.Window(2,"Privado   •   "+data);break;
    case 6:browser.Window(2,"Página indisponível ou bloqueada");break;
    case 9:closed.TrySetResult(true);if(!done)cancel.Cancel();break;
    case 10:if(manual&&browser.Ready.Task.Status==TaskStatus.RanToCompletion)navigate(data);break;
   }
  };
  browser.Open(manual,Path.Combine(LocalStore.storage,"Web"));
  var ready=browser.Ready.Task;
  if(await Task.WhenAny(ready,Task.Delay(20000,cancel.Token))!=ready||!await ready)throw new Exception("Não foi possível iniciar o WebView2.");
  cancel.Token.ThrowIfCancellationRequested();

 }
 internal async Task<string> Run(string query,ComputerSettings c,Func<string,bool> approve){
  try{
   if(PublicPage(query))return await AutoRead(query,false);
   string url=DesktopTools.SearchUrl(c,query);
   var page=await Lookup(url,approve);
   PagesRead=1;
   var result=new StringBuilder(page.Text.Substring(0,Math.Min(page.Text.Length,2200)));
   foreach(var link in page.Links.Take(2)){
    cancel.Token.ThrowIfCancellationRequested();
    if(c.Permission("browse")==0||c.Permission("browse")==1&&!approve("Ler esta fonte?\n"+link))continue;
    try{
     string source=await ReadLight(link);
     result.Append("\n\n"+source.Split(new[]{"\nLinks numerados:"},StringSplitOptions.None)[0]);
    }catch(Exception error){if(Diagnostic!=null)Diagnostic(error.Message);cancel.Token.ThrowIfCancellationRequested();}
   }
   cancel.Token.ThrowIfCancellationRequested();return result.ToString();
  }catch(Exception){cancel.Token.ThrowIfCancellationRequested();throw;}
  finally{Dispose();}
 }
}
