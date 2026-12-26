using System;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Windows.Controls;

internal enum PetState { Rest, Thinking, Research, Work, Listening, Reply, Trouble, Waiting }
class Frames {
 static ulong Render(Canvas surface,bool verify){
  var field=typeof(Art).GetField("pixels",BindingFlags.NonPublic|BindingFlags.Instance);
  ulong digest=14695981039346656037UL;
  for(int t=0;t<120;t++)for(int r=0;r<=4;r++)for(int s=0;s<=7;s++)for(int m=0;m<2;m++){
   Art.Draw(surface,t,r,m==1,(PetState)s);
   if(verify)foreach(uint v in (uint[])field.GetValue(surface.Tag))digest=unchecked((digest^v)*1099511628211UL);
  }
  return digest;
 }
 [STAThread] static int Main(){
  var surface=new Canvas();
  if(Render(surface,true)!=10321057306875035054UL)return 1;
  var samples=new double[9];
  for(int i=0;i<samples.Length;i++){
   var sw=Stopwatch.StartNew();
   Render(surface,false);
   samples[i]=sw.Elapsed.TotalMilliseconds;
  }
  Array.Sort(samples);
  Console.WriteLine(samples[4].ToString("F3",CultureInfo.InvariantCulture)+" ms / 9600 frames");
  return 0;
 }
}
