using System;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using System.Web.Script.Serialization;
using Microsoft.Win32;

sealed class EdgeLink : IDisposable {
 static string channel="Local\\ShijiSiteV2";
 const string origin="chrome-extension://njnmnhknfiegejjhlbpodkinbfmljpfp/";
 const string key=@"Software\Microsoft\Edge\NativeMessagingHosts\com.winlogger.edge";
 static string manifest {get{return Path.Combine(Recorder.dir,"com.winlogger.edge.json");}}
 public static bool Installed {get{using(var k=Registry.CurrentUser.OpenSubKey(key))return k!=null&&(string)k.GetValue(null)==manifest;}}
 public static void Install(bool enable){
  if(!enable){if(Installed)Registry.CurrentUser.DeleteSubKey(key,false);return;}
  using(var k=Registry.CurrentUser.CreateSubKey(key)){
   if(k.GetValue(null)!=null&&(string)k.GetValue(null)!=manifest)throw new IOException("已存在其他同名连接。");
   File.WriteAllText(manifest,new JavaScriptSerializer().Serialize(new {name="com.winlogger.edge",description="Windows Logger",path=Application.ExecutablePath,type="stdio",allowed_origins=new[]{origin}}),new UTF8Encoding(false));
   k.SetValue(null,manifest);
  }
 }
 public class Tab {public string site="",page="",title="";}
 MemoryMappedFile file;
 MemoryMappedViewAccessor view;
 Mutex gate=new Mutex(false,channel+"Lock");
 bool Take(){try{return gate.WaitOne(15);}catch(AbandonedMutexException){return true;}}
 public EdgeLink(bool host=false){
  file=host?MemoryMappedFile.OpenExisting(channel):MemoryMappedFile.CreateOrOpen(channel,4096);
  view=file.CreateViewAccessor();
 }
 public void Dispose(){view.Dispose();file.Dispose();gate.Dispose();}
 public void Allow(bool allow){
  if(!Take())return;
  try{view.Write(0,allow?DateTime.UtcNow.Ticks:0L);if(!allow)view.Write(8,0L);}finally{gate.ReleaseMutex();}
 }
 static bool Fresh(long tick){long age=DateTime.UtcNow.Ticks-tick;return age>=0&&age<TimeSpan.TicksPerSecond*4;}
 bool Send(Tab tab){
  if(!Take())return false;
  try{
   if(!Fresh(view.ReadInt64(0)))return false;
   var name=tab.site??"";
   if(name.Length>253||Uri.CheckHostName(name)==UriHostNameType.Unknown||string.IsNullOrEmpty(tab.page)||tab.page.Length>40)name="";
   var title=(tab.title??"").Replace("\r"," ").Replace("\n"," ").Replace("\t"," ");
   var msg=Encoding.UTF8.GetBytes(name==""?"":name+"\t"+tab.page+(title.Length>0?" "+title.Substring(0,Math.Min(100,title.Length)):""));
   view.WriteArray(24,msg,0,msg.Length);view.Write(16,msg.Length);view.Write(8,DateTime.UtcNow.Ticks);return true;
  }finally{gate.ReleaseMutex();}
 }
 public Tab Read(){
  var tab=new Tab();
  if(!Take())return tab;
  try{
   int n=view.ReadInt32(16);if(!Fresh(view.ReadInt64(8))||n<=0||n>4000)return tab;
   var b=new byte[n];view.ReadArray(24,b,0,n);
   var parts=Encoding.UTF8.GetString(b).Split('\t');
   if(parts.Length==2){tab.site=parts[0];tab.page=parts[1];}
   return tab;
  }finally{gate.ReleaseMutex();}
 }
 public static void Host(string caller){
  if(caller!=origin)return;
  string isolation=Environment.GetEnvironmentVariable("SHIJI_BRIDGE_TEST");
  Guid testId;
  if(Guid.TryParse(isolation,out testId))channel+=testId.ToString();
  using(var input=new BinaryReader(Console.OpenStandardInput()))
  using(var output=new BinaryWriter(Console.OpenStandardOutput())){
   var json=new JavaScriptSerializer();
   while(true){
    int n;try{n=input.ReadInt32();}catch(EndOfStreamException){return;}
    if(n<2||n>8192)return;
    var buf=input.ReadBytes(n);if(buf.Length!=n)return;
    var tab=json.Deserialize<Tab>(Encoding.UTF8.GetString(buf));
    bool active=false;
    try{using(var link=new EdgeLink(true))active=link.Send(tab);}catch(FileNotFoundException){}
    byte[] reply=Encoding.UTF8.GetBytes(json.Serialize(new {active=active}));
    output.Write(reply.Length);output.Write(reply);output.Flush();
   }
  }
 }
 public static void Test(){
  string isolated=Guid.NewGuid().ToString();channel+=isolated;
  using(var link=new EdgeLink()){
   link.Allow(true);
   var start=new System.Diagnostics.ProcessStartInfo(Path.Combine(Environment.CurrentDirectory,"时迹.exe"),origin){
    UseShellExecute=false,RedirectStandardInput=true,RedirectStandardOutput=true,CreateNoWindow=true};
   start.EnvironmentVariables["SHIJI_BRIDGE_TEST"]=isolated;
   using(var process=System.Diagnostics.Process.Start(start)){
    var bytes=Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(new Tab{site="example.org",page="abc-5"}));
    using(var output=new BinaryWriter(process.StandardInput.BaseStream)){output.Write(bytes.Length);output.Write(bytes);}
    if(!process.WaitForExit(4000))throw new Exception("Host timeout");
    var response=new BinaryReader(process.StandardOutput.BaseStream);
    if(!Encoding.UTF8.GetString(response.ReadBytes(response.ReadInt32())).Contains("true")||link.Read().site!="example.org")throw new Exception("Native messaging");
   }
   Console.WriteLine("Native host IPC OK");
   link.Allow(true);link.Send(new Tab{site="github.com",page="abc-1",title="Example"});
   if(link.Read().site!="github.com")throw new Exception("bridge");
   link.Send(new Tab());if(link.Read().site!="")throw new Exception("clear");
   link.Allow(false);if(link.Send(new Tab{site="test.com",page="1"}))throw new Exception("pause");
  }
 }
}
