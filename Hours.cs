using System;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

sealed class HourSlice {
 public readonly DateTime start;
 public readonly List<Span> items;
 public double Total {get{return items.Sum(s=>s.Seconds);}}
 public static DateTime Floor(DateTime t){return t.Date.AddHours(t.Hour);}
 public static List<Span> Clip(IEnumerable<Span> source,DateTime start,DateTime end){
  return source.Where(s=>s.b>start&&s.a<end&&s.b>s.a&&end>start)
   .Select(s=>new Span(s.a<start?start:s.a,s.b>end?end:s.b,s.id,s.site,s.page)).ToList();
 }
 public HourSlice(DateTime t,List<Span> data){start=t;items=data;}
 // Half-open [start,end) intervals. A new empty row exists even at hh:00:00.
 public static List<HourSlice> Build(IEnumerable<Span> source,DateTime first,DateTime last,DateTime now){
  var rows=new List<HourSlice>();
  for(var t=first;t<=last;t=t.AddHours(1))rows.Add(new HourSlice(t,new List<Span>()));
  var end=last.AddHours(1);
  foreach(var s in Clip(source,first,now<end?now:end)){
   var a=s.a;
   while(a<s.b){
    int slot=(int)((a-first).Ticks/TimeSpan.TicksPerHour);
    var row=rows[slot];var b=row.start.AddHours(1);
    if(s.b<b)b=s.b;
    row.items.Add(new Span(a,b,s.id,s.site,s.page));a=b;
   }
  }
  return rows;
 }
}

partial class Recorder {
 public DateTime firstHour;
 public void BeginDay(DateTime now){
  if(day==now.Date)return;
  Stop();if(failed)return;
  pending=0;yesterday=Read(now.Date.AddDays(-1));data=Read(now.Date);day=now.Date;
  if(firstHour==default(DateTime)){
   long stamp;
   if(!long.TryParse(store.Get("hourOrigin"),out stamp)||stamp<0||stamp>now.Ticks){
    firstHour=HourSlice.Floor(now);store.Set("hourOrigin",firstHour.Ticks.ToString());
   }else firstHour=new DateTime(stamp);
  }
 }
 // Only interpolate the previous foreground sample across a normal polling interval.
 void Rollover(DateTime now){
  if(current!=null&&now>=last&&(now-last).TotalSeconds<=3&&HourSlice.Floor(current.a)<HourSlice.Floor(now)){
   var boundary=HourSlice.Floor(now);
   var previousSpan=current;
   current.b=boundary;Stop();
   if(failed)return;
   BeginDay(now);
   if(failed)return;
   if(now>boundary){
    current=new Span(boundary,now,previousSpan.id,previousSpan.site,previousSpan.page);
    data.Add(current);
   }
  }else BeginDay(now);
 }
 public List<HourSlice> RecentHours(DateTime now){
  DateTime lastHour=HourSlice.Floor(now),first=lastHour.AddHours(-3);
  if(firstHour>first)first=firstHour>lastHour?lastHour:firstHour;
  return HourSlice.Build(first.Date<now.Date?yesterday.Concat(data):data,first,lastHour,now);
 }
}

partial class Timeline {
 const int Hourly=-2;
 bool earlier,followToday=true;
 DateTime Now {get{return Trial.Enabled?Trial.Time:DateTime.Now;}}
 DateTime Today {get{return Now.Date;}}
 void SelectHour(DateTime t){
  review=false;motion.Stop();range=-1;chosen=t.Date;filter="";
  history=chosen==rec.day?null:rec.Read(chosen);
  from=t;to=t.AddHours(1);RefreshView();
 }
 void HourBar(HourSlice hour,int x,int y,int width,int h,DateTime now,bool compact){
  Rect(C("e9edf5"),x,y,width,h,4);
  bool current=hour.start==HourSlice.Floor(now);
  Func<DateTime,int> px=t=>Math.Min(width,(int)Math.Round((t-hour.start).TotalSeconds*width/3600));
  foreach(var block in ActivityBlock.Project(hour.items,3600.0/width,true,compact?null:(Func<Span,string>)Band)){
   int pos=Math.Min(width-1,px(block.a)),len=Math.Max(1,px(block.b)-pos);
   var color=block.Mixed?C("697792"):compact?Tint(block.main):Track(block.main,block.band);
   Rect(color,x+pos,y,len,h);
   if(!compact)HitBox(x+pos,y,len,h,delegate{SelectHour(hour.start);},BlockHint(block));
  }
  if(current){
   int lineX=x+Math.Min(width-1,px(now));
   Rect(ink,lineX,y-3,2,h+6,1);
  }
 }
 void DrawHours(DateTime now,List<Span> spans,int pad,int right){
  chartBottom=0;
  var lastHour=chosen==now.Date?HourSlice.Floor(now):chosen.AddHours(23);
  var hours=HourSlice.Build(spans,chosen,lastHour,now);
  var visible=earlier?hours:hours.Skip(Math.Max(0,hours.Count-3)).ToList();
  int w=right-pad;
  Rect(white,pad,147,w,79,14);
  T(chosen==now.Date?"今日前台":"当天前台",pad+20,169,165,13,muted);
  T(Dur(hours.Sum(v=>v.Total)),pad+20,198,L-pad-28,19,ink,true);
  T("00:00 – "+(chosen==now.Date?now.ToString("HH:mm:ss"):"24:00"),L,171,R-L,15,ink,true);
  T("按小时对齐 · 点击色带查看明细",L,198,R-L,13,muted);
  if(chosen!=Today)Button("回到今天",right-114,168,95,delegate{DateSelect(Today);},true,"回到今天");
  else T(spans.Select(s=>s.id).Distinct().Count()+" 个应用",right-140,187,116,14,muted,true,2);
  int y=244;
  if(hours.Count>3){
   string earlierTime="00:00 – "+hours[hours.Count-3].start.ToString("HH:mm");
   Button(earlier?"收起更早时段  −":"展开更早 "+(hours.Count-3)+" 段  ＋",pad,y,169,delegate{earlier=!earlier;RefreshView();},false,"展开更早时段");
   T(earlierTime,pad+183,y+16,180,13,muted);
   T(Dur(hours.Take(hours.Count-3).Sum(v=>v.Total)),right-170,y+16,150,13,muted,true,2);
   y+=46;
  }
  foreach(var row in visible){
   bool active=row.start==HourSlice.Floor(now);
   int top=y;
   Rect(white,pad,y,w,124,14);
   T(row.start.ToString("HH:mm")+" – "+(row.start.Hour==23?"24:00":row.start.AddHours(1).ToString("HH:mm")),pad+19,y+35,L-pad-21,16,active?accent:ink,true);
   T(active?"当前小时":row.items.Count==0?"无记录":row.items.Select(s=>s.id).Distinct().Count()+" 个应用",pad+19,y+65,L-pad-26,13,muted);
   T(Dur(row.Total),R+6,y+35,right-R-21,14,ink,true,2);
   T("查看详情  ›",R+6,y+77,right-R-21,13,accent,false,2);
   HitBox(pad,top,w,124,delegate{SelectHour(row.start);},"打开此小时的应用分轨");
   HourBar(row,L,y+24,R-L,25,now,false);
   for(int j=0;j<=4;j++){
    int x=L+(R-L)*j/4;
    Rect(line,x,y+53,1,4);T((j*15).ToString("00"),x-18,y+67,36,12,muted,false,1);
   }
   int capacity=Math.Min(3,Math.Max(1,(R-L)/158));
   int i=0;
   foreach(var app in row.items.GroupBy(s=>s.id).OrderByDescending(a=>a.Sum(s=>s.Seconds)).Take(capacity)){
    int step=(R-L)/capacity,x=L+i++*step;
    Rect(Tint(app.Key),x,y+92,9,9,4);
    T(Label(app.Key)+"  "+Dur(app.Sum(s=>s.Seconds)),x+14,y+96,step-17,12,ink);
    RuleHit(app.Key,x,y+82,step,30);
   }
   if(row.items.Count==0)T("暂无前台活动",L,y+96,R-L,12,muted);
   y+=136;
  }
  if(earlier&&hours.Count>3){Button("收起更早时段",pad,y,160,delegate{earlier=false;RefreshView();});y+=44;}
  T("每条色带表示 60 分钟，空白不计时。",pad,y+13,w,12,muted,false,1);
  canvas.Height=(int)((y+44)*scale);
 }
 void WidgetHours(DateTime now){
  var hours=rec.RecentHours(now);
  var items=hours.SelectMany(h=>h.items).ToList();
  var rows=items.GroupBy(s=>s.id).OrderByDescending(r=>r.Sum(s=>s.Seconds)).ToList();
  T(hours.Count==1?"本小时":hours.Count+" 段合计",18,68,80,13,muted);
  T(Dur(items.Sum(s=>s.Seconds)),98,67,170,21,ink,true);
  T(now.ToString("HH:mm:ss"),270,68,128,14,accent,true,2);
  int y=93;
  foreach(var hour in hours){
   bool current=hour.start==HourSlice.Floor(now);
   T((hour.start.Date<now.Date?"昨 ":"")+hour.start.ToString("HH:mm"),17,y+9,64,12,current?accent:muted,current);
   HourBar(hour,84,y,312,18,now,true);
   y+=32;
  }
  T("00 分",82,y-1,62,11,muted);T("30",214,y-1,52,11,muted,false,1);T("60",346,y-1,52,11,muted,false,2);
  y+=32;
  foreach(var row in rows.Take(3)){
   Rect(Tint(row.Key),20,y-5,10,10,4);T(Label(row.Key),37,y-1,135,13,ink,true);
   Rect(C("e7ebf4"),177,y-4,113,8,4);
   Rect(Tint(row.Key),177,y-4,Math.Max(2,(int)(113*row.Sum(s=>s.Seconds)/(3600*hours.Count))),8,4);
   T(Dur(row.Sum(s=>s.Seconds)),291,y-1,107,13,ink,false,2);y+=36;
  }
  if(rows.Count==0)T("暂无前台活动",10,y+24,396,14,muted,false,1);
 }
}
