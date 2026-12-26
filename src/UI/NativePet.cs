using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Runtime.InteropServices;
using System.Windows.Threading;

partial class Fox {
 sealed class NativePet {
  delegate void Input(int e,int x,int y);
  [DllImport("pipa_core.dll")] static extern IntPtr pipa_pet_create(Input callback);
  [DllImport("pipa_core.dll")] static extern void pipa_pet_window(IntPtr hwnd,int op,int x,int y);
  [DllImport("pipa_core.dll")] static extern int pipa_pet_frame(IntPtr hwnd,int width,int height,int flip,int tick,int rise,int mic,int state,int last);
  [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr handle);
  readonly Input input;
  readonly Fox owner;
  IntPtr handle,speech;
  [DllImport("pipa_core.dll")] static extern IntPtr pipa_speech_create();
  [DllImport("pipa_core.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
  static extern void pipa_speech(IntPtr hwnd,string text,int font,double scale,int x,int y,int right,int bottom,int top,int flip);
  internal bool Speaking {get{return speech!=IntPtr.Zero&&IsWindowVisible(speech);}}
  internal IntPtr MessageHandle {get{return speech;}}
  internal void Speak(string text){
   if(speech==IntPtr.Zero)speech=pipa_speech_create();
   if(speech==IntPtr.Zero){owner.Status("Não foi possível abrir o balão.");return;}
   var area=SystemParameters.WorkArea;
   if(text!=null)text=text.Replace("\r\n","\n").Replace("\n","\r\n");
   pipa_speech(speech,text,(int)owner.cfg.font,scale,Px(Position.X),Px(Position.Y),Px(area.Right),Px(area.Bottom),Px(area.Top),Flip);
  }
  internal void Silence(){
   if(speech!=IntPtr.Zero){pipa_pet_window(speech,0,0,0);speech=IntPtr.Zero;}
  }
  internal IntPtr Handle {get{return handle;}}
  internal bool IsHitTestVisible=true;
  internal bool IsVisible {get{return handle!=IntPtr.Zero&&IsWindowVisible(handle);}}
  internal Point Position;
  internal int Flip;
  int frame,rise,mic,state,last=-1;
  double scale=1;
  internal Action<int,Point> OnInput;
  internal NativePet(Fox fox){
   owner=fox;
   input=(e,x,y)=>{
    if(!IsHitTestVisible||OnInput==null)return;
    try{OnInput(e,new Point(x/scale,y/scale));}
    catch(Exception){owner.logError="Não foi possível interagir com a Fox.";}
   };
  }
  int Px(double v){return (int)Math.Round(v*scale);}
  internal void Show(){
   if(handle==IntPtr.Zero){
    var source=PresentationSource.FromVisual(owner.w);
    if(source!=null)scale=source.CompositionTarget.TransformToDevice.M11;
    handle=pipa_pet_create(input);
    if(handle==IntPtr.Zero)throw new InvalidOperationException("Não foi possível abrir a Fox.");
    Paint();Move(Position,Flip);
   }
   pipa_pet_window(handle,1,0,0);
   owner.ResumeFrames();
  }
  internal void Hide(){Silence();if(handle!=IntPtr.Zero)pipa_pet_window(handle,2,0,0);if(owner.animationTimer!=null)owner.animationTimer.Stop();}
  internal void Close(){Silence();if(handle!=IntPtr.Zero)pipa_pet_window(handle,0,0,0);handle=IntPtr.Zero;GC.KeepAlive(input);}
  internal void Move(Point pos,int flip){
   Position=pos;
   if(Flip!=flip){Flip=flip;last=-1;Paint();}
   if(handle!=IntPtr.Zero)pipa_pet_window(handle,3,Px(pos.X),Px(pos.Y));
  }
  internal void Draw(int t,int r,bool recording,PetState activity){
   frame=t;rise=r;mic=recording?1:0;state=(int)activity;Paint();
  }
  void Paint(){
   if(handle!=IntPtr.Zero)last=pipa_pet_frame(handle,Px(108),Px(75),Flip,frame,rise,mic,state,last);
  }
  internal bool Drawn {get{return last!=-1;}}
 }
 NativePet companion;

 void PositionPet(Rect area){
  string path=System.IO.Path.ChangeExtension(LocalStore.file,"position");
  Point pos=new Point(area.Right-143,area.Bottom-93);
  try{
   string saved=System.IO.File.Exists(path)?path:System.IO.Path.ChangeExtension(LocalStore.legacy,"position");
   if(System.IO.File.Exists(saved))pos=Point.Parse(System.IO.File.ReadAllText(saved));
  }catch(Exception){Status("Não foi possível recuperar a posição da Pipa.");}
  Action<Point> move=p=>{
   var layout=LayoutAt(p,area);
   pos=new Point(layout.X,layout.Y);
   companion.Move(pos,layout.Flip);
   if(companion.Speaking)companion.Speak(null);
  };
  move(pos);
  Point origin=new Point(),start=new Point();
  bool dragging=false;
  petClicks=new PetClicks(()=>Run(true),EnterStudio);
  companion.OnInput=(kind,cursor)=>{
   switch(kind){
    case 1:case 2:petClicks.Down(kind);origin=pos;start=cursor;dragging=false;break;
    case 3:case 5:
     Vector delta=cursor-start;
     if(!dragging&&!IsDrag(delta)){if(kind==5)petClicks.Up();return;}
     dragging=true;move(origin+delta);
     if(kind==5){
      petClicks.Cancel();
      try{System.IO.File.WriteAllText(path,pos.ToString(System.Globalization.CultureInfo.InvariantCulture));}
      catch(Exception){Bubble("Não consegui salvar minha posição.",50);}
     }break;
    case 4:if(animationTimer!=null&&!animationTimer.IsEnabled&&rise==0)ResumeFrames();break;
    case 6:ToggleChat();break;
    case 7:w.Dispatcher.BeginInvoke(new Action(w.Close));break;
   }
  };
  w.Closed+=delegate{petClicks.Cancel();companion.Close();};
 }
}
