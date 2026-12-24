using System;
using System.Linq;
using System.Globalization;

internal static class ActivityLog {
 internal const int Capacity=32;
 // Only labels and outcomes. Never pass arguments, page content, paths or tool output.
 internal static void Add(Config config,string label,string outcome){
  var line=DateTime.Now.ToString("dd/MM HH:mm")+"    "+label+" · "+outcome;
  config.activity=new[]{line}.Concat(config.activity).Take(Capacity).ToList();
 }
 internal static void Validate(string from,string to){
  if(from==""&&to=="")return;
  DateTime a,b;
  if(!Parse(from,out a)||!Parse(to,out b)||a==b)
   throw new ArgumentException("Use dois horários diferentes em HH:mm ou deixe os dois vazios.");
 }
 static bool Parse(string value,out DateTime result){
  return DateTime.TryParseExact(value,"HH:mm",CultureInfo.InvariantCulture,DateTimeStyles.None,out result);
 }
 internal static bool Quiet(Config config,DateTime now){
  if(config.quiet)return true;
  DateTime a,b;
  if(!Parse(config.silenceStart,out a)||!Parse(config.silenceEnd,out b))return false;
  var t=now.TimeOfDay;
  return a<b?t>=a.TimeOfDay&&t<b.TimeOfDay:t>=a.TimeOfDay||t<b.TimeOfDay;
 }
}
