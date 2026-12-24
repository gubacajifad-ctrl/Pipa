using System;
using System.Globalization;
using System.Text.RegularExpressions;

internal static class SpokenTasks {
 static readonly Regex request=new Regex(@"^(?:oi[, ]+)?(?:pipa[, ]+)?(?:por favor[, ]+)?(?:(?:você )?(?:pode|poderia|consegue) |quero que (?:você )?)?(?:me (?:lembrar|lembre|lembra|avise|avisa)|lembre-me|lembra de|(?:crie|cria|criar|adicione|adicionar|coloque|agende|agendar) (?:um |uma )?(?:tarefa|lembrete))\b[\s,:-]*(?:(?:de|para|pra) )?",RegexOptions.IgnoreCase,TimeSpan.FromMilliseconds(100));
 internal static bool IsRequest(string s){return request.IsMatch(s);}
 internal static bool UnclearMinutes(string input){
  // The recognizer may mangle the invocation before the actual request.
  return Regex.IsMatch(input,@"(?i)\b(?:lembre|lembrar|lembra|avise|avisa|tarefa|agende|lembrete)\b.{0,200}\b(?:às?|as|pelas?)\s+(?:\d{1,2}|\p{L}+)(?: horas?)?\s+(?:em (?:beia|meia)|e beia)\b",RegexOptions.None,TimeSpan.FromMilliseconds(100));
 }
 static int Number(string text){
  int n;
  if(int.TryParse(text,out n))return n;
  return Array.IndexOf(new[]{"zero","uma","duas","três","quatro","cinco","seis","sete","oito","nove","dez","onze","doze","treze","quatorze","quinze","dezesseis","dezessete","dezoito","dezenove","vinte","vinte e uma","vinte e duas","vinte e três"},text.Replace("um ","uma "));
 }
 internal static Proposal Parse(string raw,DateTime now){
  var m=request.Match(raw);
  if(!m.Success)return null;
  string s=raw.Substring(m.Length).Trim(' ',',','.','!','?');
  if(s.Length>300||Regex.IsMatch(s,@"(?i)\b(semana|semanal|mensal|segundas?|terças?|quartas?|quintas?|sextas?|sábados?|domingos?|úteis|depois de amanhã|dia \d|todo mês|fim de semana)\b|\d/\d"))return null;
  var daily=Regex.Match(s,@"(?i)\b(todos os dias|todo dia|diariamente)\b");
  if(daily.Success)s=s.Remove(daily.Index,daily.Length);
  var day=Regex.Match(s,@"(?i)\b(amanhã|hoje)\b");
  var date=day.Value.ToLowerInvariant()=="amanhã"?now.Date.AddDays(1):now.Date;
  if(day.Success)s=s.Remove(day.Index,day.Length);
  string time="";
  var relative=Regex.Match(s,@"(?i)\bdaqui a (\d{1,3}|dez|quinze|vinte|uma|duas|cinco) (minutos?|horas?)\b");
  if(relative.Success){
   if(day.Success||daily.Success)return null;
   int amount=Number(relative.Groups[1].Value.ToLowerInvariant());
   if(amount<=0)return null;
   var at=now.AddMinutes(amount*(relative.Groups[2].Value.StartsWith("h",StringComparison.OrdinalIgnoreCase)?60:1));
   date=at.Date;time=at.ToString("HH:mm",CultureInfo.InvariantCulture);s=s.Remove(relative.Index,relative.Length);
  }else{
   var clock=Regex.Match(s,@"(?i)\b(?:às?|as|pelas?)\s+(\d{1,2}|uma|duas|três|quatro|cinco|seis|sete|oito|nove|dez|onze|doze|treze|quatorze|quinze|dezesseis|dezessete|dezoito|dezenove|vinte(?: e (?:uma|duas|três))?)(?:(?:[:h](\d{2}))|h| horas?)?(?: e (meia|quinze|trinta|\d{1,2})(?: minutos?)?)?(?: (?:da|à) (manhã|tarde|noite))?\b");
   if(!clock.Success)return null;
   int hour=Number(clock.Groups[1].Value.ToLowerInvariant());
   string mins=(clock.Groups[2].Value+clock.Groups[3].Value).ToLowerInvariant();
   int minute=mins==""?0:mins=="meia"||mins=="trinta"?30:Number(mins);
   var period=clock.Groups[4].Value.ToLowerInvariant();
   if(hour<0||minute<0||hour>23||minute>59)return null;
   if((period=="tarde"||period=="noite")&&hour<12)hour+=12;
   if(period=="manhã"&&hour==12)hour=0;
   if(!day.Success&&date.AddHours(hour).AddMinutes(minute+1)<=now)date=date.AddDays(1);
   time=hour.ToString("00")+":"+minute.ToString("00");s=s.Remove(clock.Index,clock.Length);
  }
  s=Regex.Replace(s,@"\s+"," ").Trim(' ',',','.','!','?');
  s=Regex.Replace(s,@"(?i)^(?:(?:de|para|pra) )+|(?:,? por favor)$","").Trim();
  if(s.Length<2||s.Length>240||Regex.IsMatch(s,@"(?i)\b(às|amanhã|hoje|daqui|diariamente|todos os dias|horas|meia|a cada)\b|\d:\d"))return null;
  return new Proposal{action="create",title=char.ToUpper(s[0],Agenda.Pt)+s.Substring(1),date=Agenda.Key(date),daily=daily.Success,time=time};
 }
}
