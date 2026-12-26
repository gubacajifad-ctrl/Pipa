using System;
using System.IO;
using System.Windows;
using System.Runtime.InteropServices;
partial class Fox {
 [DllImport("pipa_core.dll")] static extern IntPtr pipa_template(int id,out int length);
 static Stream Template(int id){
  int n;var address=pipa_template(id,out n);
  if(address==IntPtr.Zero)throw new InvalidDataException();
  var data=new byte[n];Marshal.Copy(address,data,0,n);
  return new MemoryStream(data,false);
 }
 [StructLayout(LayoutKind.Sequential)]
 struct PetLayout {
  public double X,Y,Left,Top,Width,Height,SX,SY,Room,BX,BY,TX,TY;
  public int Flip;
 }
 [DllImport("pipa_core.dll")] static extern PetLayout pipa_layout(double x,double y,double l,double t,double r,double b,double w,double h,int expanded);
 static PetLayout LayoutAt(Point p,Rect area,double w=0,double h=0,bool open=false){
  return pipa_layout(p.X,p.Y,area.Left,area.Top,area.Right,area.Bottom,w,h,open?1:0);
 }
}
