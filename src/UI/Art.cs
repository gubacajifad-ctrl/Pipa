using System.Runtime.InteropServices;
using System;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows;
using System.Windows.Media.Imaging;

class Art {
 readonly uint[] pixels=new uint[32*22];
 readonly WriteableBitmap bitmap=new WriteableBitmap(32,22,96,96,PixelFormats.Bgra32,null);
 int last=-1;
 Art(Canvas c){
  var image=new Image{Width=192,Height=132,Source=bitmap,IsHitTestVisible=false};
  RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.NearestNeighbor);
  c.Children.Add(image);
 }
 public static void Draw(Canvas c,int tick,int rise,bool recording,PetState state=PetState.Rest){
  var art=c.Tag as Art;
  if(art==null)c.Tag=art=new Art(c);
  art.Frame(tick,rise,recording,state);
 }
 [System.Runtime.InteropServices.DllImport("pipa_core.dll",CallingConvention=System.Runtime.InteropServices.CallingConvention.Cdecl)]
 static extern int pipa_frame([In,Out] uint[] output,int tick,int rise,int mic,int state,int last);
 void Frame(int tick,int rise,bool recording,PetState state){
  int key=pipa_frame(pixels,tick,rise,recording?1:0,(int)state,last);
  if(key==last)return;
  last=key;
  bitmap.WritePixels(new Int32Rect(0,0,32,22),pixels,32*4,0);
 }
}
