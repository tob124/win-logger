using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;

static class HourChecks {
 public static void Assert(bool ok,string msg){if(!ok)throw new Exception(msg);}
 public static void Run(){
  string previous=Recorder.dir;
  Recorder.dir=Path.Combine(Path.GetTempPath(),"hour-check-"+Guid.NewGuid().ToString("N"));
  var d=new DateTime(2026,1,31);
  var hour=d.AddHours(23);
  var end=d.AddDays(1);
  var r=new Recorder();
  r.Sample(hour.AddSeconds(-1),"msedge","example.org","p");
  Assert(r.RecentHours(hour.AddSeconds(-1)).Count==1,"initial");
  r.Sample(hour.AddSeconds(1),"msedge","example.org","p");
  var pair=r.RecentHours(hour.AddSeconds(1));
  Assert(pair.Count==2&&pair.All(h=>h.Total==1)&&pair.Last().items.Single().page=="p","hour continuity");
  r.Sample(end.AddSeconds(-1),"code");
  r.Sample(end.AddSeconds(1),"code");
  r.Sample(end.AddSeconds(2),null);
  Assert(r.yesterday.Sum(s=>s.Seconds)==3&&r.data.Sum(s=>s.Seconds)==2,"midnight gap");
  r.Stop();r.store.Dispose();
  r=new Recorder();r.BeginDay(end.AddSeconds(30));
  var hours=r.RecentHours(end.AddSeconds(30));
  Assert(hours.Count==3&&hours.Sum(h=>h.Total)==5&&hours.Last().Total==2,"restart");
  r.Sample(end.AddHours(2),null);
  hours=r.RecentHours(end.AddHours(2));
  Assert(hours.Count==4&&hours[0].start==hour&&hours[3].Total==0&&hours[2].Total==0,"empty hours");
  var slices=HourSlice.Build(new[]{new Span(end.AddSeconds(-20),end.AddSeconds(90),"x")},end,end,end.AddSeconds(60));
  Assert(slices.Single().Total==60,"clip");
  r.store.Dispose();Recorder.dir=previous;
  Console.WriteLine("Hour boundaries, gaps, rollover, restart OK");
 }
}

partial class Timeline {
#if TRIAL
 static void TrialMain(string[] args){
  SetProcessDPIAware();Application.EnableVisualStyles();
  bool verify=args.Contains("--verify")||args.Contains("--restart");
  Recorder.dir=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,verify?"test-"+args.Last():"SimulatedHours");
  bool own;
  using(var only=new System.Threading.Mutex(true,"Local\\ShijiHoursTrial"+(verify?"Test":""),out own)){
   if(!own){MessageBox.Show("分时试用已经打开。");return;}
   using(var f=new Timeline(false)){
    if(verify)f.Shown+=delegate{var ready=new Timer{Interval=450};ready.Tick+=delegate{ready.Stop();ready.Dispose();f.CheckEntry(args.Contains("--restart"));};ready.Start();};
    Application.Run(f);
   }
  }
 }
 void TestClick(string label){
  var hit=hits.FirstOrDefault(h=>h.hint==label);
  HourChecks.Assert(hit!=null,"Missing input "+label);
  var box=hit.box;
  canvas.PressAt((int)((box.Left+box.Width/2)*scale),(int)((box.Top+box.Height/2)*scale));
  canvas.Refresh();widget.Refresh();Snap("frame");
 }
 void Snap(string name){
  using(var b=new Bitmap(canvas.Width,Math.Min(canvas.Height,(int)(850*scale)))){
   canvas.DrawToBitmap(b,new Rectangle(0,0,canvas.Width,canvas.Height));b.Save(name+".png");
  }
  using(var b=new Bitmap(widget.Width,widget.Height)){
   widget.DrawToBitmap(b,widget.ClientRectangle);b.Save(name+"-widget.png");
  }
 }
 void CheckEntry(bool restart){
  try{
   canvas.Refresh();widget.Refresh();Snap("frame");
   HourChecks.Assert(Visible&&widget.Visible&&range==Hourly&&start==Today,"Initial view");
   if(restart){
    HourChecks.Assert(Now.Hour==0&&Now.Second==1&&rec.data.Sum(s=>s.Seconds)==1&&rec.RecentHours(Now).Count==4,"restart UI");
    Snap("restart");
    Hide();widget.PressRow(0);
    HourChecks.Assert(Visible&&chosen==Today.AddDays(-1)&&from.Hour==21&&range==-1,"widget to historical hour");
    DateSelect(Today);Snap("return");
    TestClick("上一天");
    HourChecks.Assert(chosen==Today.AddDays(-1)&&start==chosen,"history");
    TestClick("展开更早时段");
    HourChecks.Assert(hits.Count(h=>h.hint=="打开此小时的应用分轨")==24,"all hours");
    TestClick("回到今天");
    TestClick("最近 2 小时");
    HourChecks.Assert(range==120&&end-start==TimeSpan.FromHours(2),"recent");
    TestClick("所选日期全天");HourChecks.Assert(range==0,"full day");
    TestClick("按自然小时查看");HourChecks.Assert(range==Hourly,"hour mode");
   }else{
    HourChecks.Assert(rec.RecentHours(Now).Count==1&&Now.Second==59,"first");
    TestClick("推进一秒");
    HourChecks.Assert(rec.RecentHours(Now).Count==2&&rec.RecentHours(Now).Last().Total==0,"hh:00");
    HourChecks.Assert(widget.Height==(int)(296*scale),"widget grew");
    TestClick("推进一小时");
    TestClick("跳过一小时，不生成活动");
    HourChecks.Assert(rec.RecentHours(Now)[2].Total==0,"empty");
    TestClick("推进一秒");
    HourChecks.Assert(hits.Count(h=>h.hint=="打开此小时的应用分轨")==3,"last three");
    HourChecks.Assert(widget.Height==(int)(360*scale),"widget cap");
    Snap("hours");
    TestClick("打开此小时的应用分轨");HourChecks.Assert(range==-1&&to-from==TimeSpan.FromHours(1),"hour detail");
    TestClick("按自然小时查看");
    TestClick("到次日 00:00:00");
    HourChecks.Assert(rec.RecentHours(Now).Count==4&&start==Now&&rec.data.Count==0,"midnight");
    TestClick("推进一秒");
   }
   File.WriteAllText(restart?"restart.ok":"entry.ok",Now.ToString("O"));
  }catch(Exception ex){File.WriteAllText("failure.txt",ex.ToString());Environment.ExitCode=1;}
  finally{Close();}
 }
#endif
}
