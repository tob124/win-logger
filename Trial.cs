using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;

static class Trial {
#if TRIAL
 public static readonly bool Enabled=true;
#else
 public static readonly bool Enabled=false;
#endif
 public static DateTime Time;
 public static void Load(Recorder r){
  long ticks;
  if(long.TryParse(r.store.Get("simulated"),out ticks)){
   Time=new DateTime(ticks);r.BeginDay(Time);return;
  }
  Time=DateTime.Today.AddHours(20).AddMinutes(4);
  r.BeginDay(Time);Advance(r,Time.Date.AddHours(21).AddSeconds(-1),false);
 }
 public static void Advance(Recorder r,DateTime target,bool empty){
  // Explicit simulated intervals use the same day storage and projection as normal records.
  var names=new[]{"code","msedge","weixin","obsidian","explorer","code"};
  while(Time<target){
   r.BeginDay(Time);
   var next=HourSlice.Floor(Time).AddMinutes((Time.Minute/10+1)*10);
   if(next>target)next=target;
   int index=Time.Minute/10;
   if(!empty&&index!=2){
    var id=names[index];var tail=r.data.LastOrDefault();
    if(tail!=null&&tail.id==id&&tail.b==Time&&HourSlice.Floor(tail.a)==HourSlice.Floor(Time))tail.b=next;
    else r.data.Add(new Span(Time,next,id,id=="msedge"?"example.org":"",id=="msedge"?"demo-1":""));
   }
   Time=next;
  }
  r.Save();r.BeginDay(Time);r.store.Set("simulated",Time.Ticks.ToString());
 }
}

partial class Timeline {
 void SyncWidget(){
  int n=Math.Max(1,Math.Min(4,1+(int)(HourSlice.Floor(Now)-rec.firstHour).TotalHours));
  widget.ResizeHours(n);
  widget.Invalidate();
 }
 void AdvanceTrial(int seconds,bool empty){
  DateTime target=seconds==0?Trial.Time.Date.AddDays(1):Trial.Time.AddSeconds(seconds);
  Trial.Advance(rec,target,empty);reportData=null;SyncWidget();canvas.Invalidate();
 }
 void TrialControls(int right){
  T("模拟 "+Now.ToString("MM.dd HH:mm:ss"),right-349,32,135,12,accent,true);
  Button("+1 秒",right-218,16,55,delegate{AdvanceTrial(1,false);},false,"推进一秒");
  Button("+1 时",right-161,16,52,delegate{AdvanceTrial(3600,false);},false,"推进一小时");
  Button("空白",right-107,16,50,delegate{AdvanceTrial(3600,true);},false,"跳过一小时，不生成活动");
  Button("午夜",right-55,16,55,delegate{AdvanceTrial(0,false);},false,"到次日 00:00:00");
 }
}
