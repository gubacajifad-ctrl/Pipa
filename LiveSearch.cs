using System;
using System.Linq;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Globalization;

internal sealed partial class LitePage {
 internal static string LiveKind(string text){
  if(text.Length>360)return "";
  string s=Recall.Fold(text);
  if(Regex.IsMatch(s,@"^(como (voce |vc )?(esta|vai)|tudo bem) (hoje|agora)[?!. ]*$"))return "";
  if(Regex.IsMatch(s,@"\b(clima|temperatura|previsao do tempo|vai chover|quantos graus|como (esta|ta) o tempo)\b")&&!Regex.IsMatch(s,@"\b(cpu|gpu|processador|corporal|forno|agua|ebulicao|define|significa|ideal)\b|^o que e "))return "weather";
  if(Regex.IsMatch(s,@"\b(dolar|euro|bitcoin)\b")&&Regex.IsMatch(s,@"cotacao|quanto|hoje|agora|valor|preco"))return "quote";

  return "";
 }
 static readonly HttpClient dataClient=new HttpClient(new HttpClientHandler{UseCookies=false,AllowAutoRedirect=false}){MaxResponseContentBufferSize=262144};
 static async Task<dynamic> JsonPage(string url,CancellationToken token){
  using(var request=new HttpRequestMessage(HttpMethod.Get,url)){
  request.Headers.TryAddWithoutValidation("Accept-Encoding","identity");
  using(var response=await dataClient.SendAsync(request,token)){
   response.EnsureSuccessStatusCode();
   return new JavaScriptSerializer().DeserializeObject(await response.Content.ReadAsStringAsync());
  }
  }
 }
 internal static async Task<string> LiveAnswer(string query,string kind,CancellationToken token){
  string s=Recall.Fold(query);
  if(kind=="quote"){
   string ticker=s.Contains("bitcoin")?"BTC":s.Contains("euro")?"EUR":"USD";
   string url="https://economia.awesomeapi.com.br/json/last/"+ticker+"-BRL";
   dynamic result=await JsonPage(url,token);
   dynamic row=result[ticker+"BRL"];
   decimal rate=decimal.Parse((string)row["bid"],CultureInfo.InvariantCulture);
   return ticker+" em reais · compra: R$ "+rate.ToString("N4",Agenda.Pt)+"\nRegistro da fonte: "+row["create_date"]+"\n"+url;
  }
  s=s.TrimEnd('?','!','.',' ').Replace("previsao do tempo","previsao").Replace("temperatura de hoje","temperatura");
  var match=Regex.Match(s,@"\b(?:em|no|na|para|pra|de|do|da)\s+(?:o |a )?([^?!.]+)$");
  string city=match.Success?match.Groups[1].Value:"";
  city=Regex.Replace(city,@"\b(?:agora|hoje|amanha|neste momento|por favor|de manha|a tarde|a noite)\b.*","").Trim(' ',',','?');
  if(Regex.IsMatch(s,@"\bsjp[ ,/-]+ma\b"))city="sao joao dos patos ma";
  if(city.Length<2||city=="aqui"||city=="minha cidade")return "Para qual cidade? Pergunte, por exemplo, “Como está o clima em São Luís, MA?”";
  string[] states="ac al ap am ba ce df es go ma mt ms mg pa pb pr pe pi rj rn rs ro rr sc sp se to".Split(' ');
  string[] names="acre|alagoas|amapa|amazonas|bahia|ceara|distrito federal|espirito santo|goias|maranhao|mato grosso|mato grosso do sul|minas gerais|para|paraiba|parana|pernambuco|piaui|rio de janeiro|rio grande do norte|rio grande do sul|rondonia|roraima|santa catarina|sao paulo|sergipe|tocantins".Split('|');
  int state=Array.IndexOf(states,Regex.Split(city,@"[\s,/-]+").Last());
  if(city.EndsWith(", maranhao")){state=9;city=city.Replace(", maranhao"," ma");}
  if(state>=0)city=city.Substring(0,city.Length-2).TrimEnd(' ',',','/','-');
  dynamic places=await JsonPage("https://geocoding-api.open-meteo.com/v1/search?name="+Uri.EscapeDataString(city)+"&count=20&language=pt",token);
  dynamic place=null;
  if(places.ContainsKey("results"))foreach(dynamic p in places["results"]){
   if(Recall.Fold((string)p["name"])!=city)continue;
   if(state>=0&&(!p.ContainsKey("admin1")||Recall.Fold((string)p["admin1"])!=names[state]))continue;
   place=p;break;
  }
  if(place==null)return "Não localizei essa cidade. Tente o nome completo e a sigla do estado.";
  string label=place["name"]+(place.ContainsKey("admin1")?", "+place["admin1"]:"");
  string endpoint=string.Format(CultureInfo.InvariantCulture,"https://api.open-meteo.com/v1/forecast?latitude={0}&longitude={1}&current=temperature_2m&daily=temperature_2m_max,temperature_2m_min,precipitation_probability_max&forecast_days=2&timezone=auto",place["latitude"],place["longitude"]);
  dynamic weather=await JsonPage(endpoint,token);
  int i=s.Contains("amanha")?1:0;
  dynamic d=weather["daily"],c=weather["current"];
  string current=i==0&&c["temperature_2m"]!=null?string.Format(Agenda.Pt,"{0} °C às {1} (hora local). ",c["temperature_2m"],((string)c["time"]).Substring(11,5)):"";
  return string.Format(Agenda.Pt,"{0} · {1:dd/MM/yyyy}\n{2}Mínima de {3} °C e máxima de {4} °C. {5}\nOpen-Meteo · https://open-meteo.com/",label,DateTime.Parse((string)d["time"][i]),current,d["temperature_2m_min"][i],d["temperature_2m_max"][i],d["precipitation_probability_max"][i]==null?"":"Chance de chuva: "+d["precipitation_probability_max"][i]+"%.");
 }
}
