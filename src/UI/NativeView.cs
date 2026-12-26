using System;
using System.IO;
using System.Collections.Generic;
using System.Windows.Media;
using System.Windows.Controls;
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
 static readonly Lazy<Dictionary<string,Geometry>> icons=new Lazy<Dictionary<string,Geometry>>(()=>{
  var result=new Dictionary<string,Geometry>();
  using(var reader=new StreamReader(Template(3))){
   string line;
   while((line=reader.ReadLine())!=null){
    int tab=line.IndexOf('\t');
    var geometry=Geometry.Parse(line.Substring(tab+1));geometry.Freeze();
    result.Add(line.Substring(0,tab),geometry);
   }
  }
  return result;
 });
 static Geometry IconGeometry(string name){return icons.Value[name];}
 static void Assets(Window host){
  foreach(var entry in icons.Value)host.Resources["i-"+entry.Key]=entry.Value;
 }
 static FrameworkElement Symbol(string icon,int size=19){var v=new Viewbox{Width=size,Height=size,Margin=new Thickness(0,0,10,0)};var c=new Canvas{Width=256,Height=256};var p=new System.Windows.Shapes.Path{Data=IconGeometry(icon),Fill=new SolidColorBrush(Color.FromRgb(209,202,227))};c.Children.Add(p);v.Child=c;return v;}
}
