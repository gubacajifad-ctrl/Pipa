using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using System.Text;

internal enum PetState { Rest, Thinking, Research, Work, Listening, Reply, Trouble, Waiting }
internal static class Companion {
 internal static PetState ForTool(string id){
  switch(id){
   case "wiki":case "link":case "search":case "browse":case "summarize":return PetState.Research;
   case "":case null:return PetState.Thinking;
   default:return PetState.Work;
  }
 }
 delegate void TextSink(IntPtr ptr,int size);
 [DllImport("pipa_core.dll")]
 static extern void pipa_brief(byte[] input,int len,TextSink emit);
 internal static bool WantsBrief(string input){
  return input.Length<150&&SpokenTasks.IsBrief(Recall.Fold(input));
 }
 internal static string Brief(Config c,DateTime now){
  string day=Agenda.Key(now);
  var items=c.items.Select(i=>new {i.title,i.date,i.daily,i.time,finished=i.Finished(day)});
  var data=Encoding.UTF8.GetBytes(new System.Web.Script.Serialization.JavaScriptSerializer{MaxJsonLength=int.MaxValue}.Serialize(new {day,hour=now.Hour,items}));
  string text=null;
  pipa_brief(data,data.Length,(ptr,n)=>text=SpokenTasks.ReadText(ptr,n));
  if(text==null)throw new InvalidOperationException("Não foi possível montar o resumo.");
  return text;
 }
}

internal static class SpokenTasks {
 delegate void Parsed(IntPtr title,int len,int days,int minute,int daily);
 [DllImport("pipa_core.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
 static extern int pipa_spoken(int op,string text,int length,int minute,Parsed emit);
 internal static bool IsRequest(string s){return pipa_spoken(0,s,s.Length,0,null)!=0;}
 internal static bool UnclearMinutes(string s){return pipa_spoken(1,s,s.Length,0,null)!=0;}
 internal static bool IsBrief(string s){return pipa_spoken(3,s,s.Length,0,null)!=0;}
 internal static string ReadText(IntPtr ptr,int len){
  var bytes=new byte[len];Marshal.Copy(ptr,bytes,0,len);
  return Encoding.UTF8.GetString(bytes);
 }
 internal static Proposal Parse(string raw,DateTime now){
  Proposal task=null;
  pipa_spoken(2,raw,raw.Length,now.Hour*60+now.Minute,(ptr,n,offset,minute,daily)=>{
   task=new Proposal{action="create",title=ReadText(ptr,n),date=Agenda.Key(now.Date.AddDays(offset)),daily=daily!=0,
    time=TimeSpan.FromMinutes(minute).ToString(@"hh\:mm")};
  });
  return task;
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
