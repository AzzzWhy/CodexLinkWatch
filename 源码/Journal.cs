using System;
using System.IO;
using System.Text;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Management;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using System.Web.Script.Serialization;
using System.Reflection;
using System.Security.Principal;
using System.Threading.Tasks;

[assembly:AssemblyTitle("Codex LinkWatch · 流量卫士")]
[assembly:AssemblyVersion("1.3.0.0")]
[assembly:AssemblyProduct("Codex Link Watch")]

namespace LinkWatch {
internal sealed class ReadDb : IDisposable {
 const string Lib="winsqlite3.dll";
 [DllImport(Lib)] static extern int sqlite3_open_v2(byte[] fn,out IntPtr db,int flags,IntPtr vfs);
 [DllImport(Lib)] static extern int sqlite3_busy_timeout(IntPtr db,int n);
 [DllImport(Lib)] static extern int sqlite3_close_v2(IntPtr db);
 [DllImport(Lib)] static extern int sqlite3_prepare_v2(IntPtr db,byte[] sql,int n,out IntPtr stmt,IntPtr tail);
 [DllImport(Lib)] static extern int sqlite3_step(IntPtr stmt);
 [DllImport(Lib)] static extern int sqlite3_finalize(IntPtr stmt);
 [DllImport(Lib)] static extern IntPtr sqlite3_column_text16(IntPtr stmt,int col);
 [DllImport(Lib)] static extern int sqlite3_column_count(IntPtr stmt);
 IntPtr handle;
 static byte[] U(string s){return Encoding.UTF8.GetBytes(s+"\0");}
 internal ReadDb(string name){
  if(!File.Exists(name))throw new IOException("没有可读的本机日志");
  int n=sqlite3_open_v2(U(name),out handle,1|0x10000,IntPtr.Zero);
  if(n!=0){Dispose();throw new IOException("日志打开失败 "+n);}
  sqlite3_busy_timeout(handle,350);
 }
 internal List<string[]> Query(string sql){
  var rows=new List<string[]>(); IntPtr st;
  int n=sqlite3_prepare_v2(handle,U(sql),-1,out st,IntPtr.Zero);
  if(n!=0)throw new IOException("日志格式不支持 "+n);
  try{
   int count=sqlite3_column_count(st);
   while((n=sqlite3_step(st))==100){
    var row=new string[count];
    for(int i=0;i<count;i++){var ptr=sqlite3_column_text16(st,i);row[i]=ptr==IntPtr.Zero?"":Marshal.PtrToStringUni(ptr);}
    rows.Add(row);
   }
   if(n!=101)throw new IOException("日志繁忙 "+n);
  }finally{sqlite3_finalize(st);}
  return rows;
 }
 public void Dispose(){if(handle!=IntPtr.Zero)sqlite3_close_v2(handle);handle=IntPtr.Zero;}
}
internal static class Home {
 internal static readonly string Codex=Environment.GetEnvironmentVariable("CODEX_HOME")??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".codex");
 internal static readonly string Root=Path.Combine(Codex,"link-watch");
 internal const string Aumid=@"shell:AppsFolder\OpenAI.Codex_2p2nqsd0c76g0!App";
 internal static string DB(string which){
  var ok=Directory.GetFiles(Codex,which+"_*.sqlite").Where(f=>Regex.IsMatch(Path.GetFileName(f),"^"+which+@"_\d+\.sqlite$")).OrderByDescending(f=>File.GetLastWriteTimeUtc(f)).FirstOrDefault();
  if(ok==null)throw new IOException("未找到 "+which+" 日志");
  return ok;
 }
 internal static string Exe {get{return Assembly.GetExecutingAssembly().Location;}}
 internal static long Now {get{return DateTimeOffset.UtcNow.ToUnixTimeSeconds();}}
 internal static string Local(long t){return t<=0?"—":DateTimeOffset.FromUnixTimeSeconds(t).ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture);}
 internal static string MB(long n){return n>=1000000000?(n/1e9).ToString("0.00",CultureInfo.InvariantCulture)+" GB":(n/1e6).ToString("0.00",CultureInfo.InvariantCulture)+" MB";}
 internal static void Atomic(string dest,string s){
  Directory.CreateDirectory(Path.GetDirectoryName(dest));
  string f=dest+"."+Guid.NewGuid().ToString("N")+".tmp";
  File.WriteAllText(f,s,new UTF8Encoding(false));
  try{if(File.Exists(dest))File.Replace(f,dest,null);else File.Move(f,dest);}
  finally{if(File.Exists(f))File.Delete(f);}
 }
 internal static void Add(string f,string header,List<string> rows){
  if(rows.Count==0)return;
  using(var fs=new FileStream(f,FileMode.Append,FileAccess.Write,FileShare.ReadWrite))
  using(var wr=new StreamWriter(fs,new UTF8Encoding(true))){
   if(fs.Length==0)wr.WriteLine(header);foreach(var s in rows)wr.WriteLine(s);
  }
 }
 internal static long Num(string s){long n;return long.TryParse(s,out n)?n:0;}
 internal static string Json(object o){return new JavaScriptSerializer().Serialize(o);}
 internal static void Error(string category,Exception x){
  try{Directory.CreateDirectory(Root);File.AppendAllText(Path.Combine(Root,"diagnostics.log"),Local(Now)+" "+category+" "+x.GetType().Name+" "+x.HResult+Environment.NewLine);}catch{}
 }
 internal static bool IsDesktop(Process p){
  try{return p.ProcessName.Equals("ChatGPT",StringComparison.OrdinalIgnoreCase)&&p.SessionId==Process.GetCurrentProcess().SessionId&&Regex.IsMatch(p.MainModule.FileName,@"\\WindowsApps\\OpenAI\.Codex_[^\\]+\\app\\ChatGPT\.exe$",RegexOptions.IgnoreCase);}
  catch{return false;}
 }
 internal static Process Desktop(long earliestUtc=0){
  Process best=null;bool visible=false;DateTime oldest=DateTime.MaxValue;
  foreach(var p in Process.GetProcessesByName("ChatGPT")){
   try{
    if(!IsDesktop(p)||p.HasExited)continue;
    bool window=p.MainWindowHandle!=IntPtr.Zero;
    DateTime began=p.StartTime;
    if(began.ToUniversalTime().Ticks<earliestUtc)continue;
    if(best==null||(window&&!visible)||(window==visible&&began<oldest)){
     if(best!=null)best.Dispose();
     best=p;visible=window;oldest=began;
    }
   }catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}catch(ArgumentException){}
   finally{if(best!=p)p.Dispose();}
  }
  return best;
 }
 internal static bool Running(){
  var ps=Process.GetProcessesByName("ChatGPT");
  try{return ps.Any(IsDesktop);}finally{foreach(var p in ps)p.Dispose();}
 }
 internal static void StartDesktop(){
  Process.Start(new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),Aumid){UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden});
 }
}
internal class LinkEvent {
 public long id,stamp,raw,bytes;
 public string thread,kind;
 internal string CSV(){return string.Join(",",id,Home.Local(stamp),thread,kind,raw,bytes);}
 public static LinkEvent From(string[] r){return new LinkEvent{id=Home.Num(r[0]),stamp=Home.Num(r[1]),thread=r[2],kind=r[3],raw=Home.Num(r[4]),bytes=Home.Num(r[5])};}
}
internal class Protocol {
 internal string thread="",mode="IDLE",reason="",failure="";
 internal long seen,whenHTTP,whenWSS,charged;
 internal int posts;
 internal bool warning;
 internal bool Feed(LinkEvent e){
  bool was=warning; seen=e.stamp;thread=e.thread;
  switch(e.kind){
   case "FALLBACK":case "HTTP_BODY":case "HTTP":
    mode="HTTPS";whenHTTP=seen;warning=true;
    if(e.kind=="FALLBACK")reason=failure==""?"长连接回退":failure+"后回退";
    else if(!was)reason="检测到模型 HTTPS 请求";
    if(e.kind=="HTTP_BODY"){posts++;charged+=e.bytes;}
    break;
   case "WS_TLS_EOF":mode="失败";failure=reason="TLS 握手中断";break;
   case "WS_TIMEOUT":mode="失败";failure=reason="长连接请求超时";break;
   case "WS_DENIED":mode="失败";failure=reason="服务器拒绝协议升级";break;
   case "WS_FAIL":mode="失败";reason="握手未完成";break;
   case "WS_BLOCKED":mode="失败";warning=false;reason=failure==""?"已拦截 HTTP 回退，下一次仍尝试 WSS":failure+"，已拦截 HTTP 回退";break;
   case "WS_TOO_LARGE":mode="失败";warning=false;reason="请求超过 WSS 消息限制，已拦截 HTTP 回退";break;
   case "WS_TRY":mode="验证中";break;
   case "WS_AUTH":if(mode!="失败")mode="验证中";break;
   case "WS_REUSED":
    whenWSS=seen;failure="";mode="WSS";warning=false;reason=was?"已重新复用连接":"已复用连接";
    break;
  }
  return !was&&warning;
 }
}
internal class Counter {
 internal long read,write;
 internal string category;
 internal static Dictionary<string,Counter> Capture(){
  var list=new Dictionary<string,Counter>();
  foreach(var a in NetworkInterface.GetAllNetworkInterfaces()){
   if(a.OperationalStatus!=OperationalStatus.Up||a.NetworkInterfaceType==NetworkInterfaceType.Loopback)continue;
   try{
    string group=Regex.IsMatch(a.Name+" "+a.Description,@"vpn|tunnel|\btun\b|wintun|tap-windows|wireguard|clash|虚拟|v2ray|mihomo",RegexOptions.IgnoreCase)?"tunnel":(
      (a.NetworkInterfaceType==NetworkInterfaceType.Ethernet||a.NetworkInterfaceType==NetworkInterfaceType.Wireless80211)&&!Regex.IsMatch(a.Description,@"vEthernet|hyper-v|virtual|vmware|loopback|bluetooth|virtualbox",RegexOptions.IgnoreCase)?"adapter":"other");
    var n=a.GetIPv4Statistics();
    list[a.Id]=new Counter{read=n.BytesReceived,write=n.BytesSent,category=group};
   }catch(NetworkInformationException){}
  }return list;
 }
 internal static long[] Delta(Dictionary<string,Counter> a,Dictionary<string,Counter> b){
  long[] d=new long[4];
  foreach(var kv in b){Counter q;if(!a.TryGetValue(kv.Key,out q))continue;Counter n=kv.Value;if(q.category!=n.category||q.category=="other")continue;
   int off=q.category=="tunnel"?2:0;
   if(n.read>=q.read)d[off]+=n.read-q.read;
   if(n.write>=q.write)d[off+1]+=n.write-q.write;
  }return d;
 }
}
internal class Journal {
 // 白名单事件，SQL 只返回分类、时间、匿名会话标记和数字。不会取回请求正文。
 internal const string QueryText=@"SELECT id,ts,substr(thread_id,1,8)||substr(thread_id,-6,6),
 CASE
 WHEN target IN('codex_core::client','codex_core::responses_retry','codex_api::endpoint::responses_websocket','codex_core::session::turn') AND instr(feedback_log_body,'tls handshake eof')>0 AND instr(feedback_log_body,'falling back to HTTP')=0 THEN 'WS_TLS_EOF'
 WHEN target='codex_core::client' AND instr(feedback_log_body,'WSS-only:')>0 AND instr(feedback_log_body,'http_status_code=426')>0 THEN 'WS_DENIED'
 WHEN target='codex_core::client' AND instr(feedback_log_body,'WSS-only:')>0 AND instr(feedback_log_body,'request_timeout')>0 THEN 'WS_TIMEOUT'
 WHEN target='codex_core::client' AND instr(feedback_log_body,'WSS-only:')>0 AND instr(feedback_log_body,'websocket_message_too_large')>0 THEN 'WS_TOO_LARGE'
 WHEN target='codex_core::client' AND instr(feedback_log_body,'WSS-only:')>0 THEN 'WS_BLOCKED'
 WHEN target='codex_core::client' AND instr(feedback_log_body,'falling back to HTTP')>0 THEN 'FALLBACK'
 WHEN target='codex_http_client::request' AND instr(feedback_log_body,'transport=""responses_http""')>0 AND instr(feedback_log_body,'post_compression_bytes=')>0 THEN 'HTTP_BODY'
 WHEN target='codex_api::endpoint::responses_websocket' AND instr(feedback_log_body,'failed to connect to Responses WebSocket')>0 THEN 'WS_FAIL'
 WHEN target='codex_api::endpoint::responses_websocket' AND instr(feedback_log_body,'connecting to Responses WebSocket')>0 THEN 'WS_TRY'
 WHEN target='feedback_tags' AND instr(feedback_log_body,'transport=""responses_http""')>0 AND instr(feedback_log_body,'endpoint=""/responses""')>0 THEN 'HTTP'
 WHEN target='feedback_tags' AND instr(feedback_log_body,'transport=""responses_websocket""')>0 AND instr(feedback_log_body,'auth_connection_reused=""true""')>0 THEN 'WS_REUSED'
 WHEN target='feedback_tags' AND instr(feedback_log_body,'transport=""responses_websocket""')>0 AND instr(feedback_log_body,'endpoint=""/responses""')>0 THEN 'WS_AUTH'
 ELSE '' END AS ev,
 CASE WHEN target='codex_http_client::request' THEN CAST(substr(feedback_log_body,instr(feedback_log_body,'pre_compression_bytes=')+length('pre_compression_bytes='),22) AS INTEGER) ELSE 0 END,
 CASE WHEN target='codex_http_client::request' THEN CAST(substr(feedback_log_body,instr(feedback_log_body,'post_compression_bytes=')+length('post_compression_bytes='),22) AS INTEGER) ELSE 0 END
 FROM logs WHERE id>{0} AND id<={1} AND ts>={2} AND thread_id IS NOT NULL AND target IN('codex_core::client','codex_core::responses_retry','codex_core::session::turn','codex_http_client::request','codex_api::endpoint::responses_websocket','feedback_tags') AND ev<>'' ORDER BY id";
 internal readonly WireLedger wire;
 internal bool OtherDesktop;
 internal long start,cursor,total,last,stamp,raw;
 internal string folder;internal string error="";
 internal int posts;internal long[] net=new long[4];internal DateTime since;
 internal readonly List<LinkEvent> all=new List<LinkEvent>();
 internal readonly Dictionary<string,Protocol> sessions=new Dictionary<string,Protocol>();
 internal Protocol Current=new Protocol();
 internal DateTime refreshed=DateTime.MinValue;
 Dictionary<string,Counter> previous;
 DateTime lastNet=DateTime.MinValue;
 internal string Restored="";
 internal static string Short(string key){return key.Length<12?key:key.Substring(0,8)+"·"+key.Substring(key.Length-6);}
 internal string Awaiting="",Verified="",Engine="unknown";
 internal long afterRestart=0;
 // Keep the selected thread distinct from the last thread that produced an event.
 // The panel and both JSON snapshots use this one selection rule.
 string selected="";
 internal string Selected {
  get{return selected;}
  set{if(selected!=value){selected=value;lastStatus=-1;}}
 }
 internal Protocol Display {
  get{
   string tag=Awaiting!=""?Awaiting:Selected!=""?Selected:ToRecover();
   if(tag=="")return Current;
   Protocol entry;
   return sessions.TryGetValue(tag,out entry)?entry:new Protocol{thread=tag};
  }
 }
 internal string ToRecover(){
  if(Awaiting!="")return Awaiting;
  Protocol p=sessions.Values.Where(k=>k.warning&&(k.seen>Home.Now-1800||k==Current)).OrderByDescending(k=>k.seen).FirstOrDefault();
  return p==null?"":p.thread;
 }
 internal void Track(string tag,long from){
  if(!Regex.IsMatch(tag,"^[a-fA-F0-9]{14}$"))throw new ArgumentException("thread");
  Awaiting=tag;afterRestart=from;Verified="";
  Home.Atomic(Path.Combine(Path.GetDirectoryName(folder),"reconnect.txt"),tag+"|"+from.ToString(CultureInfo.InvariantCulture));
 }
 public Journal(DateTime began,string root){
  wire=new WireLedger(root,began);
  since=began;start=new DateTimeOffset(began).ToUnixTimeSeconds();
  var token=Path.Combine(root,"reconnect.txt");
  if(File.Exists(token)&&File.GetLastWriteTime(token)>DateTime.Now.AddHours(-12)){
   string request=File.ReadAllText(token).Trim();
   var fields=request.Split('|');
   if(Regex.IsMatch(fields[0],"^[a-fA-F0-9]{14}$")&&fields.Length<=2){
    afterRestart=fields.Length==1?start:Home.Num(fields[1]);
    if(afterRestart>0&&start>=afterRestart-2)Awaiting=fields[0];
   }
  }
  folder=Path.Combine(root,began.ToString("yyyy-MM-dd_HHmmss",CultureInfo.InvariantCulture));
  Directory.CreateDirectory(folder);
  var file=Path.Combine(folder,"requests.csv");
  if(File.Exists(file)){
   foreach(var line in File.ReadLines(file).Skip(1)){
    var q=line.Split(','); DateTime dt;
    if(q.Length!=6||!DateTime.TryParseExact(q[1],"yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture,DateTimeStyles.AssumeLocal,out dt))continue;
    var e=new LinkEvent{id=Home.Num(q[0]),stamp=new DateTimeOffset(dt).ToUnixTimeSeconds(),thread=q[2],kind=q[3],raw=Home.Num(q[4]),bytes=Home.Num(q[5])};
    if(e.id<=cursor||e.thread.Length!=14)continue;
    Ingest(e);cursor=e.id;
   }
  }
  // A monitor update may resume the exact same desktop and request journal.
  var snapshot=Path.Combine(root,"current.json");
  if(Awaiting==""&&Verified==""&&File.Exists(snapshot)){
   try{
    var lastState=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(File.ReadAllText(snapshot));
    object started,confirmed;Protocol state;
    if(lastState!=null&&lastState.TryGetValue("started",out started)&&lastState.TryGetValue("confirmedThread",out confirmed)
       &&(started as string)==Home.Local(start)&&confirmed is string&&sessions.TryGetValue((string)confirmed,out state)
       &&state.mode=="WSS"&&!state.warning&&state.whenWSS>=start)Verified=(string)confirmed;
   }catch(IOException){}catch(ArgumentException){}catch(InvalidOperationException){}catch(UnauthorizedAccessException){}
  }
  file=Path.Combine(folder,"adapters.csv");
  if(File.Exists(file))foreach(var line in File.ReadLines(file).Skip(1)){
   var q=line.Split(',');if(q.Length==5)for(int i=0;i<4;i++)net[i]+=Home.Num(q[i+1]);
  }
  previous=Counter.Capture();lastNet=DateTime.Now;
 }
 internal void Ingest(LinkEvent e){
  Protocol p;
  if(!sessions.TryGetValue(e.thread,out p))sessions[e.thread]=p=new Protocol();
  if(Awaiting!=""&&e.thread==Awaiting&&e.stamp<afterRestart)return;
  bool prev=p.warning;p.Feed(e);Current=p;
  if(Verified==e.thread&&(p.warning||p.mode=="失败"))Verified="";
  if(prev&&!p.warning&&e.kind=="WS_REUSED")Restored=e.thread;
  if(Awaiting!=""&&e.thread==Awaiting&&e.kind=="WS_REUSED"&&e.stamp>=afterRestart){
   Verified=e.thread;
   Restored=Awaiting;Awaiting="";
   Home.Atomic(Path.Combine(Path.GetDirectoryName(folder),"reconnect.txt"),"");
   Home.Add(Path.Combine(folder,"actions.csv"),"local_time,action",new List<string>{Home.Local(e.stamp)+",ws_reuse_verified_same_thread"});
  }
  if(e.kind=="HTTP_BODY"){posts++;last=e.bytes;total+=e.bytes;raw+=e.raw;stamp=e.stamp;}
  all.Add(e);
 }
 public void Scan(){
  try{
   List<string[]> rows;long lastRow;
   using(var db=new ReadDb(Home.DB("logs"))){
    lastRow=Home.Num(db.Query("SELECT max(id) FROM logs")[0][0]);
    if(lastRow<cursor)throw new IOException("日志序号改变");
    if(lastRow==cursor)rows=new List<string[]>();else rows=db.Query(string.Format(CultureInfo.InvariantCulture,QueryText,cursor,lastRow,start));
   }
   var add=new List<string>();
   foreach(var r in rows){
    if(!Regex.IsMatch(r[2],"^[0-9a-fA-F]{14}$"))continue;
    var e=LinkEvent.From(r);if(e.id<=cursor||e.bytes<0)continue;
    Ingest(e);add.Add(e.CSV());cursor=e.id;
   }
   Home.Add(Path.Combine(folder,"requests.csv"),"row_id,local_time,thread_tag,signal,raw_body_bytes,zstd_body_bytes",add);
   cursor=lastRow;error="";refreshed=DateTime.Now;
  }catch(Exception ex){if(error=="")Home.Error("log",ex);error="日志不可读，暂停判断";}
  bool timed=DateTime.Now.Subtract(lastNet).TotalSeconds>=5;
  if(timed){
   var cur=Counter.Capture();
   long[] d=Counter.Delta(previous,cur);
   for(int i=0;i<4;i++)net[i]+=d[i];previous=cur;lastNet=DateTime.Now;
   Home.Add(Path.Combine(folder,"adapters.csv"),"local_time,physical_rx,physical_tx,tunnel_rx,tunnel_tx",new List<string>{Home.Local(Home.Now)+","+string.Join(",",d)});
  }
  bool changed=wire.Scan(Home.Now);
  if(changed||timed||!File.Exists(Path.Combine(folder,"summary.json"))||lastStatus!=all.Count){
   SaveSummary();
   lastStatus=all.Count;
  }
 }
 internal void SaveSummary(){
  var json=Summary();
  Home.Atomic(Path.Combine(folder,"summary.json"),json);
  Home.Atomic(Path.Combine(Path.GetDirectoryName(folder),"current.json"),json);
 }
 int lastStatus=-1;
 public long Recent(){long limit=Home.Now-600;return all.Where(x=>x.kind=="HTTP_BODY"&&x.stamp>=limit).Sum(x=>x.bytes);}
 internal string Summary(){
  var display=Display;
  return Home.Json(new{started=Home.Local(start),engine=Engine,otherDesktop=OtherDesktop,observed=Home.Local(Home.Now),awaitingWS=Awaiting,confirmedThread=Verified,uiLanguage=Ui.Code,displayModeCode=error==""?Ui.ModeCode(display.mode):"UNKNOWN",displayMode=error==""?Ui.Mode(display.mode):"UNKNOWN",displayThread=display.thread,readOk=error=="",modeCode=error==""?Ui.ModeCode(Current.mode):"UNKNOWN",mode=error==""?Ui.Mode(Current.mode):"UNKNOWN",latestThread=Current.thread,latestAt=Home.Local(Current.seen),httpRequests=posts,httpBodyBytes=total,httpUncompressed=raw,lastHTTPBody=last,lastHTTPTime=Home.Local(stamp),recent600sBytes=Recent(),physicalRx=net[0],physicalTx=net[1],vpnRx=net[2],vpnTx=net[3],adaptersFrom=Ui.L("监测开启时","Monitor start"),websocketStatus=wire.State,websocketBytes=wire.Measured(wire.Total),websocketRxBytes=wire.Measured(wire.rx),websocketTxBytes=wire.Measured(wire.tx),websocketRecent600sBytes=wire.Measured(wire.Recent),websocketRecent600sRxBytes=wire.Measured(wire.rx600),websocketRecent600sTxBytes=wire.Measured(wire.tx600),websocketFirstSample=Home.Local(wire.firstMs/1000),websocketLastSample=Home.Local(wire.lastMs/1000),websocketScope="local metered Responses WSS frames across sessions since desktop start; excludes upgrade, TLS, TCP and proxy overhead",perThread=sessions.Values.OrderByDescending(x=>x.seen).Take(50).Select(x=>new{tag=x.thread,modeCode=Ui.ModeCode(x.mode),mode=Ui.Mode(x.mode),reason=Ui.Message(x.reason),failedBecause=Ui.Message(x.failure),httpCount=x.posts,compressedBytes=x.charged,seen=Home.Local(x.seen),pending=x.warning}).ToArray()});
 }
}

}
