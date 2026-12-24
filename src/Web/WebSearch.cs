using System;
using System.Linq;
using System.Net;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
using HtmlAgilityPack;

internal sealed partial class LitePage {
 internal bool Results;
 internal List<string> Snippets=new List<string>();
 internal static bool SearchAddress(string url){
  Uri u;
  return Uri.TryCreate(url,UriKind.Absolute,out u)&&
   ((u.Host=="www.google.com"||u.Host=="www.bing.com")&&u.AbsolutePath=="/search"||u.Host=="duckduckgo.com"&&u.AbsolutePath=="/")&&u.Query.StartsWith("?q=");
 }
 internal static string SearchEndpoint(string url){
  return url.Replace("https://duckduckgo.com/?q=","https://html.duckduckgo.com/html/?q=");
 }
 static bool Source(string link,string host){
  if(!Reader.InformationLink(link))return false;
  string domain=new Uri(link).Host;
  return domain!=host&&!domain.EndsWith(".google.com")&&!domain.EndsWith(".bing.com")&&!domain.EndsWith(".duckduckgo.com")&&domain!="duckduckgo.com";
 }
 internal void AddResult(string url,string label,string description,string host){
  if(Links.Count>=8||string.IsNullOrWhiteSpace(label)||url==null||url.Length>1800)return;
  var link=Reader.Destination(url);
  if(!Source(link,host)||Links.Contains(link))return;
  Links.Add(link);
  Labels.Add(Addon.Clip(Clean(label),125));Snippets.Add(Addon.Clip(Clean(description??""),300));
 }
 internal LitePage FinishSearch(){
  if(Links.Count==0)throw new InvalidOperationException("O buscador não retornou resultados legíveis. Tente outro buscador ou o modo Visual.");
  Results=true;
  Text=string.Join("\n\n",Links.Select((url,i)=>(i+1)+". "+Labels[i]+"\n"+url+(Snippets[i]==""?"":"\n"+Snippets[i])));
  return this;
 }
 internal static LitePage ParseSearch(Uri uri,HtmlDocument doc){
  var page=new LitePage{Url=uri.AbsoluteUri};
  foreach(var a in doc.DocumentNode.Descendants("a")){
   var heading=a.Descendants("h3").FirstOrDefault();
   if(!a.HasClass("result__a")&&a.ParentNode.Name!="h2"&&heading==null)continue;
   Uri dest;
   if(!Uri.TryCreate(uri,WebUtility.HtmlDecode(a.GetAttributeValue("href","")),out dest))continue;
   var row=a.Ancestors().FirstOrDefault(x=>x.HasClass("b_algo")||x.HasClass("result")||x.HasClass("g"));
   var snippet=row==null?null:row.Descendants().FirstOrDefault(x=>x.Name=="p"||x.HasClass("result__snippet")||x.HasClass("VwiC3b"));
   page.AddResult(dest.AbsoluteUri,(heading??a).InnerText,snippet==null?"":snippet.InnerText,uri.Host);
   if(page.Links.Count==8)break;
  }
  return page.FinishSearch();
 }
}
internal sealed partial class Reader {
 internal Task<LitePage> Lookup(string url,Func<string,bool> approve){return LookupText(url,approve,cancel.Token);}
 internal static async Task<LitePage> LookupText(string url,Func<string,bool> approve,System.Threading.CancellationToken token){
  try{return await LitePage.Fetch(url,token);}
  catch(Exception){
   token.ThrowIfCancellationRequested();
   if(url.StartsWith("https://www.bing.com/search?")||approve==null||!approve("O buscador não devolveu resultados legíveis. Pesquisar no Bing?\n"+Uri.UnescapeDataString(new Uri(url).Query.Substring(3))))throw;
  }
  return await LitePage.Fetch("https://www.bing.com/search"+new Uri(url).Query,token);
 }
 internal async Task<string> SearchOnly(string url,Func<string,bool> approve){
  var p=await Lookup(url,approve);
  PagesRead++;destinations=p.Links.ToArray();
  return p.Text;
 }
}
