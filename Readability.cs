using System;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Diagnostics;
using System.Collections.Generic;
using System.Runtime.InteropServices;

// A projection only. Never edit the samples used by the log, totals or detail list.
sealed class ActivityBlock {
 public DateTime a,b;
 public Dictionary<string,double> time=new Dictionary<string,double>();
 public int count;
 public string main,band;
 public double Length {get{return (b-a).TotalSeconds;}}
 public ActivityBlock(Span s){a=s.a;b=s.b;time[s.id]=s.Seconds;main=s.id;count=1;}
 void Append(ActivityBlock next){
  b=next.b;count+=next.count;
  foreach(var p in next.time){
   double v;time.TryGetValue(p.Key,out v);time[p.Key]=v+p.Value;
   if(time[p.Key]>time[main])main=p.Key;
  }
 }
 public bool Mixed {get{return time.Count>1&&time[main]<Length*0.75;}}
 public static List<ActivityBlock> Project(List<Span> spans,double secondsPerPixel,bool smart,Func<Span,string> classification=null){
  if(!smart)return spans.Select(s=>new ActivityBlock(s){band=classification==null?null:classification(s)}).ToList();
  var runs=new List<ActivityBlock>();
  double tiny=Math.Min(180,secondsPerPixel*5);
  double bridge=Math.Max(1,Math.Min(30,secondsPerPixel*2));
  foreach(var s in spans){
   var part=new ActivityBlock(s){band=classification==null?null:classification(s)};
   // First join exact neighbours, including any split at a file boundary.
   if(runs.Count>0&&runs.Last().b==part.a&&runs.Last().main==part.main&&runs.Last().band==part.band)
    runs.Last().Append(part);
   else runs.Add(part);
   if(runs.Count<3)continue;
   int i=runs.Count-3;
   var left=runs[i];var gap=runs[i+1];var right=runs[i+2];
   if(left.b!=gap.a||gap.b!=right.a||gap.Length>bridge||left.main!=right.main||left.band!=right.band)continue;
   // Avoid labelling sustained rapid alternation as a single dominant app.
   if(left.time[left.main]+right.time[right.main] < (left.Length+gap.Length+right.Length)*0.75)continue;
   left.Append(gap);left.Append(right);runs.RemoveRange(i+1,2);
  }
  var blocks=new List<ActivityBlock>();
  bool burst=false;
  foreach(var part in runs){
   bool brief=part.Length<tiny;
   if(brief&&burst&&blocks.Last().b==part.a&&(blocks.Last().main!=part.main||blocks.Last().band==part.band))blocks.Last().Append(part);
   else blocks.Add(part);
   burst=brief;
  }
  return blocks;
 }
}

static class ProjectionTests {
 public static void Check(){
  var d=DateTime.Today;
  var data=new List<Span>{new Span(d,d.AddSeconds(20),"A"),new Span(d.AddSeconds(20),d.AddSeconds(21),"B"),new Span(d.AddSeconds(21),d.AddSeconds(60),"A")};
  var block=ActivityBlock.Project(data,0.1,true).Single();
  if(block.time["A"]!=59||block.time["B"]!=1||block.count!=3||block.Mixed)throw new Exception("Return");
  if(ActivityBlock.Project(data,6,false).Count!=3||data[0].Seconds!=20)throw new Exception("Raw");
  data[1].b=d.AddSeconds(24);data[2].a=data[1].b;
  if(ActivityBlock.Project(data,0.1,true).Count!=3||ActivityBlock.Project(data,6,true).Count!=1)throw new Exception("Zoom");
  data.RemoveAt(1);
  if(ActivityBlock.Project(data,50,true).Count!=2)throw new Exception("Idle");
  data.Clear();
  for(int i=0;i<9600;i++)data.Add(new Span(d.AddMilliseconds(i*750),d.AddMilliseconds((i+1)*750),i%2==0?"A":"B"));
  var sw=Stopwatch.StartNew();
  var dense=ActivityBlock.Project(data,10,true).Single();
  if(!dense.Mixed||dense.time["A"]!=3600||dense.time["B"]!=3600)throw new Exception("Dense");
  Console.WriteLine("9600 samples: {0:F2} ms, totals and gaps OK",sw.Elapsed.TotalMilliseconds);
 }
}

partial class Timeline {
 bool smart=true;
 static readonly int[] values={Hourly,15,60,120,240,0};
 static readonly string[] labels={"分时","15 分钟","1 小时","2 小时","4 小时","全天"};
 int segmentWidth,segmentLeft;
 Timer motion=new Timer{Interval=15};
 Stopwatch clock=new Stopwatch();
 double sourceIndex,targetIndex;
 [DllImport("user32.dll")]static extern bool SystemParametersInfo(uint action,uint param,out int value,uint flags);
 double Pill(){
  double t=Math.Min(1,clock.Elapsed.TotalMilliseconds/165);
  return targetIndex+(sourceIndex-targetIndex)*Math.Pow(1-t,3);
 }
 void ChangeRange(int next){
  int enabled;
  sourceIndex=motion.Enabled?Pill():Array.IndexOf(values,range);
  targetIndex=Array.IndexOf(values,next);
  motion.Stop();clock.Restart();
  if(sourceIndex>=0&&targetIndex>=0&&sourceIndex!=targetIndex&&SystemParametersInfo(0x1042,0,out enabled,0)&&enabled!=0)motion.Start();
  range=next;filter="";
  if(next>0){chosen=Today;followToday=true;}
  if(next==Hourly){followToday=chosen==Today;earlier=false;}
  RefreshView();
 }
 void PaintRange(bool bind){
  int selected=Array.IndexOf(values,range);
  Rect(C("e7ebf3"),segmentLeft-3,88,segmentWidth*values.Length+6,40,11);
  if(selected>=0){
   int pos=segmentLeft+(int)Math.Round(segmentWidth*(motion.Enabled?Pill():selected));
   Rect(C("d8dfea"),pos,93,segmentWidth,34,8);
   Rect(white,pos,91,segmentWidth,34,8);
  }
  for(int i=0;i<values.Length;i++){
   int v=values[i],x=segmentLeft+i*segmentWidth;
   T(labels[i],x,107,segmentWidth,13,range==v?accent:muted,true,1);
   if(bind)HitBox(x,91,segmentWidth,34,delegate{ChangeRange(v);},v==Hourly?"按自然小时查看":v==0?"所选日期全天":"最近 "+labels[i]);
  }
 }
 Rectangle RangeBox(){return Rectangle.Ceiling(new RectangleF((segmentLeft-5)*scale,86*scale,(segmentWidth*values.Length+10)*scale,44*scale));}
 Bitmap frozen;
 void ReleaseChart(){
  if(frozen!=null){frozen.Dispose();frozen=null;}
 }
 void FreezeChart(){
  ReleaseChart();
  if(canvas.Width<=0||chartBottom<=0)return;
  // Cache just the visible upper chart while scrubbing, never the long event list.
  if(chartBottom*scale>3500)return;
  frozen=new Bitmap(canvas.Width,Math.Min(canvas.Height,(int)(chartBottom*scale)+2));
  using(var picture=Graphics.FromImage(frozen)){
   picture.Clear(BackColor);Draw(picture,canvas.Width);
  }
 }
 void PaintFrame(object sender,PaintEventArgs e){
  if(drag>=0&&frozen!=null&&e.ClipRectangle.Bottom<=frozen.Height){
   g=e.Graphics;g.DrawImageUnscaled(frozen,0,0);g.ScaleTransform(scale,scale);
   Rect(Color.FromArgb(46,accent),Math.Min(drag,cur),203,Math.Abs(cur-drag),chartBottom-203);
   return;
  }
  if(segmentWidth>0&&RangeBox().Contains(e.ClipRectangle)){
   g=e.Graphics;g.ScaleTransform(scale,scale);g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
   g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;PaintRange(false);
  }else Draw(e.Graphics,canvas.Width);
 }
 string BlockHint(ActivityBlock p){
  string time=p.a.ToString("HH:mm:ss")+" – "+p.b.ToString("HH:mm:ss");
  if(p.count==1)return Label(p.main)+"   "+time+"   "+Dur(p.Length);
  return time+"   "+p.count+" 段原始记录"+Environment.NewLine+
   string.Join("  ·  ",p.time.OrderByDescending(v=>v.Value).Take(4).Select(v=>Label(v.Key)+" "+Dur(v.Value)))+
   (p.time.Count>4?" 等":"");
 }
 void DrawBlocks(List<ActivityBlock> blocks,Dictionary<string,int> lanes,List<Span> samples){
  foreach(var p in blocks){
   int x=Math.Min(R-1,X(p.a)),w=Math.Max(1,X(p.b)-x);
   string hint=BlockHint(p);
   Color c=p.Mixed?C("64728c"):filter==""||filter==p.main?Track(p.main,p.band):C("c6d0e0");
   Rect(c,x,206,w,30);
   if(p.Mixed&&w>42)T(w>65?"频繁切换":"切换",x,220,w,12,white,true,1);
   HitBox(x,206,w,30,p.Mixed?(Action)null:delegate{filter=filter==p.main?"":p.main;},hint);

   foreach(var item in p.time){
    string id=item.Key;
    int y=lanes[id];
    bool strong=!p.Mixed&&id==p.main;
    int h=strong?22:Math.Max(3,(int)Math.Round(20*item.Value/p.Length));
    Color color=filter==""||filter==id?Track(id,id==p.main?p.band:null):C("c6d0e0");
    if(!strong)color=Color.FromArgb(155,color);
    if((!strong&&!p.Mixed)||(smart&&filter==id))continue;
    Rect(color,x,y+26-h/2,w,h,Math.Min(5,w/3));
    HitBox(x,y+10,w,32,delegate{filter=filter==id?"":id;},hint);
   }
  }
  // Filtering restores the precise position of every selected excursion.
  if(smart&&filter!=""&&lanes.ContainsKey(filter)){
   int y=lanes[filter];
   foreach(var s in samples.Where(v=>v.id==filter)){
    int x=Math.Min(R-1,X(s.a)),w=Math.Max(1,X(s.b)-x);
    Rect(Track(filter,Band(s)),x,y+15,w,22,Math.Min(5,w/3));
    HitBox(x,y+10,w,32,delegate{filter="";},BlockHint(new ActivityBlock(s)));
   }
  }
 }
}
