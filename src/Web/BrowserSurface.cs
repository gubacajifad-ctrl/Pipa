using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

// Hosts a Win32 child. Rust owns the controller, navigation events and browser lifetime.
internal sealed class BrowserSurface:HwndHost {
 delegate int Notify(int id,int kind,IntPtr value,int length);
 static readonly Notify callback=Dispatch;
 static readonly Dictionary<int,BrowserSurface> views=new Dictionary<int,BrowserSurface>();
 static int nextId;
 readonly int id=++nextId;
 readonly bool manual;
 readonly string folder;
 internal Action<int,string> Changed;
 internal string Source="";
 internal readonly TaskCompletionSource<bool> Ready=Completion<bool>();
 internal TaskCompletionSource<bool> Navigation;
 TaskCompletionSource<string> script;
 readonly List<int> processes=new List<int>();
 static TaskCompletionSource<T> Completion<T>(){return new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);}
 [DllImport("pipa_core.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
 static extern int pipa_web(int id,int action,IntPtr parent,string text,int top,int right,int bottom,Notify notify);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]
 static extern IntPtr CreateWindowEx(int ex,string type,string title,int style,int x,int y,int width,int height,IntPtr parent,IntPtr menu,IntPtr module,IntPtr param);
 [DllImport("user32.dll")]static extern bool DestroyWindow(IntPtr handle);
 [DllImport("user32.dll")]static extern bool GetClientRect(IntPtr handle,out Bounds rect);
 [StructLayout(LayoutKind.Sequential)]struct Bounds {internal int L,T,R,B;}
 internal BrowserSurface(bool input,string path){manual=input;folder=path;Focusable=input;IsHitTestVisible=input;}
 protected override HandleRef BuildWindowCore(HandleRef parent){
  var handle=CreateWindowEx(0,"STATIC","",0x56000000|(manual?0:0x08000000),0,0,1,1,parent.Handle,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero);
  if(handle==IntPtr.Zero)throw new InvalidOperationException("Falha ao criar janela do navegador.");
  views.Add(id,this);
  if(pipa_web(id,0,handle,folder,manual?1:0,0,0,callback)==0)Ready.TrySetResult(false);
  return new HandleRef(this,handle);
 }
 protected override void DestroyWindowCore(HandleRef handle){
  views.Remove(id);Command(1);Ready.TrySetCanceled();
  if(Navigation!=null)Navigation.TrySetCanceled();
  if(script!=null)script.TrySetCanceled();
  DestroyWindow(handle.Handle);
 }
 internal bool Command(int op,string arg=""){return pipa_web(id,op,IntPtr.Zero,arg,0,0,0,callback)!=0;}
 internal int[] Processes(){processes.Clear();Command(10);return processes.ToArray();}
 internal Task<string> Observe(){
  script=Completion<string>();
  if(!Command(7))script.TrySetResult("null");
  return script.Task;
 }
 internal void Resize(){
  Bounds rect;
  if(Handle!=IntPtr.Zero&&GetClientRect(Handle,out rect))pipa_web(id,2,IntPtr.Zero,"",0,rect.R,rect.B,callback);
 }
 protected override void OnWindowPositionChanged(Rect rect){base.OnWindowPositionChanged(rect);Resize();}
 static int Dispatch(int id,int kind,IntPtr value,int length){
  try{
   BrowserSurface v;if(!views.TryGetValue(id,out v))return 0;
   string data=length==0?"":Marshal.PtrToStringUni(value,length);
   switch(kind){
    case -1:v.Ready.TrySetResult(false);break;
    case 1:v.Resize();v.Ready.TrySetResult(true);break;
    case 2:return Reader.PublicPage(data)?1:0;
    case 3:if(!Reader.InformationLink(data))return 0;break;
    case 4:v.Source=data;break;
    case 5:case 6:if(v.Navigation!=null)v.Navigation.TrySetResult(kind==5);break;
    case 7:if(v.script!=null)v.script.TrySetResult(data);break;
    case 8:v.processes.Add(int.Parse(data));break;
   }
   if(v.Changed!=null)v.Changed(kind,data);
   return 1;
  }catch(Exception){return 0;}
 }
}
