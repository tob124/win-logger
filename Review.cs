using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;

sealed class Stats {
 public double total,task,longest,continuous,late;
 public int runs,breaks;
 public double[,] hours=new double[7,24],taskHours=new double[7,24];
 public Dictionary<string,List<double>> away=new Dictionary<string,List<double>>();
 public static string Key(Span s){return s.site==""?s.id:s.site;}
 public Stats(IEnumerable<Span> spans,Func<Span,bool> matches){
  double run=0,off=0,session=0;
  DateTime last=DateTime.MinValue;string exit="";
  foreach(var s in spans){
   double len=s.Seconds;if(len<=0)continue;
   if(s.a!=last){
    if(last!=DateTime.MinValue&&(s.a-last).TotalMinutes>=5&&last.Date==s.a.Date)breaks++;
    if(run>0)runs++;
    run=off=session=0;exit="";
   }
   total+=len;session+=len;continuous=Math.Max(continuous,session);
   bool inside=matches(s);
   if(inside){
    if(off>=10&&run>0){
     if(!away.ContainsKey(exit))away.Add(exit,new List<double>());
     away[exit].Add(off);runs++;run=0;
    }
    task+=len;run+=len;longest=Math.Max(run,longest);off=0;exit="";
   }else if(run>0){if(off==0)exit=Key(s);off+=len;}
   for(var a=s.a;a<s.b;){
    DateTime b=a.Date.AddHours(a.Hour+1);if(b>s.b)b=s.b;
    double seconds=(b-a).TotalSeconds;
    hours[((int)a.DayOfWeek+6)%7,a.Hour]+=seconds;
    if(inside)taskHours[((int)a.DayOfWeek+6)%7,a.Hour]+=seconds;
    if(a.Hour>=23||a.Hour<6)late+=seconds;a=b;
   }
   last=s.b;
  }
  if(run>0)runs++;
 }
}

partial class Timeline {
 bool review,focusMap;
 int colorMode;
 readonly string[] categoryColors={"4683D7","7654CA","149B83","DB6579","DB9825","8691AB"};
 void PickColorMode(){
  var m=new ContextMenuStrip();
  for(int i=0;i<3;i++){int mode=i;
   ((ToolStripMenuItem)m.Items.Add(new[]{"按应用","按分类","按任务 · "+Scenario}[i],null,delegate{colorMode=mode;canvas.Invalidate();})).Checked=colorMode==i;
  }
  m.Show(Cursor.Position);
 }
 string Band(Span s){
  if(colorMode==1)return Category(Stats.Key(s));
  if(colorMode==2)return InTask(s)?"yes":"no";
  return null;
 }
 Color Track(string id,string band){
  if(colorMode==0)return Tint(id);
  if(colorMode==1)return C(categoryColors[Math.Max(0,Array.IndexOf(groups,band??Category(id)))]);
  return (band==null?Relevant(id):band=="yes")?accent:C("a3aec2");
 }
 void DrawLegend(int left,int l,int r){
  int n=colorMode==1?6:2;
  for(int i=0;i<n;i++){
   int x=l+i*(r-l)/n;
   Rect(colorMode==1?C(categoryColors[i]):i==0?accent:C("a3aec2"),x,291,8,8,4);
   T(colorMode==1?groups[i]:i==0?"任务内":"任务外",x+11,294,(r-l)/n-9,12,muted);
  }
 }

 int days=7;
 string siteChoice="";
 DateTime reportEnd,reportAt;
 List<Span> reportData;
 readonly string[] scenarios={"开发","写作","学习","自定义"};
 readonly string[] groups={"工作","学习","沟通","娱乐","工具","未分类"};
 string Scenario {get{return rec.store.Get("scenario","开发");}}
 string Category(string id){
  string group="未分类";
  if(new[]{"code","codex","github.com","winword","excel","powerpnt","figma","obsidian"}.Contains(id))group="工作";
  if(new[]{"learn.microsoft.com","zotero","acrod32"}.Contains(id))group="学习";
  if(new[]{"wechat","weixin","qq","slack","teams"}.Contains(id))group="沟通";
  if(new[]{"bilibili.com","cloudmusic","youtube.com"}.Contains(id))group="娱乐";
  if(new[]{"explorer","notepad","windowsterminal"}.Contains(id))group="工具";
  return rec.store.Get("cat:"+id,group);
 }
 bool Relevant(string id){
  bool yes=Scenario=="开发"?new[]{"code","codex","github.com","learn.microsoft.com","windowsterminal","devenv"}.Contains(id):
   Scenario=="写作"?new[]{"winword","zotero","obsidian","wps"}.Contains(id):Scenario=="学习"&&Category(id)=="学习";
  return rec.store.Get("task:"+Scenario+":"+id,yes?"1":"0")=="1";
 }
 bool InTask(Span s){
  if(s.site!=""&&rec.store.Get("task:"+Scenario+":"+s.site)=="")return Relevant(s.site)||Relevant(s.id);
  return Relevant(Stats.Key(s));
 }
 string Friendly(string id){return id.Contains(".")?id:Label(id);}
 List<Tuple<Rectangle,string>> ruleHits=new List<Tuple<Rectangle,string>>();
 void RuleHit(string id,int x,int y,int w,int h){ruleHits.Add(Tuple.Create(new Rectangle(x,y,w,h),id));}
 void RulesAt(Point p,Point screenPoint){
  var hit=ruleHits.LastOrDefault(a=>a.Item1.Contains(p));if(hit!=null)Rules(hit.Item2,screenPoint);
 }
 void UpdateRule(string k,string v){
  rec.store.Set(k,v);canvas.Invalidate();if(widget!=null)widget.Invalidate();
 }
 void Rules(string id,Point pos){
  var m=new ContextMenuStrip();
  m.Items.Add(Friendly(id)+(demo?" · 设置也适用于真实记录":"")).Enabled=false;
  string taskKey="task:"+Scenario+":"+id;
  bool yes=Relevant(id)||(id.Contains(".")&&rec.store.Get(taskKey)==""&&Relevant("msedge"));
  var mark=(ToolStripMenuItem)m.Items.Add("计入「"+Scenario+"」",null,delegate{UpdateRule(taskKey,yes?"0":"1");});mark.Checked=yes;
  var cat=new ToolStripMenuItem("分类 · "+Category(id));m.Items.Add(cat);
  foreach(string v in groups){
   string item=v;
   ((ToolStripMenuItem)cat.DropDownItems.Add(item,null,delegate{UpdateRule("cat:"+id,item);})).Checked=item==Category(id);
  }
  var limit=new ToolStripMenuItem("每日使用预算");m.Items.Add(limit);
  foreach(int min in new[]{0,15,30,45,60,90,120,180}){
   int value=min;
   ((ToolStripMenuItem)limit.DropDownItems.Add(value==0?"关闭":value+" 分钟",null,delegate{UpdateRule("budget:"+id,value==0?null:value.ToString());})).Checked=rec.store.Get("budget:"+id,"0")==value.ToString();
  }
  m.Items.Add(new ToolStripSeparator());
  m.Items.Add("自定义颜色…",null,delegate{
   using(var dlg=new ColorDialog{Color=Tint(id),FullOpen=true}){
    if(dlg.ShowDialog(this)==DialogResult.OK){palette.Override(id,dlg.Color);canvas.Invalidate();if(widget!=null)widget.Invalidate();}
   }
  });
  m.Items.Add("恢复默认颜色",null,delegate{palette.Override(id,null);canvas.Invalidate();if(widget!=null)widget.Invalidate();});
  m.Closed+=delegate{BeginInvoke((Action)(()=>m.Dispose()));};m.Show(canvas,pos);
 }
 void DemoSites(List<Span> data){
  int n=0;
  foreach(var s in data.Where(v=>v.id=="msedge")){
   int i=s.Seconds<2?0:1+n++%4;
   s.site=new[]{"github.com","github.com","learn.microsoft.com","bilibili.com","github.com"}[i];
   s.page="demo-"+i+" "+new[]{"项目首页","代码合并请求","本机消息通信","扩展开发教程","问题列表"}[i];
  }
 }
 int EdgeDetails(List<Span> data,int pad,int right,int y){
  T("Edge 网站",pad,y,145,18,ink,true);
  T("点击网站查看标签页 · 右键设置",pad+135,y,right-pad-135,13,muted,false,2);
  y+=24;
  var sites=data.Where(s=>s.id=="msedge").GroupBy(s=>s.site).OrderByDescending(v=>v.Sum(s=>s.Seconds)).ToList();
  foreach(var site in sites){
   string id=site.Key;
   Rect(id!=""&&siteChoice==id?C("edebff"):white,pad,y,right-pad,41,6);
   Rect(id==""?muted:Tint(id),pad+14,y+14,10,10,5);
   T(id==""?"未细分 · 未连接、已排除或无网站数据":id,pad+32,y+19,right-pad-190,14,ink);
   T(Dur(site.Sum(s=>s.Seconds)),right-150,y+19,134,13,ink,true,2);
   if(id!=""){
    HitBox(pad,y,right-pad,41,delegate{siteChoice=siteChoice==id?"":id;},id);RuleHit(id,pad,y,right-pad,41);
   }
   y+=43;
   if(id!=""&&siteChoice==id){
    foreach(var page in site.GroupBy(s=>s.page.Split(' ')[0]).OrderByDescending(v=>v.Sum(s=>s.Seconds))){
     string title=page.Last().page;int split=title.IndexOf(' ');
     string name=split<0?"标签 "+title:title.Substring(split+1);
     T(name,pad+42,y+15,right-pad-300,13,ink);
     T(page.First().a.ToString("HH:mm")+" 起 · "+page.Count()+" 段",right-270,y+15,145,12,muted,false,2);
     T(Dur(page.Sum(v=>v.Seconds)),right-125,y+15,110,13,muted,false,2);
     HitBox(pad,y,right-pad,32,null,title);y+=32;
    }
   }
  }
  return y+30;
 }
 void LoadReport(){
  reportAt=DateTime.Now;reportData=new List<Span>();
  if(demo){
   for(int i=days-1;i>=0;i--){
    var d=reportEnd.AddDays(-i);
    var data=Example(d.AddHours(15+(int)d.DayOfWeek%4)).Skip((i*17)%75).ToList();DemoSites(data);reportData.AddRange(data);
   }
  }else for(int i=days-1;i>=0;i--){
   var d=reportEnd.AddDays(-i);
   reportData.AddRange(d==rec.day?rec.data.Select(s=>new Span(s.a,s.b,s.id,s.site,s.page)):rec.Read(d));
  }
 }
 void PickScenario(){
  var m=new ContextMenuStrip();
  foreach(string s in scenarios){string item=s;((ToolStripMenuItem)m.Items.Add(item,null,delegate{UpdateRule("scenario",item);})).Checked=Scenario==s;}
  m.Show(Cursor.Position);
 }
 void PickReminder(){
  var m=new ContextMenuStrip();
  foreach(int v in new[]{0,30,45,60,90,120}){int min=v;((ToolStripMenuItem)m.Items.Add(v==0?"关闭提醒":v+" 分钟",null,delegate{UpdateRule("remind",min.ToString());})).Checked=rec.store.Get("remind","0")==v.ToString();}
  m.Show(Cursor.Position);
 }
 DateTime checkedAt,lastReminder;
 HashSet<string> reminded=new HashSet<string>();
 void CheckLimits(){
  var now=DateTime.Now;if(rec.paused||rec.idle||(now-checkedAt).TotalSeconds<30)return;
  checkedAt=now;
  int limit;int.TryParse(rec.store.Get("remind"),out limit);
  if(limit>0&&rec.data.Count>0&&(now-lastReminder).TotalMinutes>=limit){
   int i=rec.data.Count-1;while(i>0&&rec.data[i].a==rec.data[i-1].b)i--;
   if((now-rec.data[i].a).TotalMinutes>=limit){
    tray.ShowBalloonTip(5000,"时迹 · 休息提醒","已连续记录 "+limit+" 分钟，可以找个自然的停顿休息一下。",ToolTipIcon.Info);
    lastReminder=now;return;
   }
  }
  foreach(var pair in rec.store.prefs.Where(v=>v.Key.StartsWith("budget:"))){
   string id=pair.Key.Substring(7);string stamp=now.Date.Ticks+"-"+id;
   if(reminded.Contains(stamp)||!int.TryParse(pair.Value,out limit)||limit<=0)continue;
   if(rec.data.Where(s=>s.id==id||s.site==id).Sum(s=>s.Seconds)>=60*limit){
    reminded.Add(stamp);tray.ShowBalloonTip(5000,"时迹 · 今日预算",Friendly(id)+" 已达到 "+limit+" 分钟。",ToolTipIcon.Info);return;
   }
  }
 }
 void Metric(int x,int y,int w,string title,string value){
  T(title,x,y,w,13,muted);T(value,x,y+31,w,w<178?16:20,ink,true);
 }
 void DrawReport(int pad,int right){
  chartBottom=0;segmentWidth=0;
  if(reportEnd==default(DateTime))reportEnd=chosen;
  if(reportData==null)LoadReport();
  int w=right-pad;
  Button("‹",pad,86,32,delegate{reportEnd=reportEnd.AddDays(-days);reportData=null;RefreshView();});
  T(days==1?reportEnd.ToString("yyyy.MM.dd"):reportEnd.AddDays(1-days).ToString("MM.dd")+" – "+reportEnd.ToString("MM.dd"),pad+39,102,148,16,ink,true);
  if(reportEnd<DateTime.Today)Button("›",pad+189,86,32,delegate{reportEnd=reportEnd.AddDays(days);if(reportEnd>DateTime.Today)reportEnd=DateTime.Today;reportData=null;RefreshView();});
  Button("刷新",pad+232,86,58,delegate{reportData=null;RefreshView();},false,"快照更新于 "+reportAt.ToString("HH:mm:ss"));
  Button(Scenario+" ▾",right-350,86,95,PickScenario,true,"选择任务场景");
  int step=0;
  foreach(int n in new[]{1,7,30}){
   int period=n;Button(n==1?"单日":n+" 天",right-238+step*81,86,75,delegate{days=period;reportData=null;RefreshView();},days==n);step++;
  }
  var st=new Stats(reportData,InTask);
  int col=(w-32)/4,x=pad+18;
  Rect(white,pad,138,w,148,14);
  Metric(x,164,col,"前台记录",Dur(st.total));
  Metric(x+col,164,col,Scenario+"任务内",Dur(st.task));
  Metric(x+col*2,164,col,"最长连续任务",Dur(st.longest));
  Metric(x+col*3,164,col,"离开后返回",st.away.Sum(a=>a.Value.Count)+" 次");
  Rect(C("eaedf5"),x,225,w-36,8,4);
  if(st.total>0)Rect(accent,x,225,(int)((w-36)*st.task/st.total),8,4);
  T(st.total==0?"此时段没有记录":("任务内 "+(st.task/st.total).ToString("P0")+"    ·    平均连续 "+Dur(st.task/Math.Max(1,st.runs))+"    ·    "+(st.task>0?"每任务小时往返 "+(st.away.Sum(v=>v.Value.Count)*3600/st.task).ToString("0.0")+" 次":"右键应用设置场景")),x,258,w-36,13,muted);
  int y=305;
  Rect(white,pad,y,w,242,14);T(focusMap?"任务内分布  ⇄":"前台活动分布  ⇄",x,y+24,190,16,ink,true);
  T("按星期汇总 · 颜色越深，用时越多",x+180,y+24,w-216,12,muted,false,2);
  HitBox(x,y,183,47,delegate{focusMap=!focusMap;},"在全体活动和任务内活动之间切换");
  var hours=focusMap?st.taskHours:st.hours;
  double max=hours.Cast<double>().Max();
  double cell=(w-80)/24.0;
  for(int h=0;h<24;h++){
   int pos=x+42+(int)(cell*h);
   if(h%3==0)T(h.ToString("00")+" 时",pos,y+52,58,12,muted);
   for(int k=0;k<7;k++){
    double n=hours[k,h];int top=y+68+k*23;
    if(h==0)T("一二三四五六日"[k].ToString(),x+2,top+8,30,12,muted);
    Rect(n==0?C("f0f2f8"):Color.FromArgb(45+(int)(210*n/max),accent),pos,top,(int)cell-3,19,4);
    HitBox(pos,top,(int)cell,22,null,"周"+"一二三四五六日"[k]+" "+h+":00  "+Dur(n));
   }
  }
  y=566;
  Rect(white,pad,y,w,109,14);
  T("用机节奏",x,y+23,130,16,ink,true);
  string reminder=rec.store.Get("remind","0");
  Button(reminder=="0"?"休息提醒 · 关":"提醒 · "+reminder+" 分钟",right-156,y+9,135,PickReminder,false,"默认关闭，点击调整连续用机提醒");
  T("最长连续记录  "+Dur(st.continuous)+"     ·     23–06 时  "+Dur(st.late)+"     ·     日内空白 ≥5 分钟  "+st.breaks+" 次",x,y+56,w-36,13,ink);
  T("空白可能来自空闲、暂停或程序退出，不能据此认定已经休息。",x,y+84,w-36,12,muted);
  y+=144;
  if(reportData.Count>0){
   var top=reportData.GroupBy(s=>s.id).OrderByDescending(group=>group.Sum(s=>s.Seconds)).First();
   var frequent=st.away.OrderByDescending(v=>v.Value.Count).FirstOrDefault();
   var peak=Enumerable.Range(0,24).OrderByDescending(h=>Enumerable.Range(0,7).Sum(k=>st.taskHours[k,h])).First();
   Rect(C("eeedff"),pad,y-17,w,72,10);
   T((days==7?"七日小结":"时段小结")+"     最常用 "+Friendly(top.Key)+" · "+Dur(top.Sum(s=>s.Seconds))+
     (st.task>0?"     任务用时最多的时段 "+peak+":00 – "+(peak+1)+":00":""),x,y+4,w-36,14,ink,true);
   T(frequent.Key==null?"没有符合条件的离开并返回记录。":"最常切到 "+Friendly(frequent.Key)+"，共 "+frequent.Value.Count+" 次，平均 "+Dur(frequent.Value.Average())+" 后回到任务。",x,y+32,w-36,13,muted);
   y+=88;
  }
  T("离开任务后切到",pad,y,196,16,ink,true);
  T("仅计离开 ≥10 秒且有返回的记录 · 并非打断原因",pad+187,y,w-188,12,muted,false,2);y+=24;
  if(st.away.Count==0){T("暂未发现符合条件的往返",x,y+15,w-36,13,muted);y+=34;}
  foreach(var pair in st.away.OrderByDescending(p=>p.Value.Count)){
   Rect(white,pad,y,w,39,6);Rect(Tint(pair.Key),x,y+14,10,10,4);
   T(Friendly(pair.Key),x+18,y+18,w-436,14,ink,true);
   T(pair.Value.Count+" 次",right-412,y+18,70,13,ink,false,2);
   T("累计 "+Dur(pair.Value.Sum()),right-337,y+18,145,13,ink,false,2);
   T("平均 "+Dur(pair.Value.Average()),right-185,y+18,165,13,muted,false,2);y+=41;
  }
  y+=32;
  T("分类用时",pad,y,100,16,ink,true);y+=26;
  int cx=pad;
  foreach(var group in reportData.GroupBy(s=>Category(Stats.Key(s))).OrderByDescending(v=>v.Sum(s=>s.Seconds))){
   string note=group.Key+"  "+Dur(group.Sum(s=>s.Seconds));
   if(cx+172>right){cx=pad;y+=38;}
   T(note,cx,y+10,170,13,ink);cx+=172;
  }
  y+=54;
  for(int index=0;index<2;index++){
   bool web=index==1;
   var rows=reportData.Where(s=>!web||s.site!="").GroupBy(s=>web?s.site:s.id).OrderByDescending(v=>v.Sum(s=>s.Seconds)).ToList();
   T(web?"Edge 网站排行":"应用排行",pad,y,180,16,ink,true);
   T("点击行设置分类、任务、预算和颜色",pad+185,y,w-186,12,muted,false,2);y+=24;
   if(rows.Count==0){T(web?"未记录网站 · 可从托盘启用 Edge 本机连接":"暂无应用",x,y+18,w-36,13,muted);y+=44;}
   foreach(var row in rows){
    string id=row.Key;double sec=row.Sum(s=>s.Seconds);
    Rect(white,pad,y,w,45,6);Rect(Tint(id),x,y+16,11,11,4);T(Friendly(id),x+18,y+21,165,14,ink,true);
    string budget=rec.store.Get("budget:"+id);
    T(Category(id)+(InTask(new Span(DateTime.MinValue,DateTime.MinValue,web?"msedge":id,web?id:""))?" · 任务内":""),x+189,y+21,112,12,muted);
    int bw=w-470;Rect(C("eef1f7"),x+305,y+18,bw,8,4);
    Rect(Tint(id),x+305,y+18,Math.Max(2,(int)(bw*sec/st.total)),8,4);
    T(Dur(sec),right-145,y+(budget==""?21:14),125,13,ink,true,2);
    if(budget!="")T("预算 "+budget+" 分 / 天",right-145,y+32,125,11,muted,false,2);
    HitBox(pad,y,w,45,delegate{Rules(id,canvas.PointToClient(Cursor.Position));},id+" · "+row.Count()+" 段");RuleHit(id,pad,y,w,45);y+=47;
   }
   y+=32;
  }
  T("复盘快照  "+reportAt.ToString("HH:mm:ss")+"   ·   Edge 网站已包括在应用总时长内",pad,y,w,12,muted,false,1);
  canvas.Height=(int)((y+42)*scale);
 }
}

static class ReviewTests {
 public static void Run(){
  DateTime day=DateTime.Today.AddDays(-3);
  string legacy=Path.Combine(Recorder.dir,day.ToString("yyyy-MM-dd")+".tsv");
  Directory.CreateDirectory(Recorder.dir);
  File.WriteAllText(legacy,day.Ticks+"\t"+day.AddSeconds(45).Ticks+"\tcode");
  string hex;
  using(var store=new Store()){
   store.Import();store.Import();
   if(store.Read(day).Single().Seconds!=45)throw new Exception("Migration");
   var pal=new Swatches(store);hex=pal.Get("newprogram").Name;
   pal.Override("msedge",Color.Orange);
   var data=new List<Span>();
   var t=day.AddHours(23);
   Action<int,string> add=(n,id)=>{data.Add(new Span(t,t.AddSeconds(n),id));t=t.AddSeconds(n);};
   add(60,"code");add(2,"wechat");add(30,"code");add(23,"wechat");add(17,"code");
   t=t.AddMinutes(10);add(9,"code");
   var st=new Stats(data,s=>s.id=="code");
   if(st.longest!=90||st.task!=116||st.total!=141||st.away["wechat"].Single()!=23||st.breaks!=1||st.late!=141||st.runs!=3)throw new Exception("Stats");
   store.Write(new[]{new Span(day.AddHours(1),day.AddHours(2),"msedge","test.org","tab-1 书名's")});
  }
  using(var store=new Store()){
   var pal=new Swatches(store);pal.Get("unrelated");
   if(pal.Get("msedge").ToArgb()!=Color.Orange.ToArgb()||hex!=pal.Get("newprogram").Name)throw new Exception("palette");
   pal.Override("msedge",null);
   if(pal.Get("msedge").ToArgb()!=ColorTranslator.FromHtml("#169DC1").ToArgb()||store.Read(day).Last().page!="tab-1 书名's")throw new Exception("roundtrip");
  }
  Console.WriteLine("Migration, focus, gap, palette, SQL round-trip OK");
 }
}
