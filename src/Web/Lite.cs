using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Runtime.InteropServices;

internal sealed partial class LitePage {
 internal string Url,Text;
 internal List<string> Links=new List<string>(),Labels=new List<string>();
 static readonly HttpClient client=new HttpClient(new HttpClientHandler{UseCookies=false,AllowAutoRedirect=false,AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate}){MaxResponseContentBufferSize=1048576,Timeout=TimeSpan.FromSeconds(9)};
 static bool External(IPAddress address){
  if(address.IsIPv4MappedToIPv6)address=address.MapToIPv4();
  var b=address.GetAddressBytes();
  if(b.Length==16)return (b[0]&224)==32;
  return b[0]!=0&&b[0]!=10&&b[0]!=127&&b[0]<224&&!(b[0]==169&&b[1]==254)&&!(b[0]==172&&b[1]>=16&&b[1]<=31)&&!(b[0]==192&&b[1]==168)&&!(b[0]==100&&b[1]>=64&&b[1]<=127);
 }
 internal static async Task<LitePage> Fetch(string url,CancellationToken token,bool directOnly=false){
  string original=url;bool search=SearchAddress(url);
  if(search)url=SearchEndpoint(url);
  for(int redirect=0;redirect<4;redirect++){
   if(!Reader.InformationLink(url))throw new ArgumentException("Use uma página HTTPS pública.");
   var uri=new Uri(url);
   var ips=await Dns.GetHostAddressesAsync(uri.DnsSafeHost);
   if(ips.Length==0||!ips.All(External))throw new ArgumentException("Endereço de rede indisponível.");
   token.ThrowIfCancellationRequested();
   using(var req=new HttpRequestMessage(HttpMethod.Get,uri)){
    req.Headers.UserAgent.ParseAdd("Pipa/1.0");
    req.Headers.TryAddWithoutValidation("Accept-Encoding","identity");
    req.Headers.AcceptLanguage.ParseAdd("pt-BR,pt;q=0.9,en;q=0.6");
    using(var res=await client.SendAsync(req,token)){
     if((int)res.StatusCode>=300&&(int)res.StatusCode<400&&res.Headers.Location!=null){
      if(directOnly)throw new ArgumentException("Use o endereço final da página.");
      url=new Uri(uri,res.Headers.Location).AbsoluteUri;continue;
     }
     res.EnsureSuccessStatusCode();
     if(res.Content.Headers.ContentType==null||res.Content.Headers.ContentType.MediaType!="text/html")throw new Exception("Esta página não é HTML.");
     string html=await res.Content.ReadAsStringAsync();
     return await Task.Run(()=>Parse(search?new Uri(original):uri,html),token);
    }
   }
  }
  throw new Exception("Redirecionamentos demais.");
 }
 static string Clean(string s){return Regex.Replace(WebUtility.HtmlDecode(s),@"\s+"," ").Trim();}
 public sealed class Document {
  public string Text {get;set;}
  public string[][] Links {get;set;}
 }
 delegate void HtmlSink(IntPtr ptr,int length);
 [DllImport("pipa_core.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
 static extern void pipa_html(string html,int length,int search,HtmlSink sink);
 internal static LitePage Parse(Uri uri,string html){
  bool search=SearchAddress(uri.AbsoluteUri);
  string json=null;
  pipa_html(html,html.Length,search?1:0,(ptr,n)=>{
   var bytes=new byte[n];Marshal.Copy(ptr,bytes,0,n);
   json=System.Text.Encoding.UTF8.GetString(bytes);
  });
  if(string.IsNullOrEmpty(json))throw new InvalidOperationException("Não foi possível ler a página.");
  var doc=new System.Web.Script.Serialization.JavaScriptSerializer{MaxJsonLength=4194304}.Deserialize<Document>(json);
  var page=new LitePage{Url=uri.AbsoluteUri,Text=doc.Text};
  foreach(var a in doc.Links){
   Uri link;
   if(!Uri.TryCreate(uri,a[0],out link))continue;
   if(search){
    page.AddResult(link.AbsoluteUri,a[1],a[2],uri.Host);
    if(page.Links.Count==8)break;
    continue;
   }
   if(!Reader.InformationLink(link.AbsoluteUri))continue;
   string destination=Reader.Destination(link.AbsoluteUri);
   if(!Reader.InformationLink(destination)||page.Links.Contains(destination))continue;
   page.Links.Add(destination);page.Labels.Add(a[1]);
   if(page.Links.Count==20)break;
  }
  return search?page.FinishSearch():page;
 }
 internal string Summary(){
  return Url+"\n"+Text.Substring(0,Math.Min(3800,Text.Length))+"\nLinks numerados:\n"+string.Join("\n",Links.Select((u,i)=>(i+1)+" "+new Uri(u).Host+" "+Labels[i]));
 }
}

internal sealed partial class Reader {
 internal async Task<string> ReadLight(string url){
  var page=await LitePage.Fetch(url,cancel.Token);
  if(page.Text.Length<80)throw new Exception("Página dinâmica ou vazia.");
  destinations=page.Links.ToArray();PagesRead++;
  return page.Summary();
 }
 internal async Task<string> AutoRead(string url,bool search){
  if(!search){
   try{return await ReadLight(url);}
   catch(ArgumentException){throw;}
   catch(Exception){cancel.Token.ThrowIfCancellationRequested();}
  }
  return await Observe(url);
 }
 internal async Task<string> LightWindow(ComputerSettings cfg,string initial=null){
  SetupTextWindow();
  var history=new List<string>();
  int pos=-1;bool loading=false;
  string visual=null;
  var content=new StackPanel{Margin=new Thickness(44,24,44,36),MaxWidth=800};
  var scroll=new ScrollViewer{Content=content,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
  var grid=(DockPanel)window.Content;
  grid.Children.Add(scroll);
  Action<string,bool> visit=null;
  visit=async (raw,remember)=>{
   if(loading||string.IsNullOrWhiteSpace(raw))return;
   loading=true;
   try{
    string url=raw.Trim();
    if(!url.Contains("://")&&url.IndexOf(' ')<0&&url.Contains("."))url="https://"+url;
    if(!url.Contains("://"))url=DesktopTools.SearchUrl(cfg,url);
    address.Text=url;status.Text=LitePage.SearchAddress(url)?"Pesquisando…":"Carregando em modo texto…";
    var page=LitePage.SearchAddress(url)?await Lookup(url,prompt=>MessageBox.Show(window,prompt,"Pipa • Busca",MessageBoxButton.YesNo,MessageBoxImage.Question)==MessageBoxResult.Yes):await LitePage.Fetch(url,cancel.Token);
    if(cancel.IsCancellationRequested||!window.IsVisible)return;
    if(remember){
     history.RemoveRange(pos+1,history.Count-pos-1);history.Add(page.Url);
     if(history.Count>40)history.RemoveAt(0);pos=history.Count-1;
    }
    address.Text=page.Url;content.Children.Clear();scroll.ScrollToTop();
    status.Text="Texto   •   "+new Uri(page.Url).Host+"   •   "+page.Links.Count+" links";
    if(!page.Results)content.Children.Add(new TextBox{Text=page.Text,Foreground=Brushes.WhiteSmoke,Background=Brushes.Transparent,BorderThickness=new Thickness(0),IsReadOnly=true,TextWrapping=TextWrapping.Wrap,FontSize=17,Padding=new Thickness(0,8,0,24)});
    for(int i=0;i<page.Links.Count;i++){
     string link=page.Links[i];
     var b=new Button{Content="↗   "+page.Labels[i],ToolTip=link,Background=Brushes.Transparent,Foreground=Brushes.LightSkyBlue,BorderThickness=new Thickness(0),Padding=new Thickness(4,7,4,7),HorizontalContentAlignment=HorizontalAlignment.Left};
     if(page.Results){
      b.Content=new TextBlock{Text=page.Labels[i],FontSize=18,TextWrapping=TextWrapping.Wrap,FontWeight=FontWeights.SemiBold};
      content.Children.Add(new TextBlock{Text=new Uri(link).Host,Margin=new Thickness(4,18,0,0),FontSize=13,Foreground=Brushes.Silver});
     }
     b.Click+=delegate{visit(link,true);};content.Children.Add(b);
     if(page.Results)content.Children.Add(new TextBlock{Text=page.Snippets[i],Margin=new Thickness(4,0,0,8),TextWrapping=TextWrapping.Wrap,FontSize=15,LineHeight=22});
    }
    if(page.Text.Length<80)status.Text="Pouco conteúdo. Tente o modo Visual.";
   }catch(Exception){status.Text="Não foi possível ler esta página. Use Visual ou tente outro buscador.";content.Children.Clear();content.Children.Add(new TextBlock{Text=status.Text,TextWrapping=TextWrapping.Wrap,FontSize=17});}
   finally{loading=false;}
  };
  Tool("←",()=>{if(!loading&&pos>0)visit(history[--pos],false);});
  Tool("→",()=>{if(!loading&&pos+1<history.Count)visit(history[++pos],false);});
  Tool("↻",()=>visit(address.Text,false));
  Tool("Visual",()=>{visual=address.Text;window.Close();},Dock.Right);
  Tool("Ir",()=>visit(address.Text,true),Dock.Right);
  toolbar.Children.Add(address);address.KeyDown+=(o,e)=>{if(e.Key==Key.Enter)visit(address.Text,true);};
  status.Text="Texto   •   Endereço HTTPS ou pesquisa";
  var fox=new Canvas{Width=192,Height=132};
  Art.Draw(fox,6,4,false);
  content.Children.Add(new Viewbox{Width=86,Height=60,Child=fox,Margin=new Thickness(0,66,0,12)});
  content.Children.Add(new TextBlock{Text="Navegue com a Pipa",FontSize=28,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,0,0,18)});
  var field=new TextBox{MaxWidth=580,Background=new SolidColorBrush(Color.FromRgb(44,44,48)),BorderBrush=Brushes.DimGray,Foreground=Brushes.White,CaretBrush=Brushes.White,FontSize=17,Padding=new Thickness(15,12,15,12),ToolTip="Digite um endereço ou uma busca e pressione Enter",Margin=new Thickness(0,0,0,18)};
  field.TextChanged+=delegate{address.Text=field.Text;};
  field.KeyDown+=(o,e)=>{if(e.Key==Key.Enter)visit(field.Text,true);};
  content.Children.Add(field);
  content.Children.Add(new TextBlock{Text="Leitura sem imagens, vídeos ou scripts. Para ver a página completa, escolha Visual.",FontSize=14,TextAlignment=TextAlignment.Center,TextWrapping=TextWrapping.Wrap,Foreground=Brushes.LightGray});
  navigate=link=>visit(link,true);
  window.Show();field.Focus();
  if(!string.IsNullOrWhiteSpace(initial))navigate(initial);
  await closed.Task;return visual;
 }
}
