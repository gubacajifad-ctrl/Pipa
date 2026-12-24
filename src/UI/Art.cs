using System;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows;
using System.Windows.Media.Imaging;

class Art {
 const uint ink=0xFF392136u,fur=0xFFF97728u,light=0xFFFFAA41u,cream=0xFFFFF2CFu,rust=0xFFBB4023u;
 readonly uint[] pixels=new uint[32*22];
 readonly WriteableBitmap bitmap=new WriteableBitmap(32,22,96,96,PixelFormats.Bgra32,null);
 int last=-1,top;
 Art(Canvas c){
  var image=new Image{Width=192,Height=132,Source=bitmap,IsHitTestVisible=false};
  RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.NearestNeighbor);
  c.Children.Add(image);
 }
 void r(int x,int y,int w,int h,uint color){
  for(int j=y;j<y+h;j++)for(int i=x;i<x+w;i++)pixels[j*32+i]=color;
 }
 void p(int x,int y,int w,int h,uint color){r(x,top+y,w,h,color);}
 public static void Draw(Canvas c,int tick,int rise,bool recording,PetState state=PetState.Rest){
  var art=c.Tag as Art;
  if(art==null)c.Tag=art=new Art(c);
  art.Frame(tick,rise,recording,state);
 }
 void Frame(int tick,int rise,bool recording,PetState state){
  int breath=tick%24<12?1:0;
  int wag=(int)Math.Round(Math.Sin(tick*.23)*2);
  int key=rise | (breath<<3) | ((wag+2)<<4) | (tick%43<3?128:0) | (tick%38<2?256:0) | (recording?(1+tick%4)<<9:0);
  int phase=(tick/2)%3;
  if(state!=PetState.Rest)key|=((int)state<<13)|(phase<<17);
  if(key==last)return;
  last=key;
  Array.Clear(pixels,0,pixels.Length);
  r(4,20,24,1,0x55392136u);
  // Tail sweeps up behind the right shoulder.
  for(int i=0;i<9;i++){
   int y=15-i*i/7+wag*i/8;
   int h=i<6?7:13-i;
   r(19+i,y-1,4,h,ink);r(20+i,y,2,h-2,i>=6?cream:fur);
  }
  int back=12-rise;
  r(6,back,17,20-back,ink);r(7,back+1,15,18-back,fur);
  r(12,back+1,6,18-back,cream);
  for(int i=0;i<2;i++){
   int x=7+i*10;
   r(x,17,5,3,ink);r(x+1,17,3,2,cream);
  }
  top=8-rise+breath;
  for(int i=0;i<2;i++){
   int a=i==0?5:18;
   int twitch=(tick%43<3 && i==1)?1:0;
   p(a,-2+twitch,6,5,ink);p(a+1,-3+twitch,3,2,ink);
   p(a+1,-2+twitch,3,5,fur);p(a+2,twitch,2,3,0xFFFFAB88u);
  }
  p(6,1,17,10,ink);p(4,4,21,5,ink);p(9,10,11,2,ink);
  p(7,2,15,8,fur);p(5,4,19,4,fur);p(9,2,10,1,light);
  p(6,8,17,1,rust);p(9,9,11,1,cream);p(10,10,9,1,cream);
  for(int i=0;i<2;i++){
   int x=7+i*10;
   p(x,7,5,2,cream);p(x+2,6,2,2,cream);
   p(x,6,2,1,0xFFFF9970u);
   if(rise<2||tick%38<2)p(x+2,5,3,1,ink);
   else {p(x+2,4,2,rise==2?2:3,ink);p(x+2,4,1,1,0xFFFFFFFFu);}
  }
  p(12,8,5,2,cream);p(13,7,3,1,ink);p(14,8,1,1,ink);
  if(rise==2||recording)p(14,9,1,1,0xFFE8404Au);
  if(rise==0){
   int y=2-breath;
   r(24,y,3,1,ink);r(25,y+1,1,1,ink);r(24,y+2,3,1,ink);
  }
  if(recording)for(int i=0;i<3;i++)r(26+i*2,5,1,1+(tick+i)%4,0xFFFF425Du);
  if(!recording&&rise>1){
   const uint sky=0xFF88DAFFu,pink=0xFFFF839Bu;
   switch(state){
    case PetState.Research:
     int x=18+phase;
     r(x,8,5,7,ink);r(x-1,9,7,5,ink);r(x,10,5,3,sky);r(x+1,9,3,5,sky);
     r(x+1,10,1,2,cream);r(x+5,14,2,2,ink);r(x+6,16,2,2,ink);break;
    case PetState.Work:
     r(9,14,13,6,ink);r(10,15,11,4,0xFF514866u);r(8,20,15,1,sky);
     r(11,16,2+phase*2,1,sky);r(11,18,3,1,cream);break;
    case PetState.Thinking:
     for(int i=0;i<3;i++)r(24+3*i,i==phase?1:3,2,2,cream);break;
    case PetState.Reply:
     r(25,2+phase,2,2,pink);r(28,2+phase,2,2,pink);r(26,4+phase,3,1,pink);r(27,5+phase,1,1,pink);break;
    case PetState.Trouble:r(26,phase,2,4,pink);r(26,phase+5,2,2,pink);break;
    case PetState.Waiting:r(25,1,2,5,light);r(29,1,2,5,light);break;
   }
  }
  bitmap.WritePixels(new Int32Rect(0,0,32,22),pixels,32*4,0);
 }
}
