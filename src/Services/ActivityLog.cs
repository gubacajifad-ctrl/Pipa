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
 [System.Runtime.InteropServices.DllImport("pipa_core.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode,ExactSpelling=true)]
 static extern int pipa_quiet(string start,int n,string end,int m,int minute);
 internal static void Validate(string from,string to){
  if(pipa_quiet(from,from.Length,to,to.Length,0)<0)
   throw new ArgumentException("Use dois horários diferentes em HH:mm ou deixe os dois vazios.");
 }
 internal static bool Quiet(Config config,DateTime now){
  string a=config.silenceStart??"",b=config.silenceEnd??"";
  return config.quiet||pipa_quiet(a,a.Length,b,b.Length,now.Hour*60+now.Minute)==1;
 }
}
