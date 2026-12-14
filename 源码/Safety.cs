using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace LinkWatch {
internal static class Safety {
 // 只识别官方事件前缀。长行也只解码前 240 字节，不把对话写入任何记录。
 static readonly Regex life=new Regex("^\\{\"timestamp\":\"[^\"]{10,42}\",(?:\"ordinal\":[0-9]+,)?\"type\":\"event_msg\",\"payload\":\\{\"type\":\"(task_started|turn_started|task_complete|turn_completed|turn_aborted)\"",RegexOptions.CultureInvariant);
 internal static string LastState(string f){
  using(var s=new FileStream(f,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
   long hi=s.Length,low=Math.Max(0,hi-268435456L);byte[] block=new byte[65536+288];
   while(hi>low){
    long left=Math.Max(low,hi-65536);int bytes=(int)Math.Min(block.Length,s.Length-left);
    s.Position=left;int size=0;
    while(size<bytes){int n=s.Read(block,size,bytes-size);if(n<=0)break;size+=n;}
    for(int k=Math.Min((int)(hi-left)-1,size-1);k>=0;k--){
     if(block[k]!=123||(k==0?left!=0:block[k-1]!=10))continue;
     var m=life.Match(Encoding.UTF8.GetString(block,k,Math.Min(size-k,240)));
     if(m.Success)return m.Groups[1].Value;
    }
    if(left==low)break;
    hi=left+1;
   }
  }
  return "unknown";
 }
 internal static string Check(long since){
  try {
   var list=new List<string[]>();
   using(var q=new ReadDb(Home.DB("state"))){
    list=q.Query("SELECT substr(id,1,8),rollout_path FROM threads WHERE updated_at>="+(since-3).ToString()+" AND archived=0 ORDER BY updated_at DESC LIMIT 1001");
   }
   if(list.Count>1000)return "活动会话过多，暂不重开";
   int checkedN=0;
   foreach(var item in list){
    if(String.IsNullOrEmpty(item[1]))continue;
    var path=Path.GetFullPath(item[1].Replace(@"\\?\", ""));
    string basePath=Path.GetFullPath(Path.Combine(Home.Codex,"sessions"))+Path.DirectorySeparatorChar;
    if(!path.StartsWith(basePath,StringComparison.OrdinalIgnoreCase))continue;
    if(!File.Exists(path))return "无法确认会话状态";
    var status=LastState(path);checkedN++;
    if(status=="task_started"||status=="turn_started")return "有任务运行中 · "+item[0];
    if(status=="unknown")return "会话状态尚未确认 · "+item[0];
   }
   if(checkedN!=list.Count)return "部分任务记录无法核实";
   using(var logs=new ReadDb(Home.DB("logs"))){
    var r=logs.Query("SELECT MAX(ts) FROM logs WHERE ts>="+(Home.Now-12)+" AND (target='codex_http_client::request' OR target='codex_core::stream_events_utils' OR target='codex_api::endpoint::responses_websocket')");
    if(r.Count>0&&Home.Num(r[0][0])>=Home.Now-12)return "请求刚结束，请稍后再试";
   }
   return "";
  }catch(Exception ex){Home.Error("idle",ex);return "状态不完整，不执行重开";}
 }
}
internal static class Sidecar {
 internal static readonly string Key=System.Security.Principal.WindowsIdentity.GetCurrent().User.Value;
 internal static readonly string MutexName=@"Local\CodexLinkWatch.1."+Key;
 internal static readonly string ExitName=@"Local\CodexLinkWatch.Exit.1."+Key;
 internal static readonly string EventName=@"Local\CodexLinkWatch.Show.1."+Key;
 internal static bool Exists(){
  Mutex m;
  if(!Mutex.TryOpenExisting(MutexName,out m))return false;
  m.Dispose();return true;
 }
 internal static void Show(){
  EventWaitHandle e;
  if(EventWaitHandle.TryOpenExisting(EventName,out e)){e.Set();e.Dispose();}
 }
 internal static void Start(){
  if(Exists()||!Home.Running())return;
  try {
   var shell=Type.GetTypeFromProgID("Shell.Application");var app=Activator.CreateInstance(shell);
   shell.InvokeMember("ShellExecute",System.Reflection.BindingFlags.InvokeMethod,null,app,new object[]{Home.Exe,"--watch",Path.GetDirectoryName(Home.Exe),"open",0});
   System.Runtime.InteropServices.Marshal.ReleaseComObject(app);
  }catch{
   Process.Start(new ProcessStartInfo(Home.Exe,"--watch"){UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden});
  }
 }
 internal static void Mcp(){
  var ser=new JavaScriptSerializer();ser.MaxJsonLength=1048576;
  using(var writer=new StreamWriter(Console.OpenStandardOutput(),new UTF8Encoding(false)))
  using(var reader=new StreamReader(Console.OpenStandardInput(),new UTF8Encoding(false))){
   writer.AutoFlush=true;
   string line;
   while((line=reader.ReadLine())!=null){
    object id=null;
    try{
     var o=ser.Deserialize<Dictionary<string,object>>(line);
     if(o==null||!o.TryGetValue("id",out id))continue;
     var name=Convert.ToString(o["method"]);object result=null;
     if(name=="tools/list"||name=="tools/call")Ui.Refresh();
     if(name=="initialize"){
      if(Environment.GetEnvironmentVariable("LINKWATCH_TEST")!="1")Start();
      var p=(Dictionary<string,object>)o["params"];
      string ver=p.ContainsKey("protocolVersion")?Convert.ToString(p["protocolVersion"]):"2025-06-18";
      if(!new[]{"2025-06-18","2025-11-25","2025-03-26","2024-11-05"}.Contains(ver))ver="2025-06-18";
      result=new{protocolVersion=ver,capabilities=new{tools=new{}},serverInfo=new{name="codex-link-watch",version=Ui.Version}};
     }else if(name=="tools/list")
      result=new{tools=new[]{new{name="linkwatch_status",description=Ui.L("读取本机最近一次 Codex Responses 传输方式、专用版 WSS 帧上传及下载、HTTPS 请求体统计和独立网卡计数。仅查询，不重开应用。","Read the latest local Codex Responses transport, WSS frame totals, HTTPS request sizes and adapter counters. This read-only tool never restarts Codex."),inputSchema=new{type="object",properties=new{},additionalProperties=false},annotations=new{readOnlyHint=true,destructiveHint=false,openWorldHint=false}}}};
     else if(name=="tools/call"&&Convert.ToString(((Dictionary<string,object>)o["params"])["name"])=="linkwatch_status"){
      string f=Path.Combine(Home.Root,"current.json");var active=Exists();
      string text=active&&File.Exists(f)?File.ReadAllText(f):Ui.L("监测器不在运行或正在启动，不能判断当前模式。","The monitor is stopped or starting. Connection status is unavailable.");
      result=new{content=new[]{new{type="text",text=text}}};
     }else if(name=="ping")result=new{};
     else if(name=="resources/list")result=new{resources=new object[0]};
     else if(name=="prompts/list")result=new{prompts=new object[0]};
     if(result==null){writer.WriteLine(ser.Serialize(new{jsonrpc="2.0",id=id,error=new{code=-32601,message="Method not found"}}));continue;}
     writer.WriteLine(ser.Serialize(new{jsonrpc="2.0",id=id,result=result}));
    }catch(Exception){writer.WriteLine(ser.Serialize(new{jsonrpc="2.0",id=id,error=new{code=-32602,message="Invalid request"}}));}
   }
  }
 }
}
}
