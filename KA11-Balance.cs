using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using System.Threading;
[assembly:System.Reflection.AssemblyTitle("KA11 Balance")]
[ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class MM {}
[ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Devices{
 void Enum(); void Default(); void Get([MarshalAs(UnmanagedType.LPWStr)]string id,out Device result);
}
[ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Device{
 void Activate(ref Guid id,int cls,IntPtr arg,[MarshalAs(UnmanagedType.IUnknown)]out object result);
 void Open();void Id();void State(out int state);
}
[ComImport,Guid("5CDF2C82-841E-4546-9722-0CF74078229A"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Endpoint{
 void Register();void Unregister();void Count(out uint n);
 void SetMasterDB();void SetMaster();void MasterDB();void Master();
 void SetDB(uint channel,float db,ref Guid context);void Set(uint i,float f,ref Guid ctx);
 void DB(uint i,out float db);void Get(uint i,out float f);
 void SetMute();void Muted(out int mute);
 void Step();void Up();void Down();void Hardware();void Range(out float min,out float max,out float step);
}
class Audio:IDisposable {
 Device dev;Endpoint ep; Guid ctx=Guid.NewGuid();
 public float[] level=new float[2],db=new float[2];public int mute;public float min,max,step;
 public void Dispose(){if(ep!=null)Marshal.ReleaseComObject(ep);ep=null;if(dev!=null)Marshal.ReleaseComObject(dev);dev=null;}
 void Connect(){
  string name=null;
  using(var root=Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio\Render")){
   foreach(string key in root.GetSubKeyNames())using(var item=root.OpenSubKey(key)){
    if(item==null||Convert.ToInt32(item.GetValue("DeviceState"))!=1)continue;
    using(var props=item.OpenSubKey("Properties")){
     if(props==null)continue;
     string label=Convert.ToString(props.GetValue("{b3f8fa53-0004-438e-9003-51a46e139bfc},6"));
     if(label.IndexOf("FIIO KA11",StringComparison.OrdinalIgnoreCase)<0)continue;
     if(name!=null)throw new InvalidOperationException("Подключено несколько KA11");
     name=key;
    }
   }
  }
  if(name==null)throw new InvalidOperationException("Ожидание подключения KA11");
  var devices=(Devices)new MM();
  try{devices.Get("{0.0.0.00000000}."+name,out dev);}finally{Marshal.ReleaseComObject(devices);}
  object obj;Guid guid=typeof(Endpoint).GUID;dev.Activate(ref guid,23,IntPtr.Zero,out obj);ep=(Endpoint)obj;
  uint n;ep.Count(out n);if(n!=2)throw new InvalidOperationException("Нужен стереорежим KA11");
  ep.Range(out min,out max,out step);
 }
 public void Read(){
  if(ep==null)Connect();
  int state;dev.State(out state);if(state!=1)throw new InvalidOperationException("Ожидание подключения KA11");
  for(uint i=0;i<2;i++){ep.Get(i,out level[i]);ep.DB(i,out db[i]);}
  ep.Muted(out mute);
 }
 public void Set(uint i,float f){ep.Set(i,f,ref ctx);}
 public static float Target(float value,int ticks,int tenths,float low,float high){
  return Math.Max(low,Math.Min(high,(float)(value+ticks*tenths/10.0)));
 }
 public void Wheel(uint i,int ticks,int tenths){
  Read();float target=Target(db[i],ticks,tenths,min,max);
  if(target!=db[i])ep.SetDB(i,target,ref ctx);
 }
 public void Mode(int side){
  Read();float v=Math.Max(level[0],level[1]);
  if(side!=1&&level[0]!=v)Set(0,v);if(side!=0&&level[1]!=v)Set(1,v);
  if(side==0)Set(1,0);if(side==1)Set(0,0);
 }
 public override string ToString(){return string.Format("L {0:F4} ({1:F2} dB) R {2:F4} ({3:F2} dB) range {4}..{5} step {6} mute {7}",level[0],db[0],level[1],db[1],min,max,step,mute);}
}
class HeaderButton:Button{
 bool gear,hot;
 public HeaderButton(bool settings,int x){
  gear=settings;Bounds=new Rectangle(x,9,32,32);Text="";AccessibleName=gear?"Настройки":"Закрыть";
  Cursor=Cursors.Hand;FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;
  SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);
 }
 protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hot=true;Invalidate();}
 protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hot=false;Invalidate();}
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;g.Clear(hot?Color.FromArgb(57,65,79):Color.FromArgb(24,27,35));
  g.SmoothingMode=SmoothingMode.AntiAlias;g.TranslateTransform(Width/2f,Height/2f);g.ScaleTransform(Width/32f,Height/32f);
  Color ink=hot?Color.FromArgb(110,220,207):gear?Color.FromArgb(150,162,181):Color.White;
  using(var pen=new Pen(ink,1.6f)){
   pen.StartCap=pen.EndCap=LineCap.Round;
   if(gear){
    g.DrawEllipse(pen,-5,-5,10,10);g.DrawEllipse(pen,-1.6f,-1.6f,3.2f,3.2f);
    pen.Width=2.15f;for(int j=0;j<8;j++){g.DrawLine(pen,0,-5,0,-6.8f);g.RotateTransform(45);}
   }else{g.DrawLine(pen,-4,-4,4,4);g.DrawLine(pen,4,-4,-4,4);}
  }
 }
}
class PanelKA:Form,IMessageFilter{
 bool settings;
 int[] wheel=new int[3];
 TrackBar stepBar;
 Label amount;
 ToolTip tips=new ToolTip();
 System.Collections.Generic.List<Control> mainPage=new System.Collections.Generic.List<Control>(),prefs=new System.Collections.Generic.List<Control>();
 string stepFile=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"KA11 Balance","wheel-step.txt");
 int ReadStep(){
  try{int n;if(int.TryParse(File.ReadAllText(stepFile),out n)&&n>=1&&n<=30)return n;}catch(IOException){}catch(UnauthorizedAccessException){}
  return 10;
 }
 void ShowStep(){amount.Text=(stepBar.Value/10.0).ToString("0.0",System.Globalization.CultureInfo.GetCultureInfo("ru-RU"))+" дБ";}
 void StoreStep(){
  ShowStep();
  try{Directory.CreateDirectory(Path.GetDirectoryName(stepFile));File.WriteAllText(stepFile,stepBar.Value.ToString());}
  catch(IOException){amount.Text+=" *";}catch(UnauthorizedAccessException){amount.Text+=" *";}
 }
 void Toggle(){
  settings=!settings;Array.Clear(wheel,0,3);SuspendLayout();
  foreach(Control c in mainPage)c.Visible=!settings;
  foreach(Control c in prefs)c.Visible=settings;
  ResumeLayout();if(settings)stepBar.Focus();else ActiveControl=null;
 }
 static int WheelStep(long flags,int configured){const int MK_SHIFT=0x0004;return (flags & MK_SHIFT)!=0?1:configured;}
 public bool PreFilterMessage(ref Message m){
  if(m.Msg!=0x20A||!Visible)return false;
  var pt=PointToClient(Cursor.Position);if(!ClientRectangle.Contains(pt))return false;
  int i=-1;
  if(settings){if(stepBar.Bounds.Contains(pt))i=2;}
  else for(int j=0;j<2;j++)if(pt.Y>=values[j].Top&&pt.Y<numbers[j].Bottom)i=j;
  if(i<0)return true;
  wheel[i]+=(short)(m.WParam.ToInt64()>>16);int ticks=wheel[i]/120;wheel[i]%=120;
  if(ticks!=0){
   if(i==2)stepBar.Value=Math.Max(1,Math.Min(30,stepBar.Value+ticks));
   else if(ready){
    int step=WheelStep(m.WParam.ToInt64(),stepBar.Value);
    Sync(delegate{audio.Wheel((uint)i,ticks,step);});
   }
  }
  return true;
 }

 [DllImport("user32.dll")]static extern bool SetProcessDpiAwarenessContext(IntPtr v);
 [DllImport("user32.dll")]static extern bool DestroyIcon(IntPtr icon);
 Audio audio=new Audio();NotifyIcon tray=new NotifyIcon();
 System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer();
 TrackBar[] bar=new TrackBar[2];Label[] values=new Label[2],numbers=new Label[2];Button[] modes=new Button[3];
 Label status;bool ready,updating; EventWaitHandle signal;
 static Color bg=Color.FromArgb(24,27,35),accent=Color.FromArgb(110,220,207);
 static Icon Headset(){
  using(var b=new Bitmap(64,64))using(var g=Graphics.FromImage(b))using(var p=new Pen(Color.White,7))using(var q=new SolidBrush(accent)){
   g.SmoothingMode=SmoothingMode.AntiAlias;g.DrawArc(p,8,7,48,50,175,190);g.FillRectangle(Brushes.White,5,31,7,16);g.FillRectangle(Brushes.White,52,31,7,16);
   g.FillRectangle(q,11,32,12,25);g.FillRectangle(q,41,32,12,25);
   var h=b.GetHicon();var ic=(Icon)Icon.FromHandle(h).Clone();DestroyIcon(h);return ic;
  }
 }
 Label Caption(string text,int x,int y,int w,int h,float size,Color color,bool bold=false){
  var c=new Label{Text=text,Bounds=new Rectangle(x,y,w,h),ForeColor=color,Font=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel),TextAlign=ContentAlignment.MiddleLeft};
  Controls.Add(c);return c;
 }
 Button Btn(string text,int x,int y,int w,Action action){
  var c=new Button{Text=text,Bounds=new Rectangle(x,y,w,36),FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(51,57,70),ForeColor=Color.White,Font=new Font("Segoe UI",14,FontStyle.Bold,GraphicsUnit.Pixel),Cursor=Cursors.Hand};
  c.FlatAppearance.BorderSize=0;c.Click+=delegate{action();};Controls.Add(c);return c;
 }
 public PanelKA(EventWaitHandle ev){
  signal=ev;Text="Баланс FiiO KA11";FormBorderStyle=FormBorderStyle.None;TopMost=true;ShowInTaskbar=false;StartPosition=FormStartPosition.Manual;KeyPreview=true;BackColor=bg;
  AutoScaleMode=AutoScaleMode.None;ClientSize=new Size(390,258);
  var gear=new HeaderButton(true,10);var close=new HeaderButton(false,348);
  Controls.Add(gear);Controls.Add(close);gear.Click+=delegate{Toggle();};close.Click+=delegate{Hide();};
  tips.SetToolTip(gear,"Настройки шага колеса");tips.SetToolTip(close,"Скрыть в трей");
  Caption("FiiO KA11",48,9,220,32,21,Color.White,true);
  status=Caption("Подключение…",19,44,350,23,14,accent);
  for(int j=0;j<2;j++){
   int y=79+j*50;uint i=(uint)j;
   Caption(j==0?"Л":"П",19,y,22,30,16,Color.White,true);
   var t=bar[j]=new TrackBar{AutoSize=false,Minimum=0,Maximum=1000,TickStyle=TickStyle.None,SmallChange=10,LargeChange=50,Bounds=new Rectangle(40,y+2,239,32),BackColor=bg};
   Controls.Add(t);
   values[j]=Caption("—",278,y-6,95,23,15,Color.White);values[j].TextAlign=ContentAlignment.MiddleRight;
   numbers[j]=Caption("",278,y+17,95,17,12,Color.FromArgb(174,188,205));numbers[j].TextAlign=ContentAlignment.MiddleRight;
   t.Scroll+=delegate{if(!updating&&ready)Sync(delegate{audio.Set(i,t.Value/1000f);});};
  }
  for(int j=0;j<3;j++){int ix=j;int side=new int[]{0,2,1}[ix];modes[j]=Btn(new string[]{"Левое","Оба","Правое"}[ix],18+j*121,176,112,delegate{Sync(delegate{audio.Mode(side);});});}
  Caption("Только выбранное ухо или оба поровну",19,219,365,26,13,Color.LightGray);
  for(int k=3;k<Controls.Count;k++)mainPage.Add(Controls[k]);
  int start=Controls.Count;
  Caption("Настройки   /   Колесо мыши",19,44,350,23,14,accent);
  Caption("Шаг громкости",19,83,215,28,16,Color.White,true);
  amount=Caption("",243,83,127,28,16,accent,true);amount.TextAlign=ContentAlignment.MiddleRight;
  stepBar=new TrackBar{AutoSize=false,Minimum=1,Maximum=30,SmallChange=1,LargeChange=5,Value=ReadStep(),TickStyle=TickStyle.None,Bounds=new Rectangle(10,121,370,32),BackColor=bg};
  Controls.Add(stepBar);ShowStep();stepBar.ValueChanged+=delegate{StoreStep();};
  Caption("0,1 дБ",19,151,80,20,12,Color.Silver);
  Caption("3 дБ",290,151,80,20,12,Color.Silver).TextAlign=ContentAlignment.MiddleRight;
  Caption("Shift + колесо — всегда 0,1 дБ",19,183,350,24,13,Color.LightGray);
  Btn("Назад",18,213,112,Toggle);
  for(int k=start;k<Controls.Count;k++){prefs.Add(Controls[k]);Controls[k].Visible=false;}
  Application.AddMessageFilter(this);
  using(var g=CreateGraphics()){float scale=g.DpiX/96f;Scale(new SizeF(scale,scale));if(scale!=1)foreach(Control c in Controls)c.Font=new Font(c.Font.FontFamily,c.Font.Size*scale,c.Font.Style,GraphicsUnit.Pixel);}
  FormClosing+=(s,e)=>{if(e.CloseReason==CloseReason.UserClosing){e.Cancel=true;Hide();}};
  MouseDown+=DragPanel;
  foreach(Control c in Controls)if(c is Label){c.MouseDown+=DragPanel;c.Cursor=Cursors.SizeAll;}
  KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Escape){if(settings)Toggle();else Hide();e.Handled=true;};};
  var menu=new ContextMenuStrip();menu.Items.Add("Баланс KA11",null,delegate{OpenPanel();});menu.Items.Add("Выход",null,delegate{Application.Exit();});
  tray.Icon=Headset();tray.Text="Баланс FiiO KA11";tray.ContextMenuStrip=menu;
  tray.MouseClick+=(s,e)=>{if(e.Button==MouseButtons.Left)OpenPanel();};
  tray.Visible=true;
  timer.Interval=250;timer.Tick+=delegate{if(signal.WaitOne(0))OpenPanel();else if(Visible)Sync(null);};timer.Start();
 }
 [DllImport("user32.dll")]static extern bool ReleaseCapture();
 [DllImport("user32.dll")]static extern IntPtr SendMessage(IntPtr hwnd,int msg,IntPtr wp,IntPtr lp);
 string positionFile=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"KA11 Balance","position.txt");
 void DragPanel(object sender,MouseEventArgs e){
  if(e.Button!=MouseButtons.Left)return;
  Point p=Cursor.Position;
  ReleaseCapture();
  SendMessage(Handle,0xA1,(IntPtr)2,(IntPtr)((p.X&65535)|(p.Y<<16)));
  if(Visible){Fit(Screen.FromRectangle(Bounds).WorkingArea,Location);SavePosition();}
 }
 void Fit(Rectangle area,Point p){
  Location=new Point(Math.Max(area.Left,Math.Min(p.X,area.Right-Width)),Math.Max(area.Top,Math.Min(p.Y,area.Bottom-Height)));
 }
 void SavePosition(){
  try{
   var screen=Screen.FromRectangle(Bounds);var a=screen.WorkingArea;
   Directory.CreateDirectory(Path.GetDirectoryName(positionFile));
   File.WriteAllLines(positionFile,new[]{screen.DeviceName,(Left-a.Left).ToString(),(Top-a.Top).ToString()});
  }catch(IOException){}catch(UnauthorizedAccessException){}
 }
 void RestorePosition(){
  try{
   if(File.Exists(positionFile)){
    var item=File.ReadAllLines(positionFile);int x,y;
    if(item.Length==3&&int.TryParse(item[1],out x)&&int.TryParse(item[2],out y)){
     foreach(var screen in Screen.AllScreens)if(screen.DeviceName==item[0]){
      var a=screen.WorkingArea;Fit(a,new Point(a.Left+x,a.Top+y));return;
     }
    }
   }
  }catch(IOException){}catch(UnauthorizedAccessException){}
  var area=Screen.FromPoint(Cursor.Position).WorkingArea;
  Fit(area,new Point(area.Right-Width-10,area.Bottom-Height-10));
 }
 public void OpenPanel(){
  if(settings)Toggle();audio.Dispose();Sync(null);RestorePosition();
  Show();Activate();BringToFront();
 }
 void Sync(Action update){
  if(updating)return;updating=true;
  try{
   if(update!=null&&ready)update();audio.Read();ready=true;
   status.Text=audio.mute!=0?"Звук выключен в Windows":"Наушники   /   Баланс каналов";
   for(int j=0;j<2;j++){
    if(!bar[j].Capture)bar[j].Value=(int)Math.Round(audio.level[j]*1000);
    numbers[j].Text=((int)Math.Round(audio.level[j]*100f,MidpointRounding.AwayFromZero)).ToString();
    values[j].Text=audio.db[j].ToString("0.0")+" дБ";
   }
   bool l=audio.level[0]>0,r=audio.level[1]>0;
   int active=l&&!r?0:r&&!l?2:l&&Math.Abs(audio.level[0]-audio.level[1])<0.0001?1:-1;
   for(int j=0;j<3;j++)modes[j].BackColor=j==active?Color.FromArgb(15,111,105):Color.FromArgb(51,57,70);
  }catch(Exception e){
   ready=false;audio.Dispose();status.Text=e is InvalidOperationException?e.Message:"KA11 недоступен · повторное подключение…";
   foreach(var number in numbers)number.Text="";foreach(var v in values)v.Text="—";foreach(var t in bar)t.Value=0;
  }finally{foreach(var c in modes)c.Enabled=ready;foreach(var c in bar)c.Enabled=ready;updating=false;timer.Interval=ready?250:1200;}
 }
 protected override void Dispose(bool disposing){if(disposing){Application.RemoveMessageFilter(this);tips.Dispose();timer.Dispose();tray.Visible=false;tray.Dispose();audio.Dispose();}base.Dispose(disposing);}
 [STAThread] static void Main(string[] args){
  SetProcessDpiAwarenessContext(new IntPtr(-4));Application.EnableVisualStyles();
  bool first;using(var ev=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\KA11Balance_6FE198",out first)){
   if(!first){if(args.Length==0)ev.Set();return;}
   using(var p=new PanelKA(ev)){if(args.Length==0)p.OpenPanel();Application.Run();}
  }
 }
}


