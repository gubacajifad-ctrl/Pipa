using System;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;
using System.Threading;
using System.Threading.Tasks;

internal static class ProviderApi {
 internal const string Nvidia="https://integrate.api.nvidia.com/v1";
 internal static readonly string[] servers={"https://api.openai.com/v1","http://localhost:11434/v1","","https://api.deepseek.com","https://openrouter.ai/api/v1","https://generativelanguage.googleapis.com/v1beta/openai","https://api.anthropic.com/v1","https://api.groq.com/openai/v1","https://api.mistral.ai/v1","https://api.x.ai/v1","https://api.together.xyz/v1","https://api.cerebras.ai/v1","https://api.fireworks.ai/inference/v1",Nvidia};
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
 delegate int Stop();
 delegate void Sink(IntPtr ptr,int count);
 [DllImport("pipa_core.dll")]
 static extern int pipa_request(byte[] info,int size,byte[] body,int length,Stop stop,Sink sink);
 static async Task<Tuple<int,string>> Send(string target,string key,int auth,HttpContent content,CancellationToken cancel,bool fast=false){
  var uri=new Uri(Base(target));
  using(content)
  using(var timeout=CancellationTokenSource.CreateLinkedTokenSource(cancel)){
   timeout.CancelAfter(TimeSpan.FromSeconds(content==null?20:100));
   var token=timeout.Token;
   var body=content==null?null:await content.ReadAsByteArrayAsync();
   var info=Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(new {
    host=uri.IdnHost,port=uri.Port,path=uri.AbsolutePath,secure=uri.Scheme=="https",
    key=key??"",auth,fast,mime=content==null?"":content.Headers.ContentType.ToString()
   }));
   var task=Task.Run(()=>{
    try{
     string result="";
     int code=pipa_request(info,info.Length,body,body==null?0:body.Length,()=>token.IsCancellationRequested?1:0,(ptr,n)=>{
      var bytes=new byte[n];if(n>0)Marshal.Copy(ptr,bytes,0,n);
      result=Encoding.UTF8.GetString(bytes).TrimStart('\ufeff');
     });
     return Tuple.Create(code,result);
    }finally{Array.Clear(info,0,info.Length);if(body!=null)Array.Clear(body,0,body.Length);}
   });
   var stopped=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
   using(token.Register(()=>stopped.TrySetResult(true))){
    await Task.WhenAny(task,stopped.Task);
    token.ThrowIfCancellationRequested();
   }
   var reply=await task;
   if(reply.Item1==-3)throw new ArgumentException("Esta chave requer o servidor NVIDIA NIM.");
   if(reply.Item1==-5)throw new Exception("Resposta do provedor maior que 16 MB.");
   if(reply.Item1<=0)throw new HttpRequestException("Falha de conexão com o provedor. Verifique o endereço e a rede.");
   return reply;
  }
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
 [DllImport("pipa_core.dll")]
 static extern int pipa_models(byte[] body,int len,Sink emit);
 internal static List<string> ParseModels(string body){
  var ids=new List<string>();
  var json=Encoding.UTF8.GetBytes(body);
  if(pipa_models(json,json.Length,(ptr,n)=>{
   var data=new byte[n];Marshal.Copy(ptr,data,0,n);
   ids.Add(Encoding.UTF8.GetString(data));
  })==0)throw new Exception("Resposta sem lista de modelos. Confira a URL base.");
  return ids;
 }
 internal static async Task<Tuple<string,List<string>>> Discover(string url,string key,int auth=0,string route=""){
  string next=url.EndsWith("/v1",StringComparison.OrdinalIgnoreCase)?url.Substring(0,url.Length-3):url+"/v1";
  foreach(string path in route==""&&url!=Nvidia?new[]{url,next}:new[]{url}){
   string target=route==""?path+"/models":new Uri(new Uri(path),Route(route)).AbsoluteUri;
   var response=await Send(target,target==Nvidia+"/models"?"":key,auth,null,CancellationToken.None);
   int code=response.Item1;
   string body=response.Item2;
   if(code==401||code==403)throw new Exception("HTTP "+code+" • Verifique a chave e as permissões para listar modelos.");
   if(route==""&&url!=Nvidia&&path==url&&(code==404||code==405||(code==200&&body.TrimStart().StartsWith("<"))))continue;
   if(code<200||code>=300)throw new Exception("HTTP "+code+" em "+target);
   if(body.TrimStart().StartsWith("<"))throw new Exception("O endereço abriu um site. Use a URL da API.");
   return Tuple.Create(path,ParseModels(body));
  }
  throw new Exception("Confira a URL base do provedor.");
 }
 internal static async Task<dynamic> Post(string url,string key,HttpContent content,int auth=0,CancellationToken token=default(CancellationToken),bool fast=false){
  var response=await Send(url,key,auth,content,token,fast);
  int status=response.Item1;
  if(status==429||status==502||status==503||status==504)throw new ModelUnavailable(status);
  if(status<200||status>=300)throw new Exception("Erro HTTP "+status+". Confira endereço, chave e modelo.");
  return new JavaScriptSerializer{MaxJsonLength=16777216}.DeserializeObject(response.Item2);
 }
}
