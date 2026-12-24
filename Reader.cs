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
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

internal sealed partial class Reader : IDisposable {
 readonly TextBox address=new TextBox{Padding=new Thickness(9,6,9,6),FontSize=14,Background=new SolidColorBrush(Color.FromRgb(49,49,52)),Foreground=Brushes.White,CaretBrush=Brushes.White,BorderThickness=new Thickness(0)};
 readonly DockPanel toolbar=new DockPanel{Margin=new Thickness(10,8,10,4)};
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
 internal void Activate(){if(window.WindowState==WindowState.Minimized)window.WindowState=WindowState.Normal;window.Activate();}
 internal int[] Processes(){return browser.CoreWebView2.Environment.GetProcessInfos().Select(p=>p.ProcessId).ToArray();}
 public void Dispose(){done=true;if(!closed.Task.IsCompleted)window.Close();}
 internal async Task Manual(ComputerSettings settings,string initial){
  Action go=()=>{
   try{
    var q=address.Text.Trim();if(q=="")return;
    if(!q.Contains("://")&&q.IndexOf(' ')<0&&q.Contains("."))q="https://"+q;
    if(!q.Contains("://"))q=DesktopTools.SearchUrl(settings,q);
    if(!InformationLink(q))throw new Exception("Use uma página HTTPS pública.");
    browser.CoreWebView2.Navigate(q);
   }catch(Exception e){status.Text=e.Message;}
  };
  Tool("←",()=>{if(browser.CanGoBack)browser.GoBack();});
  Tool("→",()=>{if(browser.CanGoForward)browser.GoForward();});
  Tool("↻",()=>browser.Reload());
  Tool("Ir",go,Dock.Right);
  address.KeyDown+=(o,e)=>{if(e.Key==Key.Enter)go();};
  toolbar.Children.Add(address);toolbar.IsEnabled=false;
  await Start(true);toolbar.IsEnabled=true;
  status.Text="Pipa  /  Privado     •     Digite uma busca ou um endereço HTTPS";
  browser.CoreWebView2.SourceChanged+=(o,e)=>address.Text=browser.Source.AbsoluteUri;
  browser.CoreWebView2.NavigationCompleted+=(o,e)=>status.Text=e.IsSuccess?"Privado   •   "+browser.CoreWebView2.DocumentTitle:"Página indisponível ou bloqueada";
  navigate=link=>{address.Text=link;go();};
  address.Focus();if(initial!=""){address.Text=initial;go();}await closed.Task;
 }
 internal string Link(string arg){
  int i;if(!int.TryParse(arg,out i)||i<1||i>destinations.Length)throw new ArgumentException("Link fora da página atual.");
  return destinations[i-1];
 }
 internal async Task<string> Observe(string url){
  if(!InformationLink(url))throw new ArgumentException("Página não permitida.");
  if(!window.IsVisible)await Start(false);
  if(window.WindowState==WindowState.Minimized)Activate();
  var page=parser.DeserializeObject(await Visit(url)) as Dictionary<string,object>;
  if(page==null)throw new Exception("Sem conteúdo legível.");
  var links=((object[])page["links"]).Cast<string>().Select(Destination).ToArray();
  destinations=links.Where(InformationLink).Distinct().Take(10).ToArray();
  PagesRead++;
  var labels=(object[])page["labels"];
  return browser.Source.AbsoluteUri+"\n"+page["text"]+"\nLinks numerados:\n"+string.Join("\n",destinations.Select((u,i)=>(i+1)+" "+new Uri(u).Host+" "+labels[Array.IndexOf(links,u)]));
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
 WebView2 browser;
 readonly Window window=new Window{Width=990,Height=690,MinWidth=540,MinHeight=360,Title="Pipa  /  Navegador privado",Background=new SolidColorBrush(Color.FromRgb(26,26,28)),Foreground=Brushes.WhiteSmoke,WindowStartupLocation=WindowStartupLocation.CenterScreen};
 readonly TextBlock status=new TextBlock{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(10),TextTrimming=TextTrimming.CharacterEllipsis};
 bool done;
 readonly CancellationTokenSource cancel;
 internal Reader(CancellationTokenSource stop){
  cancel=stop;
  var grid=new DockPanel{Background=window.Background};
  DockPanel.SetDock(toolbar,Dock.Top);grid.Children.Add(toolbar);
  var button=new Button{Content="Fechar",Padding=new Thickness(15,6,15,6),Margin=new Thickness(10,0,12,6),Background=new SolidColorBrush(Color.FromRgb(47,47,50)),BorderThickness=new Thickness(0),Foreground=Brushes.WhiteSmoke};
  button.Click+=delegate{window.Close();};
  var bar=new DockPanel();DockPanel.SetDock(button,Dock.Right);bar.Children.Add(button);bar.Children.Add(status);
  DockPanel.SetDock(bar,Dock.Top);grid.Children.Add(bar);window.Content=grid;
  window.Closed+=delegate{if(!done)cancel.Cancel();if(browser!=null)browser.Dispose();closed.TrySetResult(true);};
 }
 async Task<string> Visit(string url){
  var token=cancel.Token;token.ThrowIfCancellationRequested();
  var completion=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
  EventHandler<CoreWebView2NavigationCompletedEventArgs> completed=(o,e)=>completion.TrySetResult(e.IsSuccess);
  var session=browser.CoreWebView2;
  session.NavigationCompleted+=completed;
  try{
   browser.CoreWebView2.Navigate(url);
   if(await Task.WhenAny(completion.Task,Task.Delay(18000,token))!=completion.Task||!await completion.Task)throw new Exception("A página não carregou a tempo.");
   await Task.Delay(url.Contains("/search?")?1000:400,token);
   var page=await browser.ExecuteScriptAsync(@"(()=>{
    const main=document.querySelector('#b_results,#search,[data-testid=""mainline""]')||document.querySelector('main,article')||document.body;
    let a=document.querySelectorAll('#b_results li.b_algo h2 a,#search a:has(h3),a.result__a,a[data-testid=""result-title-a""]');
    if(!a.length)a=document.querySelectorAll('h2 a,h3 a,article a');
    if(!a.length)a=main.querySelectorAll('a[href]');
    const links=[],labels=[];
    for(const el of a){if(links.length>=18)break;const t=(el.textContent||'').trim();if(!t||typeof el.href!=='string'||el.href.length>1500)continue;links.push(el.href);labels.push(t.slice(0,90));}
    return {text:(main.innerText||'').slice(0,4500),links,labels};
   })()");
   return page;
  }finally{if(!token.IsCancellationRequested)session.NavigationCompleted-=completed;}
 }
 async Task Start(bool manual){
  browser=new WebView2();
  ((DockPanel)window.Content).Children.Add(browser);
  browser.CreationProperties=new CoreWebView2CreationProperties{UserDataFolder=Path.Combine(LocalStore.storage,"Web"),IsInPrivateModeEnabled=true};
  window.Show();status.Text="Iniciando navegador privado…";
   await browser.EnsureCoreWebView2Async();
   cancel.Token.ThrowIfCancellationRequested();
   var core=browser.CoreWebView2;
   core.Settings.AreDevToolsEnabled=false;core.Settings.AreHostObjectsAllowed=false;
   core.Settings.IsWebMessageEnabled=false;core.Settings.IsPasswordAutosaveEnabled=false;
   core.Settings.IsGeneralAutofillEnabled=false;core.Settings.AreDefaultScriptDialogsEnabled=false;
   core.Settings.AreDefaultContextMenusEnabled=false;core.Settings.AreBrowserAcceleratorKeysEnabled=false;
   browser.IsHitTestVisible=manual;browser.Focusable=manual;
   core.IsMuted=true;
   try{core.MemoryUsageTargetLevel=CoreWebView2MemoryUsageTargetLevel.Low;}catch(NotImplementedException){}
   window.StateChanged+=async delegate{
    if(window.WindowState==WindowState.Minimized){
     browser.Visibility=Visibility.Hidden;
     try{await core.TrySuspendAsync();}catch(Exception){}
    }else if(window.IsVisible){
     browser.Visibility=Visibility.Visible;
     if(core.IsSuspended)core.Resume();
    }
   };
   core.Settings.IsStatusBarEnabled=false;
   core.AddWebResourceRequestedFilter("*",CoreWebView2WebResourceContext.All);
   core.WebResourceRequested+=(o,e)=>{
    var kind=e.ResourceContext;
    if(kind==CoreWebView2WebResourceContext.Media||kind==CoreWebView2WebResourceContext.Font||(!manual&&kind==CoreWebView2WebResourceContext.Image)||(e.Request.Method!="GET"&&e.Request.Method!="HEAD")||!PublicPage(e.Request.Uri))
     e.Response=core.Environment.CreateWebResourceResponse(null,403,"Blocked","");
   };
   core.NewWindowRequested+=(o,e)=>e.Handled=true;
   core.PermissionRequested+=(o,e)=>e.State=CoreWebView2PermissionState.Deny;
   core.DownloadStarting+=(o,e)=>e.Cancel=true;
   core.NavigationStarting+=(o,e)=>{if(!InformationLink(e.Uri))e.Cancel=true;else status.Text="Lendo   •   "+new Uri(e.Uri).Host;};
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
