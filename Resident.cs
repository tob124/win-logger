using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using ShellLayer=Shiji.NativeWindow;

sealed class Widget:Form {
 public Action<Graphics> Render;
 public Action SavePosition,Open;
 public Action<int> OpenRow;
#if TRIAL
 public void PressRow(int row){
  OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,(int)(150*dpi),(int)((101+32*row)*dpi),0));
 }
#endif
 public float dpi;
 IntPtr original;
 [DllImport("user32.dll")] static extern bool ReleaseCapture();
 [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h,int m,IntPtr w,IntPtr l);
 protected override bool ShowWithoutActivation { get{return true;} }
 protected override CreateParams CreateParams {get{var p=base.CreateParams;p.ExStyle=(p.ExStyle & ~0x40000)|0x80;return p;}}
 public Widget(float scale){
  dpi=scale;Text="时迹 · 桌面挂件";FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;
  StartPosition=FormStartPosition.Manual;DoubleBuffered=true;
  ClientSize=new Size((int)(416*dpi),(int)(264*dpi));
  BackColor=Color.FromArgb(249,250,255);
  RoundCorners();
  MouseDown+=delegate(object o,MouseEventArgs e){
   if(e.Button!=MouseButtons.Left)return;
   if(e.Y<52*dpi&&e.X>=362*dpi){ContextMenuStrip.Show(this,e.Location);return;}
   int offset=(int)(e.Y/dpi)-93;
   if(offset>=0&&offset%32<18&&offset/32<(int)Math.Round((Height/dpi-264)/32)+1){
    OpenRow(offset/32);return;
   }
   if(e.Y>=52*dpi||e.Clicks>1||e.X>=294*dpi){Open();return;}
   ReleaseCapture();SendMessage(Handle,0xa1,(IntPtr)2,IntPtr.Zero);SavePosition();
  };
  MouseMove+=delegate(object o,MouseEventArgs e){Cursor=e.Y>=52*dpi||e.X>=362*dpi?Cursors.Hand:Cursors.SizeAll;};
 }
 void RoundCorners(){
  using(var p=new GraphicsPath()){
   int d=(int)(34*dpi);p.AddArc(0,0,d,d,180,90);p.AddArc(Width-d,0,d,d,270,90);
   p.AddArc(Width-d,Height-d,d,d,0,90);p.AddArc(0,Height-d,d,d,90,90);p.CloseFigure();Region=new Region(p);
  }
 }
 public void ResizeHours(int count){
  int target=(int)((264+32*(count-1))*dpi);
  if(Height==target)return;
  var area=Screen.FromRectangle(Bounds).WorkingArea;
  int top=Top+Height/2>area.Top+area.Height/2?Bottom-target:Top;
  Bounds=new Rectangle(Left,Math.Max(area.Top,Math.Min(top,area.Bottom-target)),Width,target);
  RoundCorners();
 }
 protected override void OnPaint(PaintEventArgs e){Render(e.Graphics);}
 protected override void OnShown(EventArgs e){base.OnShown(e);original=ShellLayer.GetOwner(Handle);Attach();}
 public void Attach(){
  if(!Visible||IsDisposed)return;
  var owner=ShellLayer.GetDesktopOwner();
  if(owner!=IntPtr.Zero&&ShellLayer.GetOwner(Handle)!=owner)ShellLayer.SetOwner(Handle,owner);
  ShellLayer.SetDesktopOrder(Handle,IntPtr.Zero,false);
 }
 public void Detach(){if(IsHandleCreated)ShellLayer.SetOwner(Handle,original);}
}

partial class Timeline {
 NotifyIcon tray;
 Widget widget;
 ContextMenuStrip menu;
 bool exiting,showWidget=true;
 string settings=Path.Combine(Recorder.dir,"widget.ini");
 Shiji.StartupRegistration startup=new Shiji.StartupRegistration(Environment.GetFolderPath(Environment.SpecialFolder.Startup),Application.ExecutablePath);
 static System.Threading.EventWaitHandle wake=null;
 static Icon Logo(int size){return new Icon(typeof(Timeline).Assembly.GetManifestResourceStream("Shiji.ico"),size,size);}
 Bitmap logo=Logo(64).ToBitmap();
 void OpenTimeline(){
  if(!Visible)Show();
  if(WindowState==FormWindowState.Minimized)WindowState=FormWindowState.Normal;
  Activate();BringToFront();canvas.Invalidate();
 }
 void SaveSettings(){
  try{Directory.CreateDirectory(Recorder.dir);File.WriteAllLines(settings,new[]{widget.Left.ToString(),widget.Top.ToString(),showWidget.ToString()});}
  catch(Exception ex){MessageBox.Show("无法保存挂件位置。"+ex.Message);}
 }
 void PositionWidget(bool reset){
  var work=Screen.PrimaryScreen.WorkingArea;
  widget.Location=new Point(work.Right-widget.Width-(int)(20*scale),work.Bottom-widget.Height-(int)(20*scale));
  if(reset)return;
  try{
   if(!File.Exists(settings))return;
   var s=File.ReadAllLines(settings);int x=int.Parse(s[0]),y=int.Parse(s[1]);
   showWidget=bool.Parse(s[2]);
   if(Screen.AllScreens.Any(scr=>scr.WorkingArea.Contains(new Rectangle(x,y,widget.Width,widget.Height))))widget.Location=new Point(x,y);
  }catch{}
 }
 void DisplayWidget(bool show){
  showWidget=show;
  if(show){SyncWidget();widget.Show();widget.Attach();widget.Invalidate();}else{widget.Detach();widget.Hide();}
 }
 void Pause(){
  rec.paused=!rec.paused;rec.Stop();rec.Tick();UpdateStatus();canvas.Invalidate();widget.Invalidate();
 }
 string Status(){return rec.failed?"保存失败":rec.paused?"已暂停":rec.idle?"空闲中":"记录中";}
 void UpdateStatus(){string s="时迹 · "+Status();if(tray.Text!=s)tray.Text=s;}
 void InitializeResident(){
  ShowInTaskbar=Trial.Enabled;Icon=Logo(32);
  menu=new ContextMenuStrip{Font=new Font("Microsoft YaHei UI",10)};
  widget=new Widget(scale){Render=DrawWidget,SavePosition=SaveSettings,Open=OpenTimeline,ContextMenuStrip=menu,Icon=Icon};
  widget.OpenRow=index=>{
   var hours=rec.RecentHours(Now);
   if(index<hours.Count){demo=false;SelectHour(hours[index].start);OpenTimeline();}
  };
  PositionWidget(false);
  if(Trial.Enabled){Text="时迹 · 分时试用（仅模拟）";widget.Text="时迹 · 模拟挂件";}
  menu.Items.Add("打开时间线",null,delegate{review=false;RefreshView();OpenTimeline();});
  menu.Items.Add("使用复盘",null,delegate{review=true;reportEnd=Today;reportData=null;RefreshView();OpenTimeline();});
  if(!Trial.Enabled){
   var edgeItem=(ToolStripMenuItem)menu.Items.Add("启用 Edge 本机连接",null,delegate{
    try{
     bool enable=rec.edge==null;
     EdgeLink.Install(enable);
     if(enable)rec.edge=new EdgeLink();
     else{rec.edge.Allow(false);rec.edge.Dispose();rec.edge=null;}
     MessageBox.Show(enable?"已启用本机连接。请在 edge://extensions 加载随包提供的 Edge 文件夹。":"已断开本机连接。可在 Edge 中移除扩展。","时迹");
    }catch(Exception ex){MessageBox.Show(ex.Message);}
   });
   menu.Opening+=delegate{edgeItem.Checked=rec.edge!=null;};
  }
  var display=menu.Items.Add("显示桌面挂件",null,delegate{DisplayWidget(!showWidget);SaveSettings();}) as ToolStripMenuItem;
  menu.Items.Add("重置挂件位置",null,delegate{PositionWidget(true);DisplayWidget(true);SaveSettings();});
  menu.Items.Add(new ToolStripSeparator());
  if(!Trial.Enabled){
   var pause=menu.Items.Add("暂停记录",null,delegate{Pause();});
   var auto=menu.Items.Add("登录时自动启动",null,delegate{
    try{startup.SetEnabled(!startup.IsEnabled());}catch(Exception ex){MessageBox.Show("无法更改启动项。"+ex.Message);}
   }) as ToolStripMenuItem;
   menu.Items.Add(new ToolStripSeparator());

   menu.Opening+=delegate{
    pause.Text=rec.paused?"继续记录":"暂停记录";
    try{auto.Checked=startup.IsEnabled();}catch{auto.Checked=false;}
   };
  }
  menu.Opening+=delegate{display.Checked=showWidget;};
  menu.Items.Add(Trial.Enabled?"退出试用":"退出时迹",null,delegate{Quit();});
  tray=new NotifyIcon{Icon=Logo(32),Text="时迹",ContextMenuStrip=menu,Visible=true};
  tray.MouseClick+=delegate(object o,MouseEventArgs e){if(e.Button==MouseButtons.Left)OpenTimeline();};
  Resize+=delegate{if(WindowState==FormWindowState.Minimized)Hide();};
  FormClosing+=delegate(object o,FormClosingEventArgs e){
   if(Trial.Enabled&&!exiting){exiting=true;timer.Stop();tray.Dispose();widget.Detach();widget.Dispose();return;}
   if(!exiting&&e.CloseReason==CloseReason.UserClosing){e.Cancel=true;Hide();}
   else rec.Stop();
  };
  widget.FormClosing+=delegate(object o,FormClosingEventArgs e){
   if(!exiting&&e.CloseReason==CloseReason.UserClosing){e.Cancel=true;DisplayWidget(false);SaveSettings();}
   else rec.Stop();
  };
  if(Trial.Enabled){
   tray.Text="时迹 · 仅模拟";DisplayWidget(showWidget);
   timer.Interval=3000;timer.Tick+=delegate{if(showWidget&&!widget.IsDisposed)widget.Attach();};timer.Start();return;
  }
  if(!Environment.GetCommandLineArgs().Contains("--smoke")&&EdgeLink.Installed)rec.edge=new EdgeLink();
  rec.Tick();UpdateStatus();DisplayWidget(showWidget);
  int ticks=0;
  timer.Tick+=delegate{
   if(wake!=null&&wake.WaitOne(0))OpenTimeline();
   rec.Tick();UpdateStatus();CheckLimits();
   if(Visible&&drag<0&&(!review||ticks%20==0))canvas.Invalidate();
   ticks++;
   if(showWidget&&!widget.IsDisposed){
    if(ticks%4==0)widget.Attach();
    SyncWidget();
   }
  };
  timer.Start();
 }
 void Quit(){
  if(rec.edge!=null)rec.edge.Allow(false);
  exiting=true;timer.Stop();rec.Stop();widget.Detach();tray.Visible=false;tray.Dispose();
  widget.Dispose();Close();Application.ExitThread();
 }
 void DrawWidget(Graphics graphics){
  Graphics old=g;g=graphics;
  g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
  g.ScaleTransform(scale,scale);g.Clear(C("f9faff"));
  g.DrawImage(logo,19,16,24,24);T("时迹",50,27,51,16,ink,true);
  Rect(rec.failed?Color.Red:rec.idle||rec.paused?C("d59a33"):C("10af83"),100,25,7,7,4);
  T(Trial.Enabled?"仅模拟":Status(),112,27,76,12,muted);
  T("展开  ↗",298,27,60,13,accent,true,1);
  for(int i=0;i<3;i++)Rect(muted,374+7*i,26,4,4,2);
  WidgetHours(Now);
  g=old;
 }
}
