using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

internal sealed class BrowserSurface:IDisposable {
 delegate int Notify(int id,int kind,IntPtr value,int length);
 static readonly Notify callback=Dispatch;
 static readonly Dictionary<int,BrowserSurface> views=new Dictionary<int,BrowserSurface>();
 static int nextId;
 readonly int id=++nextId;
 IntPtr handle;
 internal IntPtr Handle {get{return handle;}}
 internal Action<int,string> Changed;
 internal string Source="";
 internal readonly TaskCompletionSource<bool> Ready=Completion<bool>();
 internal TaskCompletionSource<bool> Navigation;
 TaskCompletionSource<string> script;
 readonly List<int> processes=new List<int>();
 static TaskCompletionSource<T> Completion<T>(){return new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);}
 [DllImport("pipa_core.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
 static extern int pipa_web(int id,int action,string text,int right,int bottom,Notify notify);
 [DllImport("pipa_core.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
 static extern IntPtr pipa_browser_open(int id,int manual,string folder,Notify notify);
 [DllImport("pipa_core.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
 static extern void pipa_browser_window(IntPtr window,int op,string text);
 internal void Open(bool manual,string folder){
  views.Add(id,this);
  handle=pipa_browser_open(id,manual?1:0,folder,callback);
  if(handle==IntPtr.Zero){views.Remove(id);Ready.TrySetResult(false);}
 }
 internal void Window(int op,string value=""){pipa_browser_window(handle,op,value);}
 public void Dispose(){if(handle!=IntPtr.Zero)Window(0);}
 internal bool Command(int op,string arg=""){return pipa_web(id,op,arg,0,0,callback)!=0;}
 internal int[] Processes(){processes.Clear();Command(10);return processes.ToArray();}
 internal Task<string> Observe(){
  script=Completion<string>();
  if(!Command(7))script.TrySetResult("null");
  return script.Task;
 }
 static int Dispatch(int id,int kind,IntPtr value,int length){
  try{
   BrowserSurface v;if(!views.TryGetValue(id,out v))return 0;
   string data=length==0?"":Marshal.PtrToStringUni(value,length);
   switch(kind){
    case -1:v.Ready.TrySetResult(false);break;
    case 1:v.Window(1);v.Ready.TrySetResult(true);break;
    case 2:return Reader.PublicPage(data)?1:0;
    case 3:if(!Reader.InformationLink(data))return 0;break;
    case 4:v.Source=data;break;
    case 5:case 6:if(v.Navigation!=null)v.Navigation.TrySetResult(kind==5);break;
    case 7:if(v.script!=null)v.script.TrySetResult(data);break;
    case 8:v.processes.Add(int.Parse(data));break;
    case 9:
     views.Remove(id);v.handle=IntPtr.Zero;v.Ready.TrySetCanceled();
     if(v.Navigation!=null)v.Navigation.TrySetCanceled();
     if(v.script!=null)v.script.TrySetCanceled();
     break;
   }
   if(v.Changed!=null)v.Changed(kind,data);
   return 1;
  }catch(Exception){return 0;}
 }
}
