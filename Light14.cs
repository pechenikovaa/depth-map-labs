using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;
using System.Collections.Generic;
using System.Text;
using System.Threading;


struct V {
 public double x,y,z;
 public V(double a,double b,double c){x=a;y=b;z=c;}
 public static V operator +(V a,V b){return new V(a.x+b.x,a.y+b.y,a.z+b.z);}
 public static V operator -(V a,V b){return new V(a.x-b.x,a.y-b.y,a.z-b.z);}
 public static V operator *(V a,double k){return new V(a.x*k,a.y*k,a.z*k);}
 public double Dot(V b){return x*b.x+y*b.y+z*b.z;}
 public V Cross(V b){return new V(y*b.z-z*b.y,z*b.x-x*b.z,x*b.y-y*b.x);}
 public V Unit(){double n=Math.Sqrt(Dot(this));return n>1e-12?this*(1/n):new V();}
 public static V Dir(double[] a){
  if(a==null||a.Length!=3)throw new Exception("Требуются три координаты");
  V v=new V(a[0],a[1],a[2]).Unit();
  if(v.Dot(v)<.99)throw new Exception("Нулевое направление");
  return v;
 }
}
class Config {
 public class Input {public string file_name{get;set;}}
 public class Output : Input {public string format{get;set;}}
 public class Light {public double[] direction{get;set;} public double intensity{get;set;}}
 public class Camera {
  public double[] position{get;set;}
  public double z_scale{get;set;}
  public double zoom{get;set;}
 }
 public class Material {
  public string model{get;set;}
  public double kd{get;set;} public double ks{get;set;}
  public double ambient{get;set;} public double exponent{get;set;}
  public double roughness{get;set;} public double f0{get;set;}
 }
 public Input input{get;set;} public Output output{get;set;}
 public Light light{get;set;} public Camera camera{get;set;}
 public Material reflection_model{get;set;}
 public static string[] Names={"lambert","blinn_phong","torrance_sparrow"};
 public static string[] Types={"obj","ply","amf"};
 public static Config Read(){
  var c=new JavaScriptSerializer().Deserialize<Config>(File.ReadAllText("config.json"));
  var m=c.reflection_model;
  V.Dir(c.light.direction);V.Dir(c.camera.position);
  if(Array.IndexOf(Names,m.model)<0||Array.IndexOf(Types,c.output.format)<0||
    c.camera.z_scale<=0||c.camera.zoom<=0||c.light.intensity<0||
    m.roughness<.01||m.roughness>1||m.f0<0||m.f0>1||m.exponent<1||
    m.kd<0||m.ks<0||m.ambient<0||
    !c.output.file_name.EndsWith("."+c.output.format,StringComparison.OrdinalIgnoreCase))
    throw new Exception("Проверьте параметры config.json и расширение файла");
  return c;
 }
}

class Mesh {
 public int H,W;
 public double Min=double.MaxValue,Max=double.MinValue;
 public List<double[]> V=new List<double[]>();
 public List<int> F=new List<int>();
 static int Size(double n){
  return n>=1 && n<=10000000 && n==(int)n ? (int)n : 0;
 }
 static bool Fits(int h,int w,long bytes){
  return h>0 && w>0 && (long)h*w<=10000000 &&
         (long)h*w*8==bytes;
 }
 public static Mesh Read(string file){
  Mesh m=new Mesh();
  using(var r=new BinaryReader(File.OpenRead(file))){
   Stream s=r.BaseStream;
   if(s.Length<16) throw new InvalidDataException("Короткий файл");
   int h=Size(r.ReadDouble()),w=Size(r.ReadDouble());
   if(!Fits(h,w,s.Length-16))
    throw new InvalidDataException("Проверьте размеры и длину DAT");
   m.W=w;m.H=h;
   int[] id=new int[h*w];
   for(int i=0;i<id.Length;i++){
    double z=r.ReadDouble();
    if(double.IsNaN(z)||double.IsInfinity(z))
     throw new InvalidDataException("Некорректная глубина");
    if(z==0) continue;
    m.Min=Math.Min(m.Min,z);m.Max=Math.Max(m.Max,z);
    m.V.Add(new double[]{i%w,h-1-i/w,z});
    id[i]=m.V.Count;
   }
   if(m.V.Count==0) throw new InvalidDataException("Пустая карта");
   for(int y=0;y<h-1;y++) for(int x=0;x<w-1;x++){
    int i=y*w+x,a=id[i],b=id[i+1],c=id[i+w],d=id[i+w+1];
    if(a!=0 && d!=0 && (b==0||c==0||m.Gap(a,d)<=m.Gap(b,c))){
     m.Tri(a,c,d);m.Tri(a,d,b);
    }else{
     m.Tri(a,c,b);m.Tri(b,c,d);
    }
   }
  }
  return m;
 }
 double Gap(int a,int b){return Math.Abs(V[a-1][2]-V[b-1][2]);}
 void Tri(int a,int b,int c){
  if(a==0||b==0||c==0)return;
  F.Add(a);F.Add(b);F.Add(c);
 }
 public void Save(string path){
  var inv=CultureInfo.InvariantCulture;
  using(var t=new StreamWriter(path,false,new UTF8Encoding(false))){
   t.WriteLine("<?xml version=\"1.0\" encoding=\"UTF-8\"?>");
   t.WriteLine("<amf unit=\"millimeter\" version=\"1.1\">");
   t.WriteLine("<object id=\"1\"><mesh><vertices>");
   foreach(var p in V){
    t.Write("<vertex><coordinates>");
    t.Write("<x>{0}</x><y>{1}</y>",(int)p[0],(int)p[1]);
    t.Write("<z>"+p[2].ToString("R",inv)+"</z>");
    t.WriteLine("</coordinates></vertex>");
   }
   t.WriteLine("</vertices><volume>");
   for(int i=0;i<F.Count;i+=3){
    t.Write("<triangle><v1>{0}</v1>",F[i]-1);
    t.WriteLine("<v2>{0}</v2><v3>{1}</v3></triangle>",
     F[i+1]-1,F[i+2]-1);
   }
   t.WriteLine("</volume></mesh></object></amf>");
  }
 }
 public void Write(string file,string type){
  if(type=="amf"){Save(file);return;}
  bool ply=type=="ply";
  using(var w=new StreamWriter(file,false,Encoding.ASCII)){
   if(ply){
    w.WriteLine("ply\nformat ascii 1.0\nelement vertex "+V.Count);
    w.WriteLine("property double x\nproperty double y\nproperty double z");
    w.WriteLine("element face "+F.Count/3);
    w.WriteLine("property list uchar int vertex_indices\nend_header");
   }
   foreach(var p in V)
    w.WriteLine((ply?"":"v ")+"{0} {1} {2:R}",p[0],p[1],p[2]);
   int k=ply?1:0;
   for(int i=0;i<F.Count;i+=3)
    w.WriteLine((ply?"3 ":"f ")+"{0} {1} {2}",F[i]-k,F[i+1]-k,F[i+2]-k);
  }
 }
}
class Renderer {
 public const int W=1000,H=500;
 Mesh mesh;Config cfg;
 V[] pos,norm;
 V L,E,B;
 int mode;
 double[] depth=new double[W*H];
 int[] pixels=new int[W*H];
 public Renderer(Mesh m,Config c){
  mesh=m;cfg=c;L=V.Dir(c.light.direction);
  pos=new V[m.V.Count];norm=new V[pos.Length];
 }
 public void Project(V eye,double zoom){
  E=eye.Unit();B=(E+L).Unit();
  V up=Math.Abs(E.y)>.999?new V(0,0,1):new V(0,1,0);
  V right=up.Cross(E).Unit();up=E.Cross(right);
  double k=W*.91/mesh.W*zoom;
  Array.Clear(norm,0,norm.Length);
  for(int i=0;i<pos.Length;i++){
   double[] a=mesh.V[i];
   V p=new V(a[0]-(mesh.W-1)*.5,a[1]-(mesh.H-1)*.5,
    (a[2]-(mesh.Max+mesh.Min)*.5)*cfg.camera.z_scale);
   pos[i]=p;
  }
  var f=mesh.F;
  for(int i=0;i<f.Count;i+=3){
   int a=f[i]-1,b=f[i+1]-1,d=f[i+2]-1;
   V n=(pos[b]-pos[a]).Cross(pos[d]-pos[a]);
   norm[a]+=n;norm[b]+=n;norm[d]+=n;
  }
  for(int i=0;i<pos.Length;i++){
   V p=pos[i];norm[i]=norm[i].Unit();
   pos[i]=new V(W*.5+k*p.Dot(right),H*.5-k*p.Dot(up),p.Dot(E));
  }
 }
 static double Sat(double t){return Math.Max(0,Math.Min(1,t));}
 static int Byte(double t){return (int)(255*Math.Sqrt(Sat(t))+.5);}
 int Shade(V n){
  var m=cfg.reflection_model;
  double l=Sat(n.Dot(L)),v=Sat(n.Dot(E)),h=Sat(n.Dot(B));
  double d=m.ambient+cfg.light.intensity*m.kd*l,s=0;
  if(l>0&&v>0&&h>0){
   if(mode==1)s=m.ks*Math.Pow(h,m.exponent);
   if(mode==2){
    double a=m.roughness*m.roughness,u=Math.Max(1e-8,Sat(E.Dot(B)));
    double D=Math.Exp((h*h-1)/(a*h*h))/(Math.PI*a*h*h*h*h);
    double F=m.f0+(1-m.f0)*Math.Pow(1-u,5);
    double G=Sat(2*h*Math.Min(v,l)/u);
    s=m.ks*D*F*G/(4*Math.Max(1e-8,v));
   }
  }
  s*=cfg.light.intensity;
  return (Byte(.12*d+s)<<16)|(Byte(.58*d+s)<<8)|Byte(.78*d+s);
 }
 void Triangle(int ia,int ib,int ic){
  V a=pos[ia],b=pos[ib],c=pos[ic],p=b-a,q=c-a;
  double det=p.x*q.y-p.y*q.x;
  if(Math.Abs(det)<1e-10)return;
  int x0=(int)Math.Max(0,Math.Floor(Math.Min(a.x,Math.Min(b.x,c.x))));
  int y0=(int)Math.Max(0,Math.Floor(Math.Min(a.y,Math.Min(b.y,c.y))));
  int x1=(int)Math.Min(W-1,Math.Max(a.x,Math.Max(b.x,c.x)));
  int y1=(int)Math.Min(H-1,Math.Max(a.y,Math.Max(b.y,c.y)));
  for(int y=y0;y<=y1;y++)for(int x=x0;x<=x1;x++){
   double dx=x+.5-a.x,dy=y+.5-a.y;
   double u=(dx*q.y-dy*q.x)/det,v=(dy*p.x-dx*p.y)/det,w=1-u-v;
   if(Math.Min(w,Math.Min(u,v))< -1e-8)continue;
   int j=y*W+x;double z=a.z+u*p.z+v*q.z;
   if(z<=depth[j])continue;
   depth[j]=z;
   V n=(norm[ia]*w+norm[ib]*u+norm[ic]*v).Unit();
   if(mode==3)pixels[j]=Math.Min(w,Math.Min(u,v))<.085?0x75dfed:0x183a54;
   else if(mode==4)pixels[j]=(Byte(.5+.5*n.x)<<16)|
    (Byte(.5+.5*n.y)<<8)|Byte(.5+.5*n.z);
   else pixels[j]=Shade(n);
  }
 }
 public Bitmap Draw(int id){
  mode=id;
  for(int i=0;i<pixels.Length;i++){pixels[i]=0x0b1626;depth[i]=double.MinValue;}
  var f=mesh.F;
  for(int i=0;i<f.Count;i+=3)Triangle(f[i]-1,f[i+1]-1,f[i+2]-1);
  var b=new Bitmap(W,H,PixelFormat.Format32bppRgb);
  var bits=b.LockBits(new Rectangle(0,0,W,H),ImageLockMode.WriteOnly,b.PixelFormat);
  Marshal.Copy(pixels,0,bits.Scan0,pixels.Length);b.UnlockBits(bits);
  return b;
 }
}
class Canvas : PictureBox {
 public Canvas(){SetStyle(ControlStyles.Selectable,true);DoubleBuffered=true;SizeMode=PictureBoxSizeMode.Zoom;}
 public void Replace(Bitmap b){
  var old=Image;Image=b;if(old!=null)old.Dispose();
 }
}
class App : Form {
 Canvas canvas=new Canvas();
 Label title=new Label(),info=new Label();
 FlowLayoutPanel bar=new FlowLayoutPanel();
 Config cfg;Mesh mesh;Renderer r;V eye;double zoom;
 int mode;
 string[] names={"Ламберт","Фонг–Блинн","Торренс–Сперроу","Сетка","Нормали"};
 void Add(string name,Action fn){
  var b=new Button{Text=name,AutoSize=true,Height=34,FlatStyle=FlatStyle.Flat,
   BackColor=Color.FromArgb(29,53,75),ForeColor=Color.White};
  b.FlatAppearance.BorderSize=0;
  b.Click+=delegate{try{fn();}catch(Exception e){MessageBox.Show(e.Message);}};
  bar.Controls.Add(b);
 }
 public App(){
  Text="ЛР 4   /   Вариант 14     •     Модели отражения";
  ClientSize=new Size(1000,646);MinimumSize=new Size(940,560);
  BackColor=Color.FromArgb(11,22,38);ForeColor=Color.White;
  Font=new Font("Segoe UI",10);AutoScaleMode=AutoScaleMode.None;
  bar.Dock=DockStyle.Top;bar.Height=50;bar.Padding=new Padding(12,5,0,0);
  title.Dock=DockStyle.Top;title.Height=50;title.Padding=new Padding(18,8,0,0);
  title.Font=new Font("Segoe UI",16,FontStyle.Bold);
  info.Dock=DockStyle.Bottom;info.Height=46;info.Padding=new Padding(18,10,0,0);
  info.ForeColor=Color.FromArgb(135,218,230);
  canvas.Dock=DockStyle.Fill;
  Controls.Add(canvas);Controls.Add(info);Controls.Add(title);Controls.Add(bar);
  for(int j=0;j<5;j++){int n=j;Add(names[n],()=>ShowMode(n));}
  Add("Ракурс",Rotate);Add("JSON ↻",Reload);Add("Экспорт",()=>Export(true));
  canvas.MouseWheel+=delegate(object o,MouseEventArgs e){
   zoom=Math.Max(.2,Math.Min(12,zoom*Math.Pow(1.15,e.Delta/120.0)));
   r.Project(eye,zoom);ShowMode(mode);
  };
  canvas.MouseEnter+=delegate{canvas.Focus();};
  Reload();
 }
 void Reload(){
  var c=Config.Read();var m=Mesh.Read(c.input.file_name);
  if(m.F.Count==0)throw new Exception("Нет треугольников");
  cfg=c;mesh=m;r=new Renderer(m,c);
  eye=V.Dir(c.camera.position);zoom=c.camera.zoom;
  r.Project(eye,zoom);ShowMode(Array.IndexOf(Config.Names,c.reflection_model.model));
 }
 void Rotate(){
  eye=new V(-eye.z,eye.y,eye.x);
  r.Project(eye,zoom);ShowMode(mode);
 }
 void ShowMode(int n){
  mode=n;canvas.Replace(r.Draw(n));var m=cfg.reflection_model;
  string extra=n==1?"     ks = "+m.ks+"     p = "+m.exponent:
   n==2?"     ks = "+m.ks+"     α = "+m.roughness+"     F0 = "+m.f0:"";
  title.Text=names[n]+(n<3?"     /     kd = "+m.kd+extra:"     /     Проверка оболочки");
  info.Text=String.Format("{0} × {1}      •      {2} вершин      •      {3} граней      •      Z × {4}      •      {5}      •      {6}",
   mesh.W,mesh.H,mesh.V.Count,mesh.F.Count/3,cfg.camera.z_scale,
   cfg.output.file_name,"Canvas");
 }
 void Export(bool notify){
  mesh.Write(cfg.output.file_name,cfg.output.format);
  if(notify)MessageBox.Show(Path.GetFullPath(cfg.output.file_name));
 }
 void CaptureViews(){
  Show();Application.DoEvents();
  for(int i=0;i<5;i++){
   if(i==3){r.Project(eye,9);}
   if(i==4){r.Project(eye,zoom);}
   ShowMode(i);Refresh();
   using(var b=new Bitmap(ClientSize.Width,ClientSize.Height)){
    using(var full=new Bitmap(Width,Height)){
     DrawToBitmap(full,new Rectangle(0,0,Width,Height));
     Point offset=PointToScreen(Point.Empty);
     using(var g=Graphics.FromImage(b))g.DrawImageUnscaled(full,Left-offset.X,Top-offset.Y);
    }
    b.Save("view"+i+".png",ImageFormat.Png);
   }
  }
 }
 [STAThread] static int Main(string[] args){
  try{
   Thread.CurrentThread.CurrentCulture=CultureInfo.InvariantCulture;
   Directory.SetCurrentDirectory(Application.StartupPath);
   Application.EnableVisualStyles();
   using(var app=new App()){
    if(args.Length==0)Application.Run(app);
    else if(args[0]=="--capture")app.CaptureViews();
    else if(args[0]=="--export")app.Export(false);
    else return 2;
   }
   return 0;
  }catch(Exception e){
   if(args.Length==0)MessageBox.Show(e.Message);
   else Console.Error.WriteLine(e.Message);
   return 1;
  }
 }
}

