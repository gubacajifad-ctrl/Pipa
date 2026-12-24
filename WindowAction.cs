using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Text.RegularExpressions;

internal sealed class MissingControl : Exception {internal MissingControl(string text):base(text){}}
internal sealed class WindowAction {
 internal IntPtr Handle;
 internal string Name;
 internal int ProcessId;
 public override string ToString(){return Name;}
 [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr w);
 [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr w,out int pid);
 [DllImport("user32.dll")] static extern bool IsIconic(IntPtr w);
 [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr w,int n);
 [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr w,IntPtr dc,uint flags);
 [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr w,out Bounds rect);
 [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(System.Drawing.Point point);
 [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr w,int type);
 [DllImport("user32.dll")] static extern bool SetCursorPos(int x,int y);
 [DllImport("user32.dll")] static extern uint SendInput(uint n,Input[] inputs,int bytes);
 [StructLayout(LayoutKind.Sequential)] struct Bounds{public int left,top,right,bottom;}
 // Pipa is compiled for 64-bit Windows. INPUT includes the padded mouse/keyboard union.
 [StructLayout(LayoutKind.Explicit,Size=40)] struct Input{
  [FieldOffset(0)]public uint kind;
  [FieldOffset(10)]public ushort scan;
  [FieldOffset(12)]public uint keyFlags;
  [FieldOffset(20)]public uint mouseFlags;
 }
 internal static IEnumerable<WindowAction> Available(){
  var result=new List<WindowAction>();
  int self=Process.GetCurrentProcess().Id;
  foreach(var p in Process.GetProcesses())using(p){
   try{
    if(p.Id==self||p.MainWindowHandle==IntPtr.Zero||string.IsNullOrWhiteSpace(p.MainWindowTitle))continue;
    if(Regex.IsMatch(p.ProcessName,@"(?i)^(cmd|powershell.*|pwsh|windowsterminal|conhost|regedit|credentialui.*|keepass.*|1password|bitwarden|taskmgr|systemsettings|consent|mmc|securityhealth.*)$"))continue;
    result.Add(new WindowAction{Handle=p.MainWindowHandle,Name=p.ProcessName+"  ·  "+p.MainWindowTitle,ProcessId=p.Id});
   }catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
  }
  return result.OrderBy(t=>t.Name);
 }
 internal bool Valid(){
  int pid;return GetWindowThreadProcessId(Handle,out pid)!=0&&pid==ProcessId;
 }
 void Guard(){
  if(!Valid()||GetForegroundWindow()!=Handle||IsIconic(Handle))throw new Exception("O foco mudou. Operação interrompida.");
 }
 internal async Task Focus(){
  if(!Valid())throw new Exception("Selecione novamente a janela.");
  if(IsIconic(Handle))ShowWindow(Handle,9);
  SetForegroundWindow(Handle);
  for(int i=0;i<50&&GetForegroundWindow()!=Handle;i++)await Task.Delay(100);
  await Task.Delay(180);Guard();
 }
 internal string Capture(){
  Guard();string frame=ReadFrame();Guard();return frame;
 }
 internal string ReadFrame(){
  Bounds b;
  if(!GetWindowRect(Handle,out b))throw new Exception("Janela indisponível.");
  int width=b.right-b.left,height=b.bottom-b.top;
  if(width<10||height<10||(long)width*height>18000000)throw new Exception("Ajuste o tamanho da janela.");
  using(var bitmap=new Bitmap(width,height,PixelFormat.Format24bppRgb)){
   using(var g=Graphics.FromImage(bitmap)){
    var dc=g.GetHdc();
    try{if(!PrintWindow(Handle,dc,2))throw new Exception("O aplicativo não permitiu a captura.");}
    finally{g.ReleaseHdc(dc);}
   }
   double scale=Math.Min(1,1440.0/Math.Max(width,height));
   using(var small=new Bitmap(bitmap,(int)(width*scale),(int)(height*scale)))
   using(var output=new MemoryStream()){
    small.Save(output,ImageFormat.Jpeg);
    return Convert.ToBase64String(output.ToArray());
   }
  }
 }
 static void Send(Input[] strokes){
  if(IntPtr.Size!=8||SendInput((uint)strokes.Length,strokes,40)!=strokes.Length)throw new Exception("O Windows não aceitou a entrada completa.");
 }
 internal void TypeText(string text,System.Threading.CancellationToken token=default(System.Threading.CancellationToken)){
  Guard();
  if(text.Length>1000||text.Any(char.IsControl))throw new Exception("Use texto simples de até mil caracteres.");
  var input=AutomationElement.FocusedElement;
  if(input==null||input.Current.ProcessId!=ProcessId||input.Current.IsPassword||
    (input.Current.ControlType!=ControlType.Edit&&input.Current.ControlType!=ControlType.Document))
    throw new MissingControl("Selecione um campo de texto comum na janela escolhida.");
  var keys=new List<Input>();
  foreach(char ch in text){
   keys.Add(new Input{kind=1,scan=ch,keyFlags=4});
   keys.Add(new Input{kind=1,scan=ch,keyFlags=6});
  }
  Guard();if(!input.Current.HasKeyboardFocus)throw new Exception("Campo sem foco.");token.ThrowIfCancellationRequested();Guard();Send(keys.ToArray());
 }
 internal void Click(string label,System.Threading.CancellationToken token=default(System.Threading.CancellationToken)){
  Guard();
  label=label.Trim(' ','.','!','?', '"');
  if(label==""||label.Length>150)throw new Exception("Informe o nome do botão.");
  var root=AutomationElement.FromHandle(Handle);
  var filter=new AndCondition(new PropertyCondition(AutomationElement.NameProperty,label,PropertyConditionFlags.IgnoreCase),
   new PropertyCondition(AutomationElement.IsEnabledProperty,true),new PropertyCondition(AutomationElement.IsOffscreenProperty,false));
  var hits=root.FindAll(TreeScope.Descendants,filter).Cast<AutomationElement>().Where(x=>x.Current.ControlType!=ControlType.Text&&x.Current.ControlType!=ControlType.Image).ToList();
  if(hits.Count!=1||hits[0].Current.IsPassword)throw new MissingControl("Não encontrei um controle único com o nome “"+label+"”.");
  var pt=hits[0].GetClickablePoint();
  var dest=new System.Drawing.Point((int)pt.X,(int)pt.Y);
  Guard();
  token.ThrowIfCancellationRequested();
  if(GetAncestor(WindowFromPoint(dest),2)!=Handle||!SetCursorPos(dest.X,dest.Y))throw new Exception("Controle encoberto ou indisponível.");
  token.ThrowIfCancellationRequested();Guard();Send(new[]{new Input{mouseFlags=2},new Input{mouseFlags=4}});
 }
}
