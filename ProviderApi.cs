using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Markup;
using System.Windows.Threading;
using System.Xml;

internal static class ProviderApi {
 internal const string Nvidia="https://integrate.api.nvidia.com/v1";
 internal static readonly string[] servers={"https://api.openai.com/v1","http://localhost:11434/v1","","https://api.deepseek.com","https://openrouter.ai/api/v1","https://generativelanguage.googleapis.com/v1beta/openai","https://api.anthropic.com/v1","https://api.groq.com/openai/v1","https://api.mistral.ai/v1","https://api.x.ai/v1","https://api.together.xyz/v1","https://api.cerebras.ai/v1","https://api.fireworks.ai/inference/v1",Nvidia};
 internal static readonly HttpClient http=new HttpClient(new HttpClientHandler{UseCookies=false,AllowAutoRedirect=false,AutomaticDecompression=System.Net.DecompressionMethods.GZip|System.Net.DecompressionMethods.Deflate}){MaxResponseContentBufferSize=16777216};
 internal static string ChatBase(string input){
  input=input.Trim();
  if(input.Length>0&&!input.Contains("://"))input="https://"+input;
  string url=Base(input);
  foreach(string end in new[]{"/chat/completions","/models","/responses","/messages"})
   if(url.EndsWith(end,StringComparison.OrdinalIgnoreCase))url=url.Substring(0,url.Length-end.Length);
  var uri=new Uri(url);
  if(uri.Host=="integrate.api.nvidia.com"&&uri.IsDefaultPort&&(uri.AbsolutePath=="/"||uri.AbsolutePath=="/v1"))return Nvidia;
  if(uri.AbsolutePath=="/")foreach(string known in servers)if(known!=""&&new Uri(known).Authority==uri.Authority&&new Uri(known).Scheme==uri.Scheme)return known;
  return url;
 }
 internal static string CleanKey(string key){
  key=key.Trim();
  if(key.Length>8192||key.Any(char.IsControl))throw new ArgumentException("Chave inválida. Cole apenas a chave.");
  return key.StartsWith("Bearer ",StringComparison.OrdinalIgnoreCase)?key.Substring(7).Trim():key;
 }
 internal static void Authorize(HttpRequestMessage req,string key,int auth){
  if(key=="")return;
  if(key.StartsWith("nvapi-",StringComparison.OrdinalIgnoreCase)&&req.RequestUri.Host!="integrate.api.nvidia.com")throw new ArgumentException("Esta chave requer o servidor NVIDIA NIM.");
  if(req.RequestUri.Host=="api.anthropic.com"){
   req.Headers.Add("anthropic-version","2023-06-01");if(auth==0)auth=2;
  }
  if(auth<=1)req.Headers.Authorization=new AuthenticationHeaderValue("Bearer",key);
  else req.Headers.Add(new[]{"","","x-api-key","api-key","x-goog-api-key"}[auth],key);
 }
 internal static string Route(string input){
  string route=input.Trim();
  if(route.Split('/').Any(x=>x=="."||x==".."))throw new ArgumentException("Rota inválida.");
  if(route==""||System.Text.RegularExpressions.Regex.IsMatch(route,@"^/[a-zA-Z0-9_.-]+(/[a-zA-Z0-9_.-]+)*/?$"))return route;
  throw new Exception("Informe um caminho no mesmo servidor, como /v1/models.");
 }
 internal static string Base(string s){
  Uri u;
  if(!Uri.TryCreate(s.Trim(),UriKind.Absolute,out u)||(!u.IsLoopback&&u.Scheme!="https")||(u.Scheme!="https"&&u.Scheme!="http")||u.UserInfo!=""||u.Query!=""||u.Fragment!="")
   throw new Exception("Use HTTPS ou http://localhost com a rota base da API.");
  return u.AbsoluteUri.TrimEnd('/');
 }
 internal static List<string> ParseModels(string body){
  object value=new JavaScriptSerializer{MaxJsonLength=16777216}.DeserializeObject(body);
  var root=value as Dictionary<string,object>;
  if(root!=null&&!root.TryGetValue("data",out value))root.TryGetValue("models",out value);
  var list=value as System.Collections.IList;
  if(list==null)throw new Exception("Resposta sem lista de modelos. Confira a URL base.");
  var ids=new SortedSet<string>(StringComparer.Ordinal);
  foreach(var item in list){
   object id=item;
   var entry=item as Dictionary<string,object>;
   if(entry!=null&&!entry.TryGetValue("id",out id))entry.TryGetValue("name",out id);
   if(!string.IsNullOrWhiteSpace(id as string))ids.Add(((string)id).Trim());
  }
  return ids.ToList();
 }
 internal static async Task<Tuple<string,List<string>>> Discover(string url,string key,int auth=0,string route=""){
  string next=url.EndsWith("/v1",StringComparison.OrdinalIgnoreCase)?url.Substring(0,url.Length-3):url+"/v1";
  foreach(string path in route==""&&url!=Nvidia?new[]{url,next}:new[]{url}){
   string target=route==""?path+"/models":new Uri(new Uri(path),Route(route)).AbsoluteUri;
   using(var req=new HttpRequestMessage(HttpMethod.Get,target)){
    if(target!=Nvidia+"/models")Authorize(req,key,auth);
    req.Headers.UserAgent.ParseAdd("PipaDesktop/2.0");
    req.Headers.Accept.ParseAdd("application/json");
    using(var timeout=new System.Threading.CancellationTokenSource(TimeSpan.FromSeconds(20)))
    using(var response=await http.SendAsync(req,timeout.Token)){
     int code=(int)response.StatusCode;
     if(code==401||code==403)throw new Exception("HTTP "+code+" • Verifique a chave e as permissões para listar modelos.");
     var body=await response.Content.ReadAsStringAsync();
     if(route==""&&url!=Nvidia&&path==url&&(code==404||code==405||(code==200&&body.TrimStart().StartsWith("<"))))continue;
     if(!response.IsSuccessStatusCode)throw new Exception("HTTP "+code+" em "+target);
     if(body.TrimStart().StartsWith("<"))throw new Exception("O endereço abriu um site. Use a URL da API.");
     return Tuple.Create(path,ParseModels(body));
    }
   }
  }
  throw new Exception("Confira a URL base do provedor.");
 }
 internal static async Task<dynamic> Post(string url,string key,HttpContent content,int auth=0,System.Threading.CancellationToken token=default(System.Threading.CancellationToken)){
  using(var req=new HttpRequestMessage(HttpMethod.Post,url)){
   req.Content=content;
   Authorize(req,key,auth);
   using(var res=await http.SendAsync(req,token)){
    int status=(int)res.StatusCode;
    if(status==429||status==502||status==503||status==504)throw new ModelUnavailable(status);
    if(!res.IsSuccessStatusCode)throw new Exception("Erro HTTP "+(int)res.StatusCode+". Confira endereço, chave e modelo.");
    return new JavaScriptSerializer{MaxJsonLength=16777216}.DeserializeObject(await res.Content.ReadAsStringAsync());
   }
  }
 }
}

