// Test entry point only. Measure a real visible WPF window without opening the microphone or contacting a provider.
using System;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Globalization;
partial class Fox {
 [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
 struct Bounds {internal int L,T,R,B;}
 [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window,out Bounds rect);
 [System.Runtime.InteropServices.DllImport("user32.dll")]
 static extern IntPtr SendMessage(IntPtr hwnd,uint msg,IntPtr w,IntPtr l);
 [STAThread] static int Main(string[] args){
  LocalStore.file=System.IO.Path.Combine(LocalStore.storage,"benchmark.dat");
  System.IO.Directory.CreateDirectory(LocalStore.storage);
  LocalStore.Persist(new Config{reminders=false});
  var fox=new Fox();
  int exit=1;
  Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(async delegate{
   try{
    if(!fox.ready||!fox.companion.IsVisible)throw new Exception("A pet with a configured profile is required.");
    // Don't let an accidental click turn a measurement into a live chat or start audio.
    fox.w.IsHitTestVisible=false;
    fox.companion.IsHitTestVisible=false;
    fox.w.Focusable=false;
    fox.w.PreviewKeyDown+=delegate(object sender,System.Windows.Input.KeyEventArgs e){e.Handled=true;};
    await Task.Delay(3200);
    if(Array.IndexOf(args,"--still")>=0){fox.awake=0;await Task.Delay(40000);exit=0;return;}
    if(Array.IndexOf(args,"--idle")>=0){fox.awake=0;await Task.Delay(2200);await fox.Sample("sleep",0,20);exit=0;return;}
    if(Array.IndexOf(args,"--cycles")>=0){
     using(var process=Process.GetCurrentProcess()){
      for(int cycle=1;cycle<=6;cycle++){
       fox.EnterStudio();
       fox.studio.IsHitTestVisible=false;
       if(cycle==1){
        for(int i=0;i<60;i++)fox.Message("Cartão "+i,i%2==0,false,true);
        fox.Draft.Text="Teste de reabertura";
       }
       if(fox.Draft.Text!="Teste de reabertura"||fox.Get<StackPanel>("messages").Children.Count!=60)throw new Exception("Missing draft/cards");
       await Task.Delay(750);
       fox.LeaveStudio();
       await Task.Delay(2500);
       if(fox.studio!=null||fox.panelRoot!=null||fox.parkedCards.Count!=60||fox.rise!=0)throw new Exception("Cycle "+cycle);
       process.Refresh();
       Console.Error.WriteLine(string.Format(CultureInfo.InvariantCulture,"{0} working={1:F2} private={2:F2} managed={3:F2}",cycle,process.WorkingSet64/1048576.0,process.PrivateMemorySize64/1048576.0,GC.GetTotalMemory(false)/1048576.0));
      }
     }
     exit=0;return;
    }
    if(Array.IndexOf(args,"--check")>=0){
     if(fox.animationTimer.IsEnabled)throw new Exception("Idle timer still running");
     if(fox.panelRoot!=null||fox.companion.Speaking||!fox.companion.Drawn)throw new Exception("Idle layout");
     var pos=fox.companion.Position;
     fox.awake=fox.tick+450;
     await Task.Delay(500);
     if(fox.rise==0)throw new Exception("Delayed wake");
     fox.Bubble("Teste de posição",10);
     await Task.Delay(350);
     Bounds b,f;
     if(!fox.companion.Speaking||!GetWindowRect(fox.companion.MessageHandle,out b)||!GetWindowRect(fox.companion.Handle,out f)||
        b.R-b.L<40||b.B-b.T<20||Math.Min(Math.Abs(b.R-f.L),Math.Abs(f.R-b.L))>(f.R-f.L)/6||(fox.companion.Position-pos).Length>2)throw new Exception("Bubble position");
     await Task.Delay(1000);
     if(fox.companion.Speaking||!fox.companion.Drawn||(fox.companion.Position-pos).Length>2)throw new Exception("Dismiss");
     int singles=0;
     var clicks=new PetClicks(()=>singles++,fox.EnterStudio);
     int wait=System.Windows.Forms.SystemInformation.DoubleClickTime+150;
     clicks.Down(1);clicks.Up();await Task.Delay(wait);
     if(singles!=1||fox.full)throw new Exception("Single click");
     clicks.Down(1);clicks.Up();clicks.Down(2);clicks.Cancel();
     await Task.Delay(wait);
     if(singles!=1||fox.full)throw new Exception("Drag");
     clicks.Down(1);clicks.Up();clicks.Down(2);clicks.Up();
     await Task.Delay(wait);
     if(!fox.full||!fox.studio.IsVisible||fox.recording||singles!=1)throw new Exception("Double click");
     Console.Error.WriteLine("Single, drag and double click OK");
     fox.Draft.Text="rascunho de teste";
     fox.Desk<TextBox>("reportName").Text="fontes";
     var releasedPanel=new WeakReference(fox.panelRoot);
     var releasedWindow=new WeakReference(fox.studio);
     var releasedSettings=new WeakReference(fox.Get<ScrollViewer>("prefs"));
     var releasedDraft=new WeakReference(fox.Draft);
     var releasedForm=new WeakReference(fox.Get<StackPanel>("computerGroup"));
     var releasedLayout=new WeakReference(fox.studio.Content);
     for(int n=0;n<60;n++)fox.Message("cartão "+n,n%2==0,false,true);
     fox.LeaveStudio();
     await Task.Delay(900);
     if(fox.studio!=null||fox.parkedCards.Count!=60||fox.panelRoot!=null||!fox.panelPending||fox.policies.Count!=0)throw new Exception("Release dirty="+fox.settingsDirty);
     GC.Collect();GC.WaitForPendingFinalizers();GC.Collect();
     Console.Error.WriteLine("Retained panel="+releasedPanel.IsAlive+" studio="+releasedWindow.IsAlive);
     await Task.Delay(1000);
     GC.Collect();GC.WaitForPendingFinalizers();GC.Collect();
     Console.Error.WriteLine("Second pass panel="+releasedPanel.IsAlive+" studio="+releasedWindow.IsAlive+" settings="+releasedSettings.IsAlive+" draft="+releasedDraft.IsAlive);
     Console.Error.WriteLine("Layout="+releasedLayout.IsAlive+" form="+releasedForm.IsAlive+" windows="+Application.Current.Windows.Count);
     if(releasedPanel.IsAlive||releasedSettings.IsAlive||releasedForm.IsAlive)throw new Exception("Settings retained");
     fox.EnterStudio();
     if(fox.Draft.Text!="rascunho de teste"||fox.Get<StackPanel>("messages").Children.Count!=60||fox.parkedCards.Count!=0)throw new Exception("Restore");
     if(fox.Desk<TextBox>("reportName").Text!="fontes")throw new Exception("Report draft");
     await Task.Delay(1200);
     GC.Collect();GC.WaitForPendingFinalizers();GC.Collect();
     Console.Error.WriteLine("After reopen panel="+releasedPanel.IsAlive+" studio="+releasedWindow.IsAlive);
     if(releasedWindow.IsAlive||releasedDraft.IsAlive)throw new Exception("Previous window retained after reopening");
     fox.T("style").Text="edição não salva";
     fox.LeaveStudio();
     await Task.Delay(900);
     if(fox.panelRoot==null||fox.T("style").Text!="edição não salva")throw new Exception("Settings draft");
     if(fox.w.IsVisible||!fox.companion.IsVisible)throw new Exception("Fox only");
     fox.companion.IsHitTestVisible=true;
     Action right=()=>SendMessage(fox.companion.Handle,0x205,IntPtr.Zero,IntPtr.Zero);
     right();await Task.Delay(300);
     if(!fox.Get<Border>("panel").IsVisible||fox.recording)throw new Exception("Right click");
     if(fox.w.Top+fox.w.ActualHeight>SystemParameters.WorkArea.Bottom+2)throw new Exception("Chat bounds");
     right();
     if(fox.w.IsVisible||!fox.companion.IsVisible)throw new Exception("Hide compact chat");
     Console.Error.WriteLine("Right click OK");
     exit=0;return;
    }
    // On a desktop transition, collect only a fresh, uninterrupted sleep interval.
    for(int retry=0;;retry++){
     try{await fox.Sample("sleep",0,20);break;}
     catch(InvalidOperationException){
      if(retry>0||fox.full||fox.busy||fox.recording||fox.Get<Border>("panel").IsVisible)throw;
      Console.Error.WriteLine("Idle measurement interrupted. Waiting for visible rest.");
     }
     for(int i=0;i<110&&(!fox.companion.IsVisible||fox.rise!=0);i++)await Task.Delay(500);
    }
    fox.awake=fox.tick+450;
    await Task.Delay(2300);
    await fox.Sample("awake",4,14);
    fox.awake=0;
    await Task.Delay(2300);
    await fox.Sample("sleepAgain",0,30);
    fox.ToggleChat();
    await Task.Delay(1000);
    if(!fox.Get<Border>("panel").IsVisible)throw new Exception("Panel");
    fox.T("input").Text="Teste de recorte";
    await Task.Delay(600);
    if(fox.Get<ScrollViewer>("prefs").IsVisible||fox.T("input").ActualHeight<39||fox.T("input").TranslatePoint(new Point(0,fox.T("input").ActualHeight),fox.w).Y>fox.w.ActualHeight)throw new Exception("Compact");
    fox.ToggleChat();
    fox.EnterStudio();
    fox.studio.IsHitTestVisible=false;
    for(int i=0;i<60;i++)fox.Message("Mensagem de desempenho "+i,i%2==0,false,true);
    await Task.Delay(900);
    fox.LeaveStudio();
    await Task.Delay(2200);
    fox.awake=0;
    await Task.Delay(2200);
    await fox.Sample("afterStudio",0,40);
    exit=0;
   }catch(Exception e){Console.Error.WriteLine(e);}
   finally{fox.w.Close();}
  }));
  fox.Start();
  return exit;
 }
 async Task Sample(string state,int expected,int seconds){
  using(var proc=Process.GetCurrentProcess()){
   var start=proc.TotalProcessorTime;
   var sw=Stopwatch.StartNew();
   long working=0,privateBytes=0;
   for(int n=0;n<seconds;n++){
    await Task.Delay(1000);
    if(full||recording||busy||rise!=expected||!companion.IsVisible||Get<Border>("panel").IsVisible)throw new InvalidOperationException("Changed state "+state+" full="+full+" recording="+recording+" busy="+busy+" rise="+rise+" visible="+companion.IsVisible+" panel="+Get<Border>("panel").IsVisible+" tick="+tick+" awake="+awake+" observing="+(reading!=null));
    proc.Refresh();working+=proc.WorkingSet64;privateBytes+=proc.PrivateMemorySize64;
   }
   double ms=(proc.TotalProcessorTime-start).TotalMilliseconds;
   Console.Error.WriteLine(string.Format(CultureInfo.InvariantCulture,"{0},{1:F3},{2:F2},{3:F2},{4:F3},{5:F4}",state,sw.Elapsed.TotalSeconds,working/1048576.0/seconds,privateBytes/1048576.0/seconds,ms,ms/10/sw.Elapsed.TotalSeconds));
  }
 }
}
