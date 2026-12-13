using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

class Span {
 public DateTime a,b; public string id,site,page;
 public Span(DateTime x,DateTime y,string n,string domain="",string tab=""){a=x;b=y;id=n;site=domain;page=tab;}
 public double Seconds {get{return (b-a).TotalSeconds;}}
}
partial class Recorder {
 [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out int pid);
 [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref Input info);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr h,int flags,StringBuilder name,ref int size);
 [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(int access,bool inherit,int pid);
 [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
 struct Input {public uint size,time;}
 public static string dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ShijiTimeline");
 public Dictionary<string,Bitmap> icons=new Dictionary<string,Bitmap>();
 public List<Span> data=new List<Span>();
 public DateTime day; public List<Span> yesterday=new List<Span>();
 public bool paused,failed,idle;
 Span current;
 DateTime saved,last;
 int previous=-1;
 string app;public bool Probe(){return Foreground()!=null;}
 public Store store=new Store();
 public EdgeLink edge;
 int pending;
 public Recorder(){store.Import();}
 public List<Span> Read(DateTime dayToRead){return store.Read(dayToRead);}
 public void Save(){
  if(data.Count==0)return;
  try{
   store.Write(data.Skip(pending));
   pending=Math.Max(0,data.Count-1);
   failed=false;saved=DateTime.Now;
  }catch(IOException){failed=true;}
 }
 string Foreground(){
  int pid;GetWindowThreadProcessId(GetForegroundWindow(),out pid);
  if(pid<=0)return null;
  if(pid==previous)return app;
  string name;
  try{using(var p=Process.GetProcessById(pid))name=p.ProcessName.ToLowerInvariant();}catch{return null;}
  if(name=="lockapp"||name=="logonui"||name=="screensaver")return null;
  if(!icons.ContainsKey(name)){
   IntPtr h=OpenProcess(4096,false,pid);
   if(h!=IntPtr.Zero)try{
    int len=2048;var path=new StringBuilder(len);
    if(QueryFullProcessImageName(h,0,path,ref len))using(var icon=Icon.ExtractAssociatedIcon(path.ToString()))if(icon!=null)icons[name]=icon.ToBitmap();
   }catch{}finally{CloseHandle(h);}
  }
  previous=pid;return app=name;
 }
 public void Stop(){current=null;Save();}
 public void Tick(){
  var now=DateTime.Now;
  if(paused)BeginDay(now);
  if(edge!=null)edge.Allow(!paused);
  if(paused)return;
  var input=new Input{size=8};
  idle=GetLastInputInfo(ref input)&&unchecked((uint)Environment.TickCount-input.time)>=300000;
  string name=idle?null:Foreground();
  var tab=name=="msedge"&&edge!=null?edge.Read():null;
  Sample(now,name,tab==null?"":tab.site,tab==null?"":tab.page);
 }
 public void Sample(DateTime now,string name,string site="",string page=""){
  Rollover(now);if(day!=now.Date)return;
  if(current!=null){
   if(now<last||(now-last).TotalSeconds>3)Stop();
   else {current.b=now;if(name!=current.id||site!=current.site||page!=current.page)Stop();}
  }
  if(name!=null&&current==null){current=new Span(now,now,name,site,page);data.Add(current);}
  if((now-saved).TotalSeconds>=10&&current!=null)Save();
  last=now;
 }
}
class Surface:Control{
#if TRIAL
 public void PressAt(int x,int y){
  var e=new MouseEventArgs(MouseButtons.Left,1,x,y,0);
  OnMouseDown(e);OnMouseUp(e);
 }
#endif
 public Surface(){DoubleBuffered=true;ResizeRedraw=true;}
}
partial class Timeline:Form{
 Recorder rec=new Recorder();
 Surface canvas=new Surface();
 Panel scroll=new Panel{Dock=DockStyle.Fill,AutoScroll=true};
 Timer timer=new Timer{Interval=750};
 ToolTip tip=new ToolTip{ShowAlways=true,AutoPopDelay=12000};
 bool demo;
 DateTime chosen=DateTime.Today,start,end,from,to;
 int range=Hourly;
 string filter="";
 List<Span> history;
 Graphics g;
 float scale;
 int W,L,R;
 Color ink=C("19253b"),muted=C("637089"),accent=C("5249d8"),line=C("e4e9f1"),white=Color.White;
 static Color C(string h){return ColorTranslator.FromHtml("#"+h);}
 Dictionary<string,string> names=new Dictionary<string,string>{
 {"chrome","Google Chrome"},{"msedge","Microsoft Edge"},{"code","VS Code"},{"wechat","微信"},{"weixin","微信"},{"explorer","文件资源管理器"},{"winword","Word"},{"excel","Excel"},{"powerpnt","PowerPoint"},{"notepad","记事本"},{"codex","Codex"},{"windowsterminal","终端"},{"shiji","时迹"},{"时迹","时迹"},{"cloudmusic","网易云音乐"},{"qq","QQ"},{"obsidian","Obsidian"},{"figma","Figma"},{"slack","Slack"},{"wps","WPS Office"},{"firefox","Firefox"},{"devenv","Visual Studio"}
 };
 Swatches palette;
 string Label(string n){return names.ContainsKey(n)?names[n]:char.ToUpper(n[0])+n.Substring(1);}
 Color Tint(string n){Bitmap bmp;rec.icons.TryGetValue(n,out bmp);return palette.Get(n,bmp);}
 class Hit {public Rectangle box;public Action action;public string hint;}
 List<Hit> hits=new List<Hit>();
 void HitBox(int x,int y,int w,int h,Action a,string hint=""){hits.Add(new Hit{box=new Rectangle(x,y,w,h),action=a,hint=hint});}
 Point Pos(MouseEventArgs e){return new Point((int)(e.X/scale),(int)(e.Y/scale));}
 Hit At(Point p){return hits.LastOrDefault(h=>h.box.Contains(p));}
 int drag=-1,cur,chartBottom,detailPage;string detailKey="";
 string shown="";
 void RefreshView(){scroll.AutoScrollPosition=Point.Empty;canvas.Invalidate();}
 public Timeline(bool preview){
  if(Trial.Enabled){Trial.Load(rec);chosen=Today;}
  palette=new Swatches(rec.store);
  Text="时迹 · 应用时间线";BackColor=C("f4f6fa");StartPosition=FormStartPosition.CenterScreen;
  using(Graphics gr=CreateGraphics())scale=preview?1:gr.DpiX/96f;
  MinimumSize=new Size((int)(760*scale),(int)(520*scale));
  ClientSize=new Size(Math.Min((int)(1140*scale),Screen.PrimaryScreen.WorkingArea.Width-36),Math.Min((int)(820*scale),Screen.PrimaryScreen.WorkingArea.Height-60));
  Controls.Add(scroll);canvas.Size=scroll.ClientSize;scroll.Controls.Add(canvas);scroll.Scroll+=delegate{canvas.Invalidate();};
  scroll.ClientSizeChanged+=delegate{canvas.Width=scroll.ClientSize.Width;};
  canvas.Paint+=PaintFrame;
  motion.Tick+=delegate{
   if(clock.ElapsedMilliseconds>=165||!Visible)motion.Stop();
   canvas.Invalidate(RangeBox());
  };
  Disposed+=delegate{motion.Dispose();ReleaseChart();if(rec.edge!=null)rec.edge.Dispose();rec.store.Dispose();};
  canvas.MouseCaptureChanged+=delegate{if(!canvas.Capture&&drag>=0){drag=-1;ReleaseChart();canvas.Invalidate();}};
  canvas.MouseDown+=delegate(object o,MouseEventArgs e){
   Point p=Pos(e);if(e.Button==MouseButtons.Right){RulesAt(p,e.Location);return;}if(e.Button==MouseButtons.Left&&p.X>=L&&p.X<=R&&p.Y>=207&&p.Y<chartBottom){motion.Stop();FreezeChart();drag=cur=p.X;canvas.Capture=true;}
  };
  canvas.MouseMove+=delegate(object o,MouseEventArgs e){
   var p=Pos(e);var h=At(p);
   if(drag>=0){int next=Math.Max(L,Math.Min(R,p.X));if(next!=cur){
    var dirty=Rectangle.Ceiling(new RectangleF((Math.Min(cur,next)-1)*scale,202*scale,(Math.Abs(next-cur)+2)*scale,(chartBottom-202)*scale));
    cur=next;canvas.Invalidate(dirty);
   }}
   canvas.Cursor=drag>=0?Cursors.Cross:h!=null&&h.action!=null?Cursors.Hand:p.X>=L&&p.X<=R&&p.Y>=207&&p.Y<chartBottom?Cursors.Cross:Cursors.Default;
   string msg=drag>=0||h==null?"":h.hint;
   if(msg!=shown){tip.Hide(canvas);shown=msg;if(msg!="")tip.Show(msg,canvas,e.X+10,e.Y+19,12000);}
  };
  canvas.MouseUp+=delegate(object o,MouseEventArgs e){
   if(e.Button!=MouseButtons.Left)return;
   int a=drag;drag=-1;ReleaseChart();canvas.Capture=false;
   if(a>=0&&Math.Abs(cur-a)>5){
    from=Moment(Math.Min(a,cur));to=Moment(Math.Max(a,cur));motion.Stop();range=-1;RefreshView();return;
   }
   var h=At(Pos(e));if(h!=null&&h.action!=null)h.action();canvas.Invalidate();
  };
  canvas.MouseLeave+=delegate{shown="";tip.Hide(canvas);};
  if(preview)return;
  InitializeResident();

 }
 DateTime Moment(int x){return start.AddSeconds((end-start).TotalSeconds*(x-L)/(R-L));}
 int X(DateTime t){return L+(int)Math.Round((t-start).TotalSeconds*(R-L)/(end-start).TotalSeconds);}
 void Rect(Color c,int x,int y,int w,int h,int r=0){
  if(w<1||h<1)return;
  using(var b=new SolidBrush(c)){
   int d=Math.Min(2*r,Math.Min(w,h));if(d<2){g.FillRectangle(b,x,y,w,h);return;}
   using(var p=new GraphicsPath()){p.AddArc(x,y,d,d,180,90);p.AddArc(x+w-d,y,d,d,270,90);p.AddArc(x+w-d,y+h-d,d,d,0,90);p.AddArc(x,y+h-d,d,d,90,90);p.CloseFigure();g.FillPath(b,p);}
  }
 }
 void T(string s,int x,int y,int w,int size,Color c,bool bold=false,int align=0,string face="Microsoft YaHei UI"){
  using(var f=new Font(face,size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
  using(var b=new SolidBrush(c))using(var fmt=new StringFormat{LineAlignment=StringAlignment.Center,Alignment=(StringAlignment)align,FormatFlags=StringFormatFlags.NoWrap,Trimming=StringTrimming.EllipsisCharacter})
   g.DrawString(s,f,b,new RectangleF(x,y-size,w,size*2+1),fmt);
 }
 void Button(string title,int x,int y,int w,Action a,bool active=false,string hint=""){
  Rect(active?accent:white,x,y,w,34,8);T(title,x,y+16,w,13,active?white:ink,true,1);HitBox(x,y,w,34,a,hint);
 }
 static string Dur(double sec){
  if(sec>0&&sec<1)return "<1 秒";int n=(int)sec;if(n<60)return n+" 秒";
  return n>=3600?n/3600+" 小时 "+n/60%60+" 分":n/60+" 分 "+n%60+" 秒";
 }
 void DateSelect(DateTime d){
  chosen=d.Date;followToday=chosen==Today;earlier=false;motion.Stop();range=Hourly;filter="";history=chosen==rec.day?null:rec.Read(chosen);RefreshView();
 }
 void Calendar(){
  var cal=new MonthCalendar{MaxSelectionCount=1,MaxDate=Today};cal.SetDate(chosen);
  var menu=new ToolStripDropDown();menu.Items.Add(new ToolStripControlHost(cal));cal.DateSelected+=delegate{menu.Close();DateSelect(cal.SelectionStart);};
  menu.Show(canvas,new Point((int)(70*scale),(int)(130*scale)));
 }
 List<Span> Example(DateTime now){
  var result=new List<Span>();DateTime p=now.AddHours(-5);
  string[] ids={"msedge","code","weixin","explorer","figma","obsidian"};
  int[] order={0,1,0,2,1,-1,3,1,0,4,2,4,5,0,1,2,1,0};
  int[] mins={3,9,2,1,7,4,1,6,3,5,1,4,3,2,5,1,2,1};
  for(int k=0;k<5;k++)for(int i=0;i<order.Length;i++){var q=p.AddMinutes(mins[i]);if(i==1){
    for(int m=0;m<9;m++){
     var t=p.AddMinutes(m);
     result.Add(new Span(t,t.AddSeconds(31),"code"));
     result.Add(new Span(t.AddSeconds(31),t.AddSeconds(31.75),"msedge"));
     result.Add(new Span(t.AddSeconds(31.75),t.AddMinutes(1),"code"));
    }
   }else if(i==7){
    for(int n=0;n<60;n++)result.Add(new Span(p.AddSeconds(n*6),p.AddSeconds(n*6+6),n%2==0?"code":"msedge"));
   }else if(order[i]>=0)result.Add(new Span(p,q,ids[order[i]]));p=q;}
  return result;
 }
 void Badge(string id,int x,int y){
  Bitmap icon;if(rec.icons.TryGetValue(id,out icon)&&icon!=null){g.DrawImage(icon,new Rectangle(x,y,22,22));return;}
  Rect(Tint(id),x,y,22,22,6);T(Label(id).Substring(0,1),x,y+10,22,13,white,true,1);
 }
 void Draw(Graphics gr,int width){
  g=gr;g.ScaleTransform(scale,scale);g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
  W=(int)(width/scale);hits.Clear();int pad=W<900?20:40;
  L=pad+(W<900?178:218);R=W-pad-132;
  var now=demo?Today.AddHours(16):Now;
  if(range==Hourly&&followToday&&chosen!=now.Date){chosen=now.Date;earlier=false;history=null;filter="";scroll.AutoScrollPosition=Point.Empty;}
  if(range==Hourly){start=chosen;end=chosen==now.Date?now:chosen.AddDays(1);}
  else if(range>0){chosen=now.Date;end=now;start=end.AddMinutes(-range);}
  else if(range==0){start=chosen;end=start.AddDays(1);}
  else{start=from;end=to;}
  IEnumerable<Span> raw=demo?Example(now):chosen==rec.day?rec.data:history??rec.Read(chosen);
  if(!demo&&start.Date<chosen)raw=(chosen==rec.day?rec.yesterday:rec.Read(start.Date)).Concat(raw);
  var spans=HourSlice.Clip(raw,start,end);
  if(demo)DemoSites(spans);
  foreach(var s in spans)Tint(s.id);
  var rows=spans.GroupBy(s=>s.id).OrderByDescending(row=>row.Sum(s=>s.Seconds)).ToList();
  int count=rows.Count;
  if(!rows.Any(r=>r.Key==filter))filter="";
  ruleHits.Clear();
  Rect(white,0,0,W,66);Rect(line,0,65,W,1);
  g.DrawImage(logo,pad,16,34,34);

  T("时迹",pad+44,32,64,21,ink,true);
  Rect(line,pad+106,23,1,20);T(review?"使用复盘":"应用时间线",pad+124,32,110,15,muted);
  int right=W-pad;
  if(Trial.Enabled)TrialControls(right);else{
  Button(demo?"返回记录":"查看示例",right-90,16,90,delegate{motion.Stop();demo=!demo;reportData=null;reportEnd=DateTime.Today;siteChoice="";range=Hourly;followToday=true;earlier=false;chosen=Today;filter="";RefreshView();},demo);
  if(!demo){
   Button(rec.paused?"继续记录":"暂停记录",right-194,16,92,delegate{Pause();},rec.paused);
   Rect(line,right-98,24,1,18);
  }
  string state=demo?"示例数据":rec.failed?"保存失败":rec.paused?"已暂停":rec.idle?"空闲中":"记录中";
  int sx=right-(demo?187:292);
  Rect(rec.failed?Color.Red:demo||rec.paused||rec.idle?C("e4a231"):C("12aa79"),sx,29,8,8,4);T(state,sx+15,32,80,13,muted);
  HitBox(sx,15,95,34,null,demo?"示例仅用于预览，真实记录状态不变":"前台活动仅保存在本机，连续 5 分钟无操作后暂停计时");
  }
  Button(review?"返回时间线":"使用复盘",pad+232,16,92,delegate{review=!review;reportEnd=chosen;motion.Stop();reportData=null;RefreshView();},review);
  if(review){DrawReport(pad,right);return;}
  if(W>=(Trial.Enabled?900:850))Button(new[]{"应用配色","分类配色","任务配色"}[colorMode]+" ▾",pad+332,16,92,PickColorMode);
  if(!demo)Button("‹",pad,91,34,delegate{DateSelect(chosen.AddDays(-1));},false,"上一天");
  int dx=pad+(demo?0:43);
  T((chosen==Today?"今天  ":"")+chosen.ToString("M月d日 ddd",new System.Globalization.CultureInfo("zh-CN")),dx,106,181,18,ink,true);
  if(!demo){HitBox(dx,88,173,40,Calendar,"选择日期");if(chosen<Today)Button("›",dx+178,91,34,delegate{DateSelect(chosen.AddDays(1));});}
  segmentWidth=W<900?61:75;segmentLeft=right-segmentWidth*values.Length-3;
  PaintRange(true);
  if(range==Hourly){DrawHours(now,spans,pad,right);return;}
  var blocks=ActivityBlock.Project(spans,(end-start).TotalSeconds/(R-L),smart,Band);
  var lanes=new Dictionary<string,int>();
  var visibleIds=new HashSet<string>();
  foreach(var block in blocks){
   if(block.Mixed)visibleIds.UnionWith(block.time.Keys);else visibleIds.Add(block.main);
  }
  chartBottom=306+Math.Max(1,count)*53;
  int bottom=count==0?437:chartBottom+10;
  Rect(white,pad,150,W-2*pad,bottom-150,17);
  int left=pad+22;
  T("前台使用时长",left,178,L-left,13,muted);
  T(Dur(spans.Sum(s=>s.Seconds)),left,215,L-left-4,W<900?19:23,ink,true);
  T(start.ToString("HH:mm:ss")+" – "+end.ToString("HH:mm:ss"),L,178,186,15,ink,true,0,"Segoe UI");
  string modeHint=smart?"简明视图 · 连接短暂切换，灰色表示频繁切换。细线表示各应用所占比例。点击查看原始记录":"原始视图 · 每段独立绘制。点击切回简明视图";
  T(smart&&filter!=""?"选中行显示原始片段":blocks.Any(p=>p.Mixed)?"灰色为频繁切换 · 拖选放大":range==-1?"已放大 · 选时段还原":"拖选时间段放大",L+160,178,R-L-160,12,muted,false,2);
  Rect(smart?C("edebff"):C("edf0f6"),R+22,164,90,29,8);
  T(smart?"简明视图":"原始视图",R+22,178,90,13,smart?accent:ink,true,1);
  HitBox(R+22,164,90,29,delegate{smart=!smart;},modeHint);
  Rect(C("edf0f6"),L,206,R-L,30,4);
  T(count+" 个应用",R+6,220,right-R-26,14,ink,true,2);
  int ticks=range==15?(R-L>520?5:3):range==240?(R-L>550?8:4):R-L>480?6:4;
  for(int j=0;j<=ticks;j++){
   int xx=L+(R-L)*j/ticks;DateTime t=start.AddSeconds((end-start).TotalSeconds*j/ticks);
   Rect(line,xx,241,1,5);
   T(t.ToString((end-start).TotalMinutes<10?"HH:mm:ss":"HH:mm"),xx-34,258,68,12,muted,false,1,"Segoe UI");
  }
  Rect(line,pad,279,W-2*pad,1);
  T(new[]{"应用","应用 · 分类配色","应用 · "+Scenario+"任务配色"}[colorMode],left,294,150,12,muted);
  HitBox(left,281,150,25,PickColorMode,"选择轨道配色");T("累计时长",R,294,right-R-20,12,muted,false,2);
  if(count>0)for(int j=0;j<=ticks;j++)Rect(C("eef1f6"),L+(R-L)*j/ticks,307,1,chartBottom-314);
  int y=306;
  foreach(var row in rows){
   string id=row.Key;bool selected=filter==id;
   Action choose=delegate{filter=filter==id?"":id;};
   if(selected)Rect(C("f0efff"),pad+6,y,right-pad-12,51,9);
   RuleHit(id,left,y,L-left,50);
   Badge(id,left,y+15);T(Label(id)+(id=="msedge"?"  ›":""),left+31,y+25,L-left-37,14,ink,true);
   T(Dur(row.Sum(s=>s.Seconds)),R+5,y+25,right-R-25,13,ink,true,2);
   HitBox(left,y,L-left,50,choose,Label(id)+" · "+row.Count()+" 段，点击查看明细，右键设置颜色与分类");
   Rect(C("f3f5f9"),L,y+16,R-L,20,5);
   if(!visibleIds.Contains(id)&&!selected)T("短暂切换 · 点应用查看",L+8,y+25,R-L-16,12,muted);
   lanes[id]=y;
   y+=53;
  }
  DrawBlocks(blocks,lanes,spans);
  if(count==0){
   T("这个时段还没有记录",pad,348,right-pad,18,ink,true,1);
   T(Trial.Enabled?"试用版只显示模拟数据。点「分时」回到小时列表。":chosen==Today?"打开其他应用片刻，再回来查看。时迹从启动时开始记录。":"可点击日期选择其他天。",pad,386,right-pad,14,muted,false,1);
  }
  if(colorMode!=0)DrawLegend(left,L,R);
  if(drag>=0)Rect(Color.FromArgb(46,accent),Math.Min(drag,cur),203,Math.Abs(drag-cur),chartBottom-203);
  y=bottom+38;
  if(filter=="msedge")y=EdgeDetails(spans,pad,right,y);
  var details=spans.Where(s=>filter==""||s.id==filter).Reverse().ToList();
  if(details.Count>0){
   T("原始明细",pad,y,94,18,ink,true);T(details.Count+" 段 · 最近在前",pad+96,y,150,13,muted);
   if(filter!="")Button(Label(filter)+"  ×",right-170,y-17,170,delegate{filter="";},true);
   string key=filter+"|"+range+"|"+chosen.Ticks+"|"+demo;
   if(detailKey!=key){detailPage=0;detailKey=key;}
   if(details.Count>100){
    int pages=(details.Count+99)/100;
    detailPage=Math.Min(pages-1,detailPage);
    if(detailPage>0)Button("‹",pad+255,y-17,35,delegate{detailPage--;});
    T((detailPage+1)+" / "+pages,pad+291,y,90,13,muted,false,1);
    if(detailPage<pages-1)Button("›",pad+382,y-17,35,delegate{detailPage++;});
    details=details.Skip(detailPage*100).Take(100).ToList();
   }
   y+=30;
   int offset=-scroll.AutoScrollPosition.Y;
   int first=Math.Max(0,(int)((offset/scale-y)/46)-1);
   int limit=Math.Min(details.Count,first+(int)(ClientSize.Height/scale/46)+5);
   for(int i=first;i<limit;i++){
    int top=y+i*46;var s=details[i];Rect(white,pad,top,right-pad,45,5);
    Rect(Tint(s.id),left,top+15,4,16,2);T(s.site==""?Label(s.id):s.site,left+13,top+22,L-left-16,14,ink,true);
    if(s.site!="")HitBox(left,top,L-left,45,null,s.site+"  "+s.page);
    T(s.a.ToString("HH:mm:ss")+"   –   "+s.b.ToString("HH:mm:ss"),L,top+22,R-L,14,muted,false,0,"Segoe UI");
    T(Dur(s.Seconds),R,top+22,right-R-20,13,ink,false,2);
   }
   y+=details.Count*46+24;
  }
  T(Trial.Enabled?"仅模拟 · 不采集前台应用 · 关闭主窗口退出试用":"仅保存在本机    ·    连续 5 分钟无操作后停止计时    ·    关闭窗口后继续记录，右键托盘图标可退出",pad,y,W-2*pad,12,muted,false,1);
  int height=(int)((y+34)*scale);if(canvas.Height!=height)canvas.Height=height;
 }
 [DllImport("user32.dll")]static extern bool SetProcessDPIAware();
 [STAThread]static void Main(string[] args){
#if TRIAL
  TrialMain(args);return;
#else
  if(args.Length>0&&args[0].StartsWith("chrome-extension://")){
   try{EdgeLink.Host(args[0]);}catch{}return;
  }
  SetProcessDPIAware();Application.EnableVisualStyles();
  if(args.Contains("--smoke")){
   Recorder.dir=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString());
   var f=new Timeline(false);
   var check=new Timer{Interval=900};
   int stage=0;
   check.Tick+=delegate{
    stage++;
    if(stage==1){
     Console.WriteLine("Tray={0}, widget={1}, owner={2}, taskbar={3}, timeline={4}",f.tray.Visible,f.widget.Visible,Shiji.NativeWindow.GetOwner(f.widget.Handle)==Shiji.NativeWindow.GetDesktopOwner(),f.widget.ShowInTaskbar||f.ShowInTaskbar,f.Visible);
     f.OpenTimeline();f.ChangeRange(120);
    }else if(stage==2){
     Console.WriteLine("Expanded={0}",f.Visible);f.Close();f.DisplayWidget(false);f.Pause();
    }else if(stage==3){
     Console.WriteLine("Hidden={0}, paused={1}",!f.Visible&&!f.widget.Visible,f.rec.paused);
     f.Pause();f.DisplayWidget(true);f.review=true;f.OpenTimeline();
    }else if(stage==4){
     Console.WriteLine("Restored={0}, recording={1}",f.widget.Visible&&f.Visible,!f.rec.paused&&f.rec.data.Count>0);
     if(f.reportData==null||f.range!=120)throw new Exception("review");
     check.Stop();f.Quit();
    }
   };
   check.Start();Application.Run();return;
  }
  if(args.Length>0&&args[0]=="test"){
   Recorder.dir=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString());
   ProjectionTests.Check();EdgeLink.Test();ReviewTests.Run();var r=new Recorder();var d=DateTime.Today;r.day=d;
   for(int i=0;i<11;i++)r.Sample(d.AddSeconds(i),i<5?"a":"b");
   r.Sample(d.AddSeconds(90),"b");r.Stop();
   if(r.Read(d).Sum(s=>s.Seconds)!=10||r.Read(d).Count!=2)throw new Exception("storage");
   HourChecks.Run();
   using(var f=new Timeline(true))using(var b=new Bitmap(1100,850))using(var gr=Graphics.FromImage(b)){
    Console.WriteLine("Surface: "+f.canvas.Size);f.rec.data=f.Example(DateTime.Now);
    using(var mini=new Bitmap(416,264))using(var mg=Graphics.FromImage(mini)){f.DrawWidget(mg);mini.Save("widget.png");}
    f.demo=true;f.range=60;gr.Clear(f.BackColor);f.Draw(gr,b.Width);b.Save("preview.png");using(var section=b.Clone(new Rectangle(36,146,1028,265),b.PixelFormat))section.Save("simple-view.png");gr.ResetTransform();
    f.smart=false;gr.Clear(f.BackColor);f.Draw(gr,b.Width);b.Save("raw.png");using(var section=b.Clone(new Rectangle(36,146,1028,265),b.PixelFormat))section.Save("raw-view.png");gr.ResetTransform();f.smart=true;
    f.range=120;gr.Clear(f.BackColor);f.Draw(gr,b.Width);b.Save("two-hours.png");gr.ResetTransform();f.range=60;gr.Clear(f.BackColor);f.Draw(gr,734);using(var crop=b.Clone(new Rectangle(0,0,734,420),b.PixelFormat))crop.Save("small.png");
    f.review=true;
    using(var report=new Bitmap(1100,1660))using(var pg=Graphics.FromImage(report)){pg.Clear(f.BackColor);f.Draw(pg,1100);report.Save("review.png");
    pg.ResetTransform();pg.Clear(f.BackColor);f.Draw(pg,734);using(var crop=report.Clone(new Rectangle(0,0,734,770),report.PixelFormat))crop.Save("compact.png");}
    f.review=false;f.filter="msedge";f.siteChoice="github.com";
    using(var report=new Bitmap(1100,1100))using(var pg=Graphics.FromImage(report)){pg.Clear(f.BackColor);f.Draw(pg,1100);report.Save("edge.png");}
   }
   return;
  }
  bool created;using(var mutex=new System.Threading.Mutex(true,"Local\\ShijiTimelineSingle",out created)){
   using(wake=new System.Threading.EventWaitHandle(false,System.Threading.EventResetMode.AutoReset,"Local\\ShijiShow")){
    if(!created){wake.Set();return;}
    using(var f=new Timeline(false)){
     if(args.Contains("--enable-startup")){
      try{f.startup.SetEnabled(true);}catch(Exception ex){MessageBox.Show(ex.Message);}
     }
     if(args.Contains("--open"))f.OpenTimeline();
     Application.Run();
    }
   }
  }
#endif
 }
}
