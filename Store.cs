using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Globalization;
using System.Drawing;

// Windows' built-in SQLite. Only the UI thread accesses this connection.
sealed class Store : IDisposable {
 const string lib="winsqlite3.dll";
 [DllImport(lib,CharSet=CharSet.Unicode,ExactSpelling=true)]static extern int sqlite3_open16(string p,out IntPtr db);
 [DllImport(lib)]static extern int sqlite3_close(IntPtr db);
 [DllImport(lib,CharSet=CharSet.Unicode,ExactSpelling=true)]static extern int sqlite3_prepare16_v2(IntPtr db,string sql,int bytes,out IntPtr stmt,IntPtr tail);
 [DllImport(lib)]static extern int sqlite3_step(IntPtr stmt);
 [DllImport(lib)]static extern int sqlite3_finalize(IntPtr stmt);
 [DllImport(lib)]static extern int sqlite3_column_count(IntPtr stmt);
 [DllImport(lib)]static extern IntPtr sqlite3_column_text16(IntPtr stmt,int col);
 [DllImport(lib)]static extern IntPtr sqlite3_errmsg16(IntPtr db);
 IntPtr db;
 public Dictionary<string,string> prefs=new Dictionary<string,string>();
 public Store(){
  Directory.CreateDirectory(Recorder.dir);
  if(sqlite3_open16(Path.Combine(Recorder.dir,"activity.sqlite"),out db)!=0)throw new IOException("无法打开本地记录库");
  Sql("PRAGMA busy_timeout=1500");
  Sql("PRAGMA journal_mode=WAL");
  Sql("CREATE TABLE IF NOT EXISTS activity(a INTEGER PRIMARY KEY,b INTEGER NOT NULL,app TEXT NOT NULL,site TEXT NOT NULL,page TEXT NOT NULL)");
  Sql("CREATE TABLE IF NOT EXISTS settings(k TEXT PRIMARY KEY,v TEXT)");
  Sql("SELECT k,v FROM settings",x=>prefs[x[0]]=x[1]);
 }
 public void Dispose(){if(db!=IntPtr.Zero){sqlite3_close(db);db=IntPtr.Zero;}}
 static string Q(string v){return "'"+v.Replace("\0","").Replace("'","''")+"'";}
 void Sql(string sql,Action<string[]> row=null){
  IntPtr st;
  if(sqlite3_prepare16_v2(db,sql,-1,out st,IntPtr.Zero)!=0)throw new IOException(Marshal.PtrToStringUni(sqlite3_errmsg16(db)));
  try{
   int rc;
   while((rc=sqlite3_step(st))==100){
    if(row==null)continue;
    var cols=new string[sqlite3_column_count(st)];
    for(int i=0;i<cols.Length;i++)cols[i]=Marshal.PtrToStringUni(sqlite3_column_text16(st,i));
    row(cols);
   }
   if(rc!=101)throw new IOException(Marshal.PtrToStringUni(sqlite3_errmsg16(db)));
  }finally{sqlite3_finalize(st);}
 }
 public string Get(string k,string fallback=""){string v;return prefs.TryGetValue(k,out v)?v:fallback;}
 public void Set(string k,string v){
  if(v==null){Sql("DELETE FROM settings WHERE k="+Q(k));prefs.Remove(k);return;}
  Sql("INSERT OR REPLACE INTO settings VALUES("+Q(k)+","+Q(v)+")");prefs[k]=v;
 }
 public void Write(IEnumerable<Span> data,bool import=false){
  Sql("BEGIN IMMEDIATE");
  try{
   foreach(var s in data)if(s.b>s.a)Sql((import?"INSERT OR IGNORE":"INSERT OR REPLACE")+" INTO activity VALUES("+s.a.Ticks+","+s.b.Ticks+","+Q(s.id)+","+Q(s.site)+","+Q(s.page)+")");
   Sql("COMMIT");
  }catch{Sql("ROLLBACK");throw;}
 }
 public List<Span> Read(DateTime d){
  var result=new List<Span>();
  Sql("SELECT a,b,app,site,page FROM activity WHERE a>="+d.Ticks+" AND a<"+d.AddDays(1).Ticks+" ORDER BY a",
   x=>result.Add(new Span(new DateTime(long.Parse(x[0])),new DateTime(long.Parse(x[1])),x[2],x[3],x[4])));
  return result;
 }
 public void Import(){
  foreach(var p in Directory.GetFiles(Recorder.dir,"????-??-??.tsv")){
   DateTime date;
   if(!DateTime.TryParseExact(Path.GetFileNameWithoutExtension(p),"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out date))continue;
   string key="import:"+date.Ticks;
   if(Get(key)!="")continue;
   var old=new List<Span>();
   foreach(var line in File.ReadLines(p)){
    var cols=line.Split('\t');long a,b;
    if(cols.Length==3&&cols[2]!=""&&long.TryParse(cols[0],out a)&&long.TryParse(cols[1],out b)&&a>=date.Ticks&&b>a&&b<=date.AddDays(1).Ticks)
     old.Add(new Span(new DateTime(a),new DateTime(b),cols[2]));
   }
   Write(old,true);Set(key,"1");
  }
 }
}

sealed class Swatches {
 readonly Store store;
 readonly Dictionary<string,Color> assigned=new Dictionary<string,Color>();
 static Dictionary<string,string> brand=new Dictionary<string,string>{
  {"msedge","169DC1"},{"code","3785E8"},{"weixin","20B879"},{"excel","24865B"},{"powerpnt","E76F42"},{"winword","4169C8"},
  {"obsidian","8859DC"},{"cloudmusic","E55055"},{"explorer","ECAF39"},{"codex","6866DB"},{"figma","E36381"},{"chrome","E18937"},
  {"github.com","69748A"},{"bilibili.com","ED79A2"},{"chatgpt.com","299D91"},{"learn.microsoft.com","4169C8"},{"youtube.com","DC4251"}};
 static string Key(string id){return id=="wechat"?"weixin":id;}
 static Color Hex(string v){return ColorTranslator.FromHtml("#"+v);}
 public Swatches(Store db){
  store=db;
  foreach(var kv in brand)assigned[kv.Key]=Hex(kv.Value);
  foreach(var kv in db.prefs.Where(k=>k.Key.StartsWith("auto:")))assigned[kv.Key.Substring(5)]=Hex(kv.Value);
 }
 static double Lin(double c){c/=255;return c<=.04045?c/12.92:Math.Pow((c+.055)/1.055,2.4);}
 static double[] Lab(Color c){
  double r=Lin(c.R),g=Lin(c.G),b=Lin(c.B);
  double l=Math.Pow(.412221*r+.536333*g+.051446*b,1.0/3);
  double m=Math.Pow(.211904*r+.6807*g+.107396*b,1.0/3);
  double s=Math.Pow(.088302*r+.281719*g+.629979*b,1.0/3);
  return new[]{.210454*l+.793618*m-.004072*s,1.977998*l-2.428592*m+.450594*s,.025904*l+.782772*m-.808676*s};
 }
 static int Channel(double x){
  x=Math.Max(0,Math.Min(1,x));return (int)Math.Round(255*(x<=.0031308?12.92*x:1.055*Math.Pow(x,1/2.4)-.055));
 }
 static Color Lch(double light,double angle){
  double a=.149*Math.Cos(angle),b=.149*Math.Sin(angle);
  double l=Math.Pow(light+.396338*a+.215804*b,3),m=Math.Pow(light-.105561*a-.063854*b,3),s=Math.Pow(light-.089484*a-1.291486*b,3);
  return Color.FromArgb(Channel(4.076742*l-3.307712*m+.23097*s),Channel(-1.268438*l+2.609757*m-.341319*s),Channel(-.004196*l-.703419*m+1.707615*s));
 }
 static double Hue(string id,Bitmap icon){
  if(icon!=null){
   var bins=new double[24];
   for(int x=0;x<icon.Width;x+=2)for(int y=0;y<icon.Height;y+=2){
    var c=icon.GetPixel(x,y);if(c.A<180)continue;
    var lab=Lab(c);double a=lab[1],b=lab[2];
    if(a*a+b*b>.004)bins[((int)Math.Round(Math.Atan2(b,a)*12/Math.PI)+24)%24]+=a*a+b*b;
   }
   if(bins.Max()>0)return Array.IndexOf(bins,bins.Max())*Math.PI/12;
  }
  uint hash=2166136261;foreach(char c in id)hash=unchecked((hash^c)*16777619);
  return hash%360*Math.PI/180;
 }
 public void Override(string id,Color? color){store.Set("custom:"+Key(id),color.HasValue?(color.Value.ToArgb()&0xffffff).ToString("X6"):null);}
 public Color Get(string id,Bitmap icon=null){
  id=Key(id);string v=store.Get("custom:"+id);
  if(v!="")return Hex(v);
  Color result;
  if(assigned.TryGetValue(id,out result))return result;
  var used=assigned.Values.Select(Lab).ToList();
  double hue=Hue(id,icon),best=-1;
  foreach(double offset in new[]{0,.22,-.22,.45,-.45,.7,-.7})foreach(double l in new[]{.64,.55,.72}){
   Color candidate=Lch(l,hue+offset);var lab=Lab(candidate);
   double distance=used.Min(o=>Math.Sqrt(Math.Pow(lab[0]-o[0],2)+Math.Pow(lab[1]-o[1],2)+Math.Pow(lab[2]-o[2],2)));
   double score=Math.Min(.12,distance)-.045*Math.Abs(offset)-.09*Math.Abs(l-.64);
   if(score>best){result=candidate;best=score;}
  }
  assigned[id]=result;store.Set("auto:"+id,(result.ToArgb()&0xffffff).ToString("X6"));return result;
 }
}
