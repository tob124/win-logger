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
  using(var p=new GraphicsPath()){
   int d=(int)(34*dpi);p.AddArc(0,0,d,d,180,90);p.AddArc(Width-d,0,d,d,270,90);
   p.AddArc(Width-d,Height-d,d,d,0,90);p.AddArc(0,Height-d,d,d,90,90);p.CloseFigure();Region=new Region(p);
  }
  MouseDown+=delegate(object o,MouseEventArgs e){
   if(e.Button!=MouseButtons.Left)return;
   if(e.Y<52*dpi&&e.X>=362*dpi){ContextMenuStrip.Show(this,e.Location);return;}
   if(e.Y>=52*dpi||e.Clicks>1||e.X>=294*dpi){Open();return;}
   ReleaseCapture();SendMessage(Handle,0xa1,(IntPtr)2,IntPtr.Zero);SavePosition();
  };
  MouseMove+=delegate(object o,MouseEventArgs e){Cursor=e.Y>=52*dpi||e.X>=362*dpi?Cursors.Hand:Cursors.SizeAll;};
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
 static System.Threading.EventWaitHandle wake;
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
  if(show){widget.Show();widget.Attach();widget.Invalidate();}else{widget.Detach();widget.Hide();}
 }
 void Pause(){
  rec.paused=!rec.paused;rec.Stop();rec.Tick();UpdateStatus();canvas.Invalidate();widget.Invalidate();
 }
 string Status(){return rec.failed?"保存失败":rec.paused?"已暂停":rec.idle?"空闲中":"记录中";}
 void UpdateStatus(){string s="时迹 · "+Status();if(tray.Text!=s)tray.Text=s;}
 void InitializeResident(){
  ShowInTaskbar=false;Icon=Logo(32);
  menu=new ContextMenuStrip{Font=new Font("Microsoft YaHei UI",10)};
  widget=new Widget(scale){Render=DrawWidget,SavePosition=SaveSettings,Open=OpenTimeline,ContextMenuStrip=menu,Icon=Icon};
  PositionWidget(false);
  menu.Items.Add("打开时间线",null,delegate{review=false;RefreshView();OpenTimeline();});
  menu.Items.Add("使用复盘",null,delegate{review=true;reportEnd=DateTime.Today;reportData=null;RefreshView();OpenTimeline();});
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
  var display=menu.Items.Add("显示桌面挂件",null,delegate{DisplayWidget(!showWidget);SaveSettings();}) as ToolStripMenuItem;
  menu.Items.Add("重置挂件位置",null,delegate{PositionWidget(true);DisplayWidget(true);SaveSettings();});
  menu.Items.Add(new ToolStripSeparator());
  var pause=menu.Items.Add("暂停记录",null,delegate{Pause();});
  var auto=menu.Items.Add("登录时自动启动",null,delegate{
   try{startup.SetEnabled(!startup.IsEnabled());}catch(Exception ex){MessageBox.Show("无法更改启动项。"+ex.Message);}
  }) as ToolStripMenuItem;
  menu.Items.Add(new ToolStripSeparator());
  menu.Items.Add("退出时迹",null,delegate{Quit();});
  menu.Opening+=delegate{
   display.Checked=showWidget;pause.Text=rec.paused?"继续记录":"暂停记录";
   try{auto.Checked=startup.IsEnabled();}catch{auto.Checked=false;}
  };
  tray=new NotifyIcon{Icon=Logo(32),Text="时迹",ContextMenuStrip=menu,Visible=true};
  tray.MouseClick+=delegate(object o,MouseEventArgs e){if(e.Button==MouseButtons.Left)OpenTimeline();};
  Resize+=delegate{if(WindowState==FormWindowState.Minimized)Hide();};
  FormClosing+=delegate(object o,FormClosingEventArgs e){
   if(!exiting&&e.CloseReason==CloseReason.UserClosing){e.Cancel=true;Hide();}
   else rec.Stop();
  };
  widget.FormClosing+=delegate(object o,FormClosingEventArgs e){
   if(!exiting&&e.CloseReason==CloseReason.UserClosing){e.Cancel=true;DisplayWidget(false);SaveSettings();}
   else rec.Stop();
  };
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
    if(ticks%2==0)widget.Invalidate();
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
  DateTime now=DateTime.Now;
  var begin=now.AddHours(-1);
  var data=(begin.Date<now.Date?rec.yesterday.Concat(rec.data):rec.data).Where(s=>s.b>begin&&s.b>s.a&&s.a<now).Select(s=>new Span(s.a<begin?begin:s.a,s.b>now?now:s.b,s.id)).ToList();
  foreach(var s in data)Tint(s.id);
  var rows=data.GroupBy(s=>s.id).OrderByDescending(r=>r.Sum(s=>s.Seconds)).ToList();
  g.DrawImage(logo,19,16,24,24);T("时迹",50,27,51,16,ink,true);
  Rect(rec.failed?Color.Red:rec.idle||rec.paused?C("d59a33"):C("10af83"),100,25,7,7,4);
  T(Status(),112,27,76,12,muted);
  T("展开  ↗",298,27,60,13,accent,true,1);
  for(int i=0;i<3;i++)Rect(muted,374+7*i,26,4,4,2);
  T("近 1 小时",18,69,74,13,muted);
  T(Dur(data.Sum(s=>s.Seconds)),95,67,172,22,ink,true);
  T(rows.Count+" 个应用",267,69,130,13,muted,false,2);
  Rect(C("e6eaf4"),20,93,376,19,4);
  Func<DateTime,int> pixel=t=>(int)Math.Round((t-begin).TotalSeconds/3600*376);
  foreach(var s in ActivityBlock.Project(data,3600.0/376,true)){
   int x=Math.Min(375,pixel(s.a));Rect(s.Mixed?C("8895af"):Tint(s.main),20+x,93,Math.Max(1,pixel(s.b)-x),19);
  }
  T(begin.ToString("HH:mm"),18,125,65,12,muted);
  T(now.AddMinutes(-30).ToString("HH:mm"),171,125,74,12,muted,false,1);
  T("现在",333,125,65,12,muted,false,2);
  int y=157;
  foreach(var row in rows.Take(3)){
   Rect(Tint(row.Key),20,y-5,10,10,4);T(Label(row.Key),37,y-1,135,13,ink,true);
   Rect(C("e7ebf4"),177,y-4,113,8,4);
   Rect(Tint(row.Key),177,y-4,Math.Max(3,(int)(113*row.Sum(s=>s.Seconds)/3600)),8,4);
   T(Dur(row.Sum(s=>s.Seconds)),291,y-1,107,13,ink,false,2);y+=36;
  }
  if(rows.Count==0)T("切换应用后，这里会显示使用时长",10,193,396,14,muted,false,1);
  g=old;
 }
}
