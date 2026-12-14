using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace LinkWatch {
// Offline only. This fixture never invokes the desktop quit or activation methods.
internal static class RecoveryValidation {
 sealed class Host:IRecoveryHost {
  internal List<string> trace=new List<string>();
  internal string blocked="",reject="";internal bool oldOut=true,backendOut=true,uri=true,started=true,server=true,opened,manual;
  public Task<string> Check(){return Task.FromResult(blocked);}
  public Task<string> RequestQuit(){return Task.FromResult(reject);}
  public bool OldDesktopExited(){return oldOut;}
  public bool OldServersExited(){return backendOut;}
  public void Mark(){trace.Add("marker");}
  public Task<bool> OpenSavedThread(){opened=true;return Task.FromResult(uri);}
  public void OpenDesktop(){manual=true;}
  internal int windowsFail,serversFail;
  public bool HasReplacement(){
   if(windowsFail>0){windowsFail--;throw new InvalidOperationException("process exited");}
   return (manual||opened&&uri)&&started;
  }
  public bool Attached(){
   if(serversFail>0){serversFail--;throw new System.ComponentModel.Win32Exception(6);}
   return server&&HasReplacement();
  }
  public Task Pause(int ms){return Task.FromResult(0);}
  public void Report(string action,string note){trace.Add(action);}
 }
 static void Verify(bool ok,string message){if(!ok)throw new InvalidDataException(message);}
 static void Run(Host host,string stage){
  var c=new Recovery();
  var r=c.Run(host).GetAwaiter().GetResult();
  Verify(r==(stage=="ready")&&c.stage==stage,"stage "+stage);
  if(stage=="blocked"||stage=="quit_timeout"||stage=="server_timeout")Verify(!host.opened&&!host.manual&&!host.trace.Contains("marker"),"no early launch");
  if(r)Verify(host.trace.IndexOf("marker")>host.trace.IndexOf("old_servers_exited")&&host.trace.Last()=="new_server_verified","sequence");
 }
 internal static void CheckOffline(string scratch){
  var normal=new Host();Run(normal,"ready");Verify(!normal.manual,"single activation");
  Run(new Host{blocked="#active"},"blocked");Run(new Host{reject="focus_changed"},"blocked");
  Run(new Host{oldOut=false},"quit_timeout");Run(new Host{backendOut=false},"server_timeout");
  var fallback=new Host{uri=false};Run(fallback,"ready");Verify(fallback.manual,"fallback path");
  Run(new Host{started=false},"launch_timeout");Run(new Host{server=false},"server_unverified");
  var race=new Host{windowsFail=4,serversFail=2};Run(race,"ready");Verify(!race.manual&&race.trace.Count(t=>t=="thread_activation_accepted")==1,"no relaunch on transient read failure");
  Run(new Host{serversFail=100},"server_unverified");
  IntPtr w=new IntPtr(7);
  Verify(!NativeQuit.CanDispatch(true,w,IntPtr.Zero,false,true)&&!NativeQuit.CanDispatch(false,w,w,false,true)&&!NativeQuit.CanDispatch(true,w,w,true,true)&&!NativeQuit.CanDispatch(true,w,w,false,false)&&NativeQuit.CanDispatch(true,w,w,false,true),"focus protection");
  var keys=NativeQuit.Chord();
  Verify(Marshal.SizeOf(typeof(NativeQuit.Key))==40&&keys.All(k=>k.type==1)&&keys.Select(k=>(int)k.vk).SequenceEqual(new[]{17,81,81,17})&&keys.Select(k=>k.flags).SequenceEqual(new uint[]{0,0,2,2}),"native shortcut");
  const string tag="0123456789abcd";
  long now=Home.Now;
  var root=Path.Combine(scratch,"test-session");var start=DateTime.Now;
  var a=new Journal(start,root);
  a.Track(tag,now);
  var b=new Journal(start,root);
  b.Ingest(new LinkEvent{stamp=now+1,thread="aaaaaa22222222",kind="WS_REUSED"});
  Verify(b.Awaiting==tag&&b.Display.mode=="IDLE","different thread");
  b.Ingest(new LinkEvent{stamp=now-10,thread=tag,kind="WS_REUSED"});Verify(b.Awaiting==tag,"old evidence");
  b.Ingest(new LinkEvent{stamp=now+2,thread=tag,kind="WS_AUTH"});Verify(b.Awaiting==tag,"mere auth");
  b.Ingest(new LinkEvent{stamp=now+3,thread=tag,kind="HTTP_BODY",bytes=100});Verify(b.Awaiting==tag&&b.Display.warning,"second fallback");
  b.Ingest(new LinkEvent{stamp=now+5,thread=tag,kind="WS_REUSED"});Verify(b.Awaiting==""&&b.Verified==tag&&!b.Display.warning,"real reuse");
  var startInfo=Edition.StrictStart(Guid.Empty.ToString("D"));
  Verify(!startInfo.UseShellExecute&&startInfo.EnvironmentVariables["CODEX_CLI_PATH"]==Edition.Exe&&startInfo.EnvironmentVariables["CODEX_LINKWATCH_WIRE_DIR"]==Path.Combine(Home.Root,"wire")&&startInfo.Arguments=="codex://threads/"+Guid.Empty.ToString("D"),"isolated environment");
 }
 internal static object Check(Process proc,string scratch){
  CheckOffline(scratch);
  var handles=DesktopIdentity.Backends(proc);
  int num=handles.Count;foreach(var h in handles)h.Dispose();
  string target="";string env=Environment.GetEnvironmentVariable("CODEX_THREAD_ID");Guid g;
  if(Guid.TryParseExact(env,"D",out g)){
   target=DesktopIdentity.Resolve(env.Substring(0,8)+env.Substring(env.Length-6));Verify(target==env,"resolve thread without launch");
  }
  bool support=DesktopIdentity.Protocol(target==""?Guid.Empty.ToString("D"):target,true);
  return new{engineCheck=Edition.Check(),activeStrict=Edition.Inspect(proc),flowChecks=10,sessionChecks=5,window=NativeQuit.UniqueWindow(proc).ToInt64(),backendCount=num,protocolAvailable=support,resolved=target!="",noLiveQuit=true};
 }
}
}