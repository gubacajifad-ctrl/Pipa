using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Text.RegularExpressions;

internal enum PetState { Rest, Thinking, Research, Work, Listening, Reply, Trouble, Waiting }
internal static class Companion {
 internal static PetState ForTool(string id){
  switch(id){
   case "wiki":case "link":case "search":case "browse":case "summarize":return PetState.Research;
   case "":case null:return PetState.Thinking;
   default:return PetState.Work;
  }
 }
 internal static bool WantsBrief(string input){
  return input.Length<150&&Regex.IsMatch(Recall.Fold(input),@"^(?:pipa[, ]+)?(?:(?:me |faca |mostre |quero |diga |de |o |um )+)?(?:resumo (?:do meu dia|de hoje|do dia)|o que tenho (?:para )?hoje|como esta minha agenda hoje)[?!. ]*$");
 }
 internal static string Brief(Config c,DateTime now){
  string day=Agenda.Key(now);
  var pending=c.items.Where(i=>!i.Finished(day)).ToList();
  var today=pending.Where(i=>i.On(day)&&i.date!="").OrderBy(i=>i.time=="").ThenBy(i=>i.time).ToList();
  int overdue=pending.Count(i=>!i.daily&&i.date!=""&&string.CompareOrdinal(i.date,day)<0);
  int loose=pending.Count(i=>i.date=="");
  string greeting=now.Hour<12?"Bom dia":now.Hour<18?"Boa tarde":"Boa noite";
  var text=greeting+"! Hoje você tem "+today.Count+(today.Count==1?" tarefa pendente.":" tarefas pendentes.");
  if(overdue>0)text+=" Em atraso de outros dias: "+overdue+".";
  if(loose>0)text+=" Sem data: "+loose+".";
  foreach(var item in today.Take(4))text+="\n• "+(item.time==""?"":item.time+"  ")+item.title;
  if(today.Count>4)text+="\nVeja as demais em Minhas tarefas.";
  return text;
 }
}

internal sealed class StepGate {
 TaskCompletionSource<bool> pending;
 internal bool Paused{get{return pending!=null;}}
 internal void Toggle(){
  if(pending==null){pending=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);return;}
  var signal=pending;pending=null;signal.TrySetResult(true);
 }
 internal async Task Wait(CancellationToken token){
  token.ThrowIfCancellationRequested();
  while(pending!=null){
   var signal=pending;
   using(token.Register(()=>signal.TrySetCanceled()))await signal.Task;
   token.ThrowIfCancellationRequested();
  }
 }
}
