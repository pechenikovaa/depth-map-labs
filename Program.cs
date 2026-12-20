using System;
using System.IO;
using System.Text;
using System.Globalization;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;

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
}
class View : Control {
 const string GL="opengl32.dll";
 [DllImport("user32")] static extern IntPtr GetDC(IntPtr h);
 [DllImport("user32")] static extern int ReleaseDC(IntPtr h,IntPtr d);
 [DllImport("gdi32")] static extern int ChoosePixelFormat(IntPtr d,byte[] p);
 [DllImport("gdi32")] static extern bool SetPixelFormat(IntPtr d,int i,byte[] p);
 [DllImport("gdi32")] static extern bool SwapBuffers(IntPtr d);
 [DllImport(GL)] static extern IntPtr wglCreateContext(IntPtr d);
 [DllImport(GL)] static extern bool wglMakeCurrent(IntPtr d,IntPtr c);
 [DllImport(GL)] static extern bool wglDeleteContext(IntPtr c);
 [DllImport(GL)] static extern void glViewport(int x,int y,int w,int h);
 [DllImport(GL)] static extern void glClearColor(float r,float g,float b,float a);
 [DllImport(GL)] static extern void glClear(int mask);
 [DllImport(GL)] static extern void glEnable(int cap);
 [DllImport(GL)] static extern void glLoadIdentity();
 [DllImport(GL)] static extern void glScaled(double x,double y,double z);
 [DllImport(GL)] static extern void glRotated(double a,double x,double y,double z);
 [DllImport(GL)] static extern void glBegin(int mode);
 [DllImport(GL)] static extern void glEnd();
 [DllImport(GL)] static extern void glColor3d(double r,double g,double b);
 [DllImport(GL)] static extern void glVertex3d(double x,double y,double z);
 [DllImport(GL)] static extern void glPolygonMode(int side,int mode);
 [DllImport(GL)] static extern void glPointSize(float n);
 [DllImport(GL)] static extern void glReadPixels(int x,int y,int w,int h,
  int format,int type,IntPtr ptr);
 IntPtr dc,rc;
 public Mesh M;
 public int Mode;
 double pitch,yaw,zoom;
 public bool Original=false;
 Point last;
 protected override CreateParams CreateParams{
  get{var p=base.CreateParams;p.ClassStyle|=32;return p;}
 }
 protected override void OnHandleCreated(EventArgs e){
  base.OnHandleCreated(e);
  dc=GetDC(Handle);
  byte[] p=new byte[40];
  p[0]=40;p[2]=1;p[4]=37;p[9]=24;p[23]=24;
  if(!SetPixelFormat(dc,ChoosePixelFormat(dc,p),p) ||
     !wglMakeCurrent(dc,rc=wglCreateContext(dc)))
   throw new Exception("Контекст OpenGL недоступен");
  glEnable(0xB71);glClearColor(.042f,.084f,.14f,1);
 }
 protected override void OnHandleDestroyed(EventArgs e){
  wglMakeCurrent(IntPtr.Zero,IntPtr.Zero);wglDeleteContext(rc);
  ReleaseDC(Handle,dc);base.OnHandleDestroyed(e);
 }
 public void ResetView(){pitch=-34;yaw=-15;zoom=1;Invalidate();}
 protected override void OnMouseDown(MouseEventArgs e){
  Focus();last=e.Location;
 }
 protected override void OnMouseMove(MouseEventArgs e){
  if(e.Button!=MouseButtons.Left)return;
  yaw+=(e.X-last.X)*.55;pitch+=(e.Y-last.Y)*.55;
  last=e.Location;Invalidate();
 }
 protected override void OnMouseWheel(MouseEventArgs e){
  zoom=Math.Max(.1,Math.Min(12,zoom*Math.Pow(1.12,e.Delta/120.0)));
  Invalidate();
 }
 protected override void OnResize(EventArgs e){Invalidate();}
 protected override void OnPaintBackground(PaintEventArgs e){}
 protected override void OnPaint(PaintEventArgs e){Draw(null);}
 public void Draw(string png){
  if(rc==IntPtr.Zero||Width<1||Height<1)return;
  glViewport(0,0,Width,Height);glClear(16640);glLoadIdentity();
  if(M!=null){
   double dz=M.Max-M.Min;
   double scale=Original?1:Math.Min(1,180/Math.Max(1,dz));
   double span=Math.Max(Math.Max(M.W,M.H),dz*scale);
   double k=1.55*zoom*Math.Min(Width/span,
    Height/Math.Max(M.H,dz*scale));
   glScaled(k/Width,k/Height,-.5/span);
   glRotated(pitch,1,0,0);glRotated(yaw,0,1,0);
   glPolygonMode(1032,Mode==1?6913:6914);glPointSize(2);
   bool dots=Mode==2||M.F.Count==0;
   glBegin(dots?0:4);
   int n=dots?M.V.Count:M.F.Count;
   for(int i=0;i<n;i++){
    var v=M.V[dots?i:M.F[i]-1];
    double t=dz==0?.5:(v[2]-M.Min)/dz;
    t=Math.Sqrt(t);
    glColor3d(.05+.95*t,.22+.76*Math.Sin(t*2.15),.76-.62*t);
    glVertex3d(v[0]-(M.W-1)*.5,v[1]-(M.H-1)*.5,(v[2]-M.Min-dz*.5)*scale);
   }
   glEnd();
  }
  if(png!=null)using(var b=new Bitmap(Width,Height)){
   var data=b.LockBits(ClientRectangle,System.Drawing.Imaging.ImageLockMode.WriteOnly,
    System.Drawing.Imaging.PixelFormat.Format32bppArgb);
   glReadPixels(0,0,Width,Height,32993,5121,data.Scan0);
   b.UnlockBits(data);b.RotateFlip(RotateFlipType.RotateNoneFlipY);
   b.Save(png,System.Drawing.Imaging.ImageFormat.Png);
  }
  SwapBuffers(dc);
 }
}
class App : Form {
 View view=new View();
 Label status=new Label();
 FlowLayoutPanel bar=new FlowLayoutPanel();
 string source;
 Button ButtonFor(string text,Action action){
  Button b=new Button{Text=text,AutoSize=true,Height=35,
   BackColor=Color.White,FlatStyle=FlatStyle.Flat};
  b.FlatAppearance.BorderColor=Color.LightSteelBlue;
  b.Click+=delegate{try{action();}catch(Exception ex){MessageBox.Show(ex.Message);}};
  bar.Controls.Add(b);return b;
 }
 App(){
  Text="Карта глубины   /   ЛР 3     •     Вариант 14   /   Адаптированный Z";
  Font=new Font("Segoe UI",10);ClientSize=new Size(960,640);
  MinimumSize=new Size(890,480);BackColor=Color.AliceBlue;
  bar.Dock=DockStyle.Top;bar.Height=54;bar.Padding=new Padding(8,6,0,0);
  status.Dock=DockStyle.Bottom;status.Height=40;
  status.TextAlign=ContentAlignment.MiddleCenter;
  status.Text="Откройте DAT. Вращение — левая кнопка мыши, масштаб — колесо.";
  view.Dock=DockStyle.Fill;
  Controls.Add(view);Controls.Add(bar);Controls.Add(status);
  ButtonFor("Открыть DAT",Open);
  ButtonFor("Поверхность",()=>Mode(0));ButtonFor("Сетка",()=>Mode(1));
  ButtonFor("Точки",()=>Mode(2));ButtonFor("Сбросить вид",view.ResetView);
  ButtonFor("Масштаб Z",ToggleZ);
  ButtonFor("Экспорт AMF",Export);
 }
 void ToggleZ(){
  view.Original=!view.Original;view.ResetView();
  Text="ЛР 3   •   Вариант 14   /   "+
    (view.Original?"Исходный Z":"Адаптированный Z");
 }
 void Mode(int n){view.Mode=n;view.Invalidate();}
 void Open(){
  using(var d=new OpenFileDialog{Filter="Карты глубины|*.dat|Все файлы|*.*"})
   if(d.ShowDialog()==DialogResult.OK)LoadMap(d.FileName);
 }
 void LoadMap(string path){
  Mesh m=Mesh.Read(path);view.M=m;source=path;view.ResetView();
  status.Text=String.Format("{0}    •    {1} × {2}    •    Вершин {3}    •    Граней {4}    •    Z от {5:G5} до {6:G5}",
   Path.GetFileName(path),m.W,m.H,m.V.Count,m.F.Count/3,m.Min,m.Max);
 }
 void Export(){
  if(view.M==null)throw new Exception("Сначала откройте DAT");
  using(var d=new SaveFileDialog{Filter="Additive Manufacturing File|*.amf",
   FileName=Path.GetFileNameWithoutExtension(source)+".amf"})
   if(d.ShowDialog()==DialogResult.OK)view.M.Save(d.FileName);
 }
 [STAThread] static int Main(string[] args){
  try{
   if(args.Length==2){Mesh.Read(args[0]).Save(args[1]);return 0;}
   Application.EnableVisualStyles();
   using(App app=new App()){
    if(args.Length>0)app.LoadMap(args[0]);
    else{
     string file=Path.Combine(Application.StartupPath,"DepthMap_14.dat");
     if(File.Exists(file))app.LoadMap(file);
    }
    if(args.Length==3){
     app.Show();Application.DoEvents();app.view.Draw(args[2]);
     app.view.M.Save(args[1]);return 0;
    }
    Application.Run(app);
   }
   return 0;
  }catch(Exception e){
   if(args.Length<2)MessageBox.Show(e.Message);
   else Console.Error.WriteLine(e);
   return 1;
  }
 }
}

