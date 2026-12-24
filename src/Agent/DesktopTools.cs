using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Net.Http;
using System.Web.Script.Serialization;

public class ComputerSettings {
 public string folder="";
 public int engine=0;
 public bool autonomous=false;
 public string visionModel="";
 public List<string> projects=new List<string>();
 public Dictionary<string,int> rules=new Dictionary<string,int>();
 public Dictionary<string,string> programs=new Dictionary<string,string>();
 public int Permission(string id){
  int value;
  return rules.TryGetValue(id,out value)?(value==1||value==2?value:0):1;
 }
}

internal sealed class DesktopTool {
 internal readonly string Id,Label,Example;
 readonly Regex syntax;
 internal readonly Func<ComputerSettings,string,Task<string>> Execute;
 internal DesktopTool(string id,string label,string example,string pattern,Func<ComputerSettings,string,Task<string>> run){
  Id=id;Label=label;Example=example;Execute=run;
  syntax=new Regex(@"^(?:pipa[,\s]+)?(?:por favor[,\s]+)?(?:"+pattern+@")(?:\s+([\s\S]+))?$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(150));
 }
 internal bool Match(string text,out string arg){
  var m=syntax.Match(text.Trim());
  arg=m.Groups[1].Value.Trim();
  return m.Success;
 }
}
internal static class DesktopTools {
 static readonly string[] search={"https://www.google.com/search?q=","https://www.bing.com/search?q=","https://duckduckgo.com/?q="};
 internal static readonly Dictionary<string,string> BuiltIn=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase){
  {"calculadora",Path.Combine(Environment.SystemDirectory,"calc.exe")},
  {"bloco de notas",Path.Combine(Environment.SystemDirectory,"notepad.exe")},
  {"paint",Path.Combine(Environment.SystemDirectory,"mspaint.exe")},
  {"explorador",Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe")}
 };
 internal static readonly List<DesktopTool> All=new List<DesktopTool>{
  new DesktopTool("screen","Analisar a janela com IA","O que aparece na minha tela?",@"(?:o que (?:aparece|tem|está aparecendo|está escrito|está|você vê|você está vendo|você consegue ver)(?: na| na minha| nessa| nesta) (?:tela|janela)|(?:leia|ler|analise|analisar|ver|veja|descreva|descrever|olhe|olhar|me explique|me explique o que há em)(?: para)? (?:a |minha |a minha |esta )?(?:tela|janela))[?.,!]?",null),
  new DesktopTool("mouse","Clicar na janela escolhida","Clique no botão Salvar",@"(?:clique|clica|clicar|aperte|pressione)(?: no| na| em)?(?: botão| link| aba)?",null),
  new DesktopTool("keyboard","Digitar na janela escolhida","Digite bom dia",@"(?:digite|digita|escreva|escrever|digitar)(?: o texto| a frase)?[: ,]*?",null),
  new DesktopTool("browse","Navegar e ler páginas","Pesquise e resuma energia solar",@"(?:pesquise e resuma|pesquise e leia|pesquisa e resume|pesquise e me diga|procure e resuma|busque e resuma|leia e resuma|navegue|abra o site|visite|leia o site|investigue na internet)(?: na internet| sobre| em| por| até)?",null),
  new DesktopTool("summarize","Enviar páginas à IA","Resumo da pesquisa no provedor", @"(?!)",null),
  new DesktopTool("open","Abrir programas","Abra a calculadora",@"/abrir|(?:abra|abre|abrir|inicie)(?: o| a)?",Launch),
  new DesktopTool("search","Pesquisar no navegador da Pipa","Pesquise sobre energia solar",@"/buscar|(?:pesquise|pesquisa|pesquisar|busque|buscar|busca|procure|procura|procurar|faça uma busca|fazer uma pesquisa)(?: na internet| na web| no google| online)?(?: pra mim| para mim)?(?: por| sobre)?",null),
  new DesktopTool("wiki","Consultar a Wikipédia","/wiki raposa",@"/wiki|consulte a wikip[ée]dia(?: sobre)?",Wiki),
  Files("list","Listar arquivos","Liste os arquivos",@"/listar|(?:liste|listar|mostre)(?: os)? arquivos(?: da pasta)?"),
  Files("read","Ler texto na conversa","Leia o arquivo notas.txt",@"/ler|(?:leia|ler|mostre)(?: o)? arquivo"),
  Files("create","Criar arquivo","/criar notas.txt | Texto",@"/criar|(?:crie|criar)(?: um| o)? arquivo"),
  Files("append","Adicionar texto","/anexar notas.txt | Nova linha",@"/anexar|adicione ao arquivo"),
  Files("mkdir","Criar pasta","Crie uma pasta Estudos",@"/pasta|(?:crie|criar)(?: uma| a)? pasta"),
  Files("copy","Copiar arquivo","/copiar notas.txt | Estudos/notas.txt",@"/copiar|copie (?:o )?arquivo"),
  Files("move","Mover ou renomear","/mover notas.txt | ideias.txt",@"/mover|(?:mova|renomeie) (?:o )?arquivo")
 };
 static DesktopTool Files(string id,string label,string example,string pattern){
  return new DesktopTool(id,label,example,pattern,(c,arg)=>Task.Run(()=>WorkspaceFiles.Run(c.folder,id,arg)));
 }
 internal static DesktopTool Resolve(string text,out string arg){
  text=Regex.Replace(text,@"(?i)^(?:(?:oi|olá|pipa|raposa|me diga|me diz|me mostre|por favor|pode|poderia|você pode|você consegue|consegue|quero que(?: você| a pipa)?|eu quero que você|pra mim|me ajuda a|gostaria que você|dá pra|dá para|você poderia|eu queria que você|preciso que você)[\s,.:!]+)+","").Trim();
  text=Regex.Replace(text,@"(?i)[, ]+(?:pra mim|para mim|por favor)[.?!]*$","");
  text=Regex.Replace(text,@"(?i)^(?:dê uma pesquisada|dá uma pesquisada|faz uma pesquisa|faça uma pesquisa|pesquise pra mim|pesquise para mim)\b","pesquise");
  text=Regex.Replace(text,@"(?i)^faça uma (?:busca|pesquisa)","pesquise");
  text=Regex.Replace(text,@"(?i)^pesquisar e resumir","pesquise e resuma");
  text=Regex.Replace(text,@"(?i)^pesquis(?:e|ar|a)(?: na internet)? (.+?) e (?:me dê um resumo|me resuma|resuma|faça um resumo)[.!?]*$","pesquise e resuma $1");
  text=Regex.Replace(text,@"(?i)^(?:procure|procura|busque|pesquise|pesquisa|pesquisar)(?: na internet| na web)?(?: por| sobre)? (.+?) e (?:me diga|me explique|me conte|me fale|me dê um resumo|me faça um resumo)(.*)$","pesquise e resuma $1 $2");
  text=Regex.Replace(text,@"(?i)^abrir o site","abra o site");
  foreach(var tool in All)if(tool.Match(text,out arg)){
   if(tool.Id!="keyboard")arg=arg.TrimEnd('?','!','.');
   if(tool.Id=="create")arg=Regex.Replace(arg,@"(?i)\s+(?:com o texto|contendo|com o conteúdo)\s+"," | ");
   if(tool.Id=="move"||tool.Id=="copy")arg=Regex.Replace(arg,@"(?i)\s+para\s+"," | ");
   return tool;
  }
  if(LitePage.LiveKind(text)!=""){arg=text;return All.First(t=>t.Id=="search");}
  arg="";return null;
 }
 internal static async Task<string> Dispatch(Config c,DesktopTool tool,string arg,Func<string,bool> confirm,Func<Task<string>> interactive=null){
  if(!All.Contains(tool)||c.mode!=2)return "Ação bloqueada. Selecione Agir nas configurações.";
  var settings=c.computer;
  int policy=settings.Permission(tool.Id);
  if(arg.Any(ch=>char.GetUnicodeCategory(ch)==System.Globalization.UnicodeCategory.Format))return "Ação bloqueada: texto com caracteres invisíveis.";
  if(policy==0)return "Ação bloqueada em Computador: "+tool.Label;
  if((arg.Length==0&&tool.Id!="list"&&tool.Id!="screen")||arg.Length>8000)return "Exemplo: "+tool.Example;
  if(tool.Execute==null){
   if(tool.Id=="browse"&&settings.Permission("search")==0)return "Ação bloqueada nas permissões de pesquisa.";
   if(interactive==null)throw new ArgumentException("Ferramenta indisponível.");
   return await interactive();
  }
  string scope;
  if(tool.Id=="open")scope=ProgramPath(settings,arg);
  else if(tool.Id=="wiki")scope="pt.wikipedia.org";
  else{
   if(settings.folder=="")return "Escolha uma pasta de trabalho em Configurações › Computador.";
   scope=settings.folder;
  }
  if(policy==1&&!confirm(tool.Label+"\n\n"+scope+"\n\n"+arg))return "Operação cancelada.";
  try{return await tool.Execute(settings,arg);}
  catch(UnauthorizedAccessException){return "Ação bloqueada pelo Windows. Escolha uma pasta ou aplicativo com acesso permitido.";}
 }
 internal static string ProgramPath(ComputerSettings c,string arg){
  string path;string name=arg.TrimEnd('.','!','?').Trim().ToLowerInvariant();
  if(name=="o explorador de arquivos"||name=="explorador de arquivos")name="explorador";
  if(!BuiltIn.TryGetValue(name,out path)&&!c.programs.TryGetValue(name,out path))
   throw new ArgumentException("Programa não cadastrado. Adicione o aplicativo em Computador.");
  if(!Path.IsPathRooted(path)||path.StartsWith(@"\\")||!path.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)||!File.Exists(path))
   throw new ArgumentException("Aplicativo indisponível. Confira o cadastro.");
  if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new ArgumentException("Selecione o executável original.");
  return path;
 }
 static Task<string> Launch(ComputerSettings c,string arg){
  string path=ProgramPath(c,arg);
  using(Process.Start(new ProcessStartInfo(path){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(path)})){}
  return Task.FromResult("Abertura solicitada: "+Path.GetFileNameWithoutExtension(path));
 }
 internal static string SearchUrl(ComputerSettings c,string q){
  if(q.Length>500||q.Any(char.IsControl))throw new ArgumentException("Use uma busca de até 500 caracteres.");
  return search[c.engine]+Uri.EscapeDataString(q);
 }
 static readonly HttpClient client=new HttpClient(new HttpClientHandler{UseCookies=false,AllowAutoRedirect=false}){Timeout=TimeSpan.FromSeconds(12),MaxResponseContentBufferSize=262144};
 internal static async Task<string> Wiki(ComputerSettings c,string arg){
  if(arg.Length>200)throw new ArgumentException("Use até 200 caracteres para a Wikipédia.");
  using(var request=new HttpRequestMessage(HttpMethod.Get,"https://pt.wikipedia.org/w/api.php?action=opensearch&search="+Uri.EscapeDataString(arg)+"&limit=5&format=json")){
   request.Headers.UserAgent.ParseAdd("PipaDesktop/2.0 (Windows; local search)");
   using(var response=await client.SendAsync(request)){
    response.EnsureSuccessStatusCode();
    var data=(object[])new JavaScriptSerializer().DeserializeObject(await response.Content.ReadAsStringAsync());
    var labels=(object[])data[1];var urls=(object[])data[3];
    var results=new List<string>();
    for(int i=0;i<Math.Min(labels.Length,urls.Length);i++){
     var url=urls[i] as string;
     if(url!=null&&url.StartsWith("https://pt.wikipedia.org/wiki/",StringComparison.Ordinal))results.Add(labels[i]+"\n"+url);
    }
    return results.Count==0?"Sem resultados na Wikipédia.":string.Join("\n\n",results);
   }
  }
 }
}
