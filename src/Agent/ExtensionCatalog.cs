using System;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using Map=System.Collections.Generic.Dictionary<string,object>;

internal sealed class ExtensionCatalog {
 string version="2025-06-18";
 static readonly HttpClient client=new HttpClient(new HttpClientHandler{UseCookies=false,AllowAutoRedirect=false});
 readonly JavaScriptSerializer codec=new JavaScriptSerializer{RecursionLimit=35,MaxJsonLength=1048576};
 string session;
 readonly string url;
 int sequence;
 internal ExtensionCatalog(string endpoint){url=ProviderApi.Base(endpoint);}
 Map Decode(string body,int id){
  var data=codec.DeserializeObject(body) as Map;
  if(data==null||!data.ContainsKey("id")||!object.Equals(data["id"],id))return null;
  if(!data.ContainsKey("result")||!(data["result"] is Map))throw new Exception("O servidor MCP recusou a solicitação.");
  return (Map)data["result"];
 }
 async Task<Map> Request(string method,object parameters,CancellationToken cancel,bool notify=false){
  bool init=method=="initialize";
  var payload=new Map{{"jsonrpc","2.0"},{"method",method},{"params",parameters}};
  int id=notify?0:++sequence;
  if(!notify)payload["id"]=id;
  using(var timeout=CancellationTokenSource.CreateLinkedTokenSource(cancel))
  using(var req=new HttpRequestMessage(HttpMethod.Post,url)){
   timeout.CancelAfter(TimeSpan.FromSeconds(25));
   req.Content=new StringContent(codec.Serialize(payload),Encoding.UTF8,"application/json");
   req.Headers.Accept.ParseAdd("application/json, text/event-stream");
   if(!init)req.Headers.Add("MCP-Protocol-Version",version);
   if(session!=null)req.Headers.Add("Mcp-Session-Id",session);
   using(var res=await client.SendAsync(req,HttpCompletionOption.ResponseHeadersRead,timeout.Token)){
    res.EnsureSuccessStatusCode();
    IEnumerable<string> ids;
    if(init&&res.Headers.TryGetValues("Mcp-Session-Id",out ids))session=ids.FirstOrDefault();
    if(notify)return null;
    string mime=res.Content.Headers.ContentType==null?"":res.Content.Headers.ContentType.MediaType;
    if(mime!="application/json"&&mime!="text/event-stream")throw new Exception("O endereço não respondeu como MCP.");
    using(var stream=await res.Content.ReadAsStreamAsync())
    using(var abort=timeout.Token.Register(()=>stream.Dispose()))
    using(var buffer=new System.IO.MemoryStream()){
     byte[] chunk=new byte[8192];int count,total=0;bool empty=true;
     while((count=await stream.ReadAsync(chunk,0,chunk.Length,timeout.Token))>0){
      total+=count;if(total>1048576)throw new Exception("Resposta MCP maior que 1 MB.");
      if(mime=="application/json"){buffer.Write(chunk,0,count);continue;}
      for(int i=0;i<count;i++){
       byte b=chunk[i];if(b==13)continue;
       if(b==10&&empty){
        string raw=Encoding.UTF8.GetString(buffer.ToArray());buffer.SetLength(0);
        string body=string.Join("\n",raw.Split('\n').Where(x=>x.StartsWith("data:")).Select(x=>x.Substring(5).TrimStart()));
        if(body!=""){var result=Decode(body,id);if(result!=null)return result;}
       }else{buffer.WriteByte(b);empty=b==10;}
      }
     }
     if(mime=="application/json"){var result=Decode(Encoding.UTF8.GetString(buffer.ToArray()),id);if(result!=null)return result;}
     throw new Exception("Resposta MCP incompleta ou com identificador incorreto.");
    }
   }
  }
 }
 async Task Close(){
  if(session==null)return;
  try{
   using(var req=new HttpRequestMessage(HttpMethod.Delete,url))
   using(var timeout=new CancellationTokenSource(2500)){
    req.Headers.Add("Mcp-Session-Id",session);req.Headers.Add("MCP-Protocol-Version",version);
    using(await client.SendAsync(req,HttpCompletionOption.ResponseHeadersRead,timeout.Token)){}
   }
  }catch(Exception){}finally{session=null;}
 }
 async Task<T> WithSession<T>(Task<T> operation){
  T result=default(T);
  System.Runtime.ExceptionServices.ExceptionDispatchInfo error=null;
  try{result=await operation;}catch(Exception ex){error=System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(ex);}
  await Close();
  if(error!=null)error.Throw();
  return result;
 }
 internal Task<List<Addon>> Discover(CancellationToken token){
  return WithSession(ListTools(token));
 }
 async Task<List<Addon>> ListTools(CancellationToken token){
  var info=await Request("initialize",new {protocolVersion=version,capabilities=new Map(),clientInfo=new {name="Pipa",version="3.0"}},token);
  version=info["protocolVersion"] as string;
  if(!new[]{"2025-03-26","2025-06-18","2025-11-25"}.Contains(version))throw new Exception("Versão MCP incompatível.");
  await Request("notifications/initialized",new Map(),token,true);
  var list=new List<Addon>();var page=new Map();
  for(int n=0;n<5;n++){
   var catalog=await Request("tools/list",page,token);
   foreach(var t in ((object[])catalog["tools"]).OfType<Map>()){
    var name=t["name"] as string;
    if(string.IsNullOrEmpty(name)||name.Length>128||name.Any(char.IsControl)||!(t["inputSchema"] is Map))continue;
    var schema=codec.Serialize(t["inputSchema"]);
    var description=t.ContainsKey("description")?t["description"] as string:"";
    list.Add(new Addon{name=name,endpoint=url,schema=schema,description=description??""});
    if(list.Count==100)return list;
   }
   if(!catalog.ContainsKey("nextCursor")||string.IsNullOrEmpty(catalog["nextCursor"] as string))break;
   page["cursor"]=catalog["nextCursor"];
  }
  return list;
 }
 internal async Task<string[]> Names(){return (await Discover(CancellationToken.None)).Select(x=>x.name).ToArray();}
 internal Task<string> Call(Addon tool,Map arguments,CancellationToken cancel){
  return WithSession(CallOnce(tool,arguments,cancel));
 }
 async Task<string> CallOnce(Addon tool,Map arguments,CancellationToken cancel){
  var current=(await ListTools(cancel)).SingleOrDefault(x=>x.name==tool.name);
  if(tool.endpoint!=url||current==null||current.schema!=tool.schema||current.description!=tool.description)
   throw new Exception("A ferramenta mudou. Confira e reinstale antes de usar.");
  var result=await Request("tools/call",new {name=tool.name,arguments},cancel);
  if(result.ContainsKey("isError")&&true.Equals(result["isError"]))throw new Exception("A ferramenta retornou um erro. Confira os argumentos.");
  if(result.ContainsKey("structuredContent"))return Addon.Clip(codec.Serialize(result["structuredContent"]),8000);
  if(!result.ContainsKey("content"))throw new Exception("Resposta sem conteúdo.");
  var text=string.Join("\n",((object[])result["content"]).OfType<Map>().Where(c=>c.ContainsKey("text")&&c["text"] is string).Select(c=>(string)c["text"]));
  return text.Length>0?Addon.Clip(text,8000):"Chamada concluída sem conteúdo textual.";
 }
}
