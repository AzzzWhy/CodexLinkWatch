using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace LinkWatch {
internal interface IRecoveryHost {
 Task<string> Check();
 Task<string> RequestQuit();
 bool OldDesktopExited();
 bool OldServersExited();
 void Mark();
 Task<bool> OpenSavedThread();
 void OpenDesktop();
 bool HasReplacement();
 bool Attached();
 Task Pause(int ms);
 void Report(string action,string note);
}
internal sealed class Recovery {
 internal string stage="pending";
 internal bool issued,closed,attached,deepLink;
 internal static string Explain(string code){
  switch(code){
   case "engine_missing":return "未安装 WSS 专用版，不会切换或关闭。";
   case "engine_mismatch":return "专用版文件校验失败。保持原窗口，不启动未验证程序。";
   case "alias_missing":return "找不到官方桌面端的启动别名，未退出。";
   case "custom_server":return "检测到独立后台配置，不覆盖现有连接。";
   case "wrong_arch":return "需要 64 位 Windows。";
   case "window_not_unique":return "请只保留一个可操作的 Codex 主窗口，再点重开。";
   case "window_changed":case "focus_changed":case "focus_denied":return "窗口焦点变化，已取消。请先打开 Codex，再点重开并稍候。";
   case "keys_down":return "有按键未松开，请松开后重试。";
   case "shortcut_rejected":return "Windows 拒绝退出快捷键，未强制结束。";
   case "no_server":return "无法确认原会话的连接进程，已取消。";
   case "missing_thread":return "无法唯一匹配原会话，未退出。";
   case "missing_launcher":return "无法确认本机 Codex 启动入口，未退出。";
   case "recovered":return "目标已变化或连接已恢复，未退出。";
   case "log_error":return "无法核实连接状态，未退出。";
   default:return "本次未退出，请检查窗口和任务状态。";
  }
 }
 // A desktop child may disappear between enumeration and inspecting its window.
 // Retry only process checks, never quit or launch operations.
 static bool Probe(Func<bool> read){
  try{return read();}
  catch(InvalidOperationException){return false;}
  catch(System.ComponentModel.Win32Exception){return false;}
  catch(ArgumentException){return false;}
 }
 internal async Task<bool> Run(IRecoveryHost host){
  stage="checking";
  host.Report("restart_clicked","正在核对原会话、连接进程和所有任务…");
  string denied=await host.Check();
  if(denied!=""){
   stage="blocked";
   host.Report("blocked_"+(denied.StartsWith("#")?"busy":denied),denied.StartsWith("#")?denied.Substring(1):Explain(denied));return false;
  }
  stage="quitting";
  host.Report("request_menu_quit","正在调用 Codex 的退出命令，请保持窗口焦点。");
  denied=await host.RequestQuit();
  if(denied!=""){stage="blocked";host.Report("quit_"+denied,Explain(denied));return false;}
  issued=true;host.Report("quit_shortcut_sent","等待 Codex 退出。若出现确认框，请在 Codex 中确认。");
  for(int i=0;i<180&&!host.OldDesktopExited();i++){
   if(i==24)host.Report("waiting_for_exit","请在 Codex 确认退出，或从应用菜单退出。卫士仍在等待。");
   await host.Pause(250);
  }
  if(!host.OldDesktopExited()){
   stage="quit_timeout";host.Report(stage,"原进程仍在运行。请检查退出确认框，处理后再重试。");return false;
  }
  closed=true;host.Report("old_desktop_exited","主程序已退出，等待旧连接进程结束…");
  for(int i=0;i<160&&!host.OldServersExited();i++)await host.Pause(250);
  if(!host.OldServersExited()){
   stage="server_timeout";host.Report(stage,"连接后台尚未退出。未强制结束，请稍后打开 Codex。");return false;
  }
  host.Report("old_servers_exited","旧连接已结束，准备打开原会话。");
  stage="launching";
  try{host.Mark();}catch(Exception){host.Report("recovery_marker_failed","无法保存验证标记，继续打开原会话。");}
  try{deepLink=await host.OpenSavedThread();}catch(Exception){deepLink=false;}
  host.Report(deepLink?"thread_activation_accepted":"thread_activation_unavailable",deepLink?"已提交打开原会话的请求，等待新进程…":"未能定位原会话，正在打开 Codex。");
  if(deepLink)for(int i=0;i<60&&!Probe(host.HasReplacement);i++)await host.Pause(250);
  if(!Probe(host.HasReplacement)){
   host.OpenDesktop();host.Report("desktop_launch_fallback","已使用桌面入口，等待新的 Codex 进程…");
  }
  for(int i=0;i<90&&!Probe(host.HasReplacement);i++)await host.Pause(400);
  if(!Probe(host.HasReplacement)){stage="launch_timeout";host.Report(stage,"未检测到新进程，可从桌面重新打开 Codex。");return false;}
  stage="checking_new";host.Report("new_desktop_seen","已检测到新主窗口，正在核对新连接进程…");
  for(int i=0;i<35;i++){
   if(Probe(host.Attached)){
    attached=true;stage="ready";host.Report("new_server_verified",deepLink?"新进程已确认，等待原会话的 WSS 复用记录。":"新进程已确认，请打开原会话，等待 WSS 复用记录。");
    return true;
   }
   await host.Pause(600);
  }
  stage="server_unverified";host.Report(stage,"窗口已打开，未核实新连接后台。请查看原会话状态。");return false;
 }
}

internal sealed class DesktopRecovery:IRecoveryHost,IDisposable {
 readonly Journal journal;readonly Process old;readonly IntPtr panel;readonly Action<string> update;
 readonly string tag;readonly long originalTicks;long launchedAfter;
 internal Process next;
 internal List<Process> servers=new List<Process>();
 string id="";readonly bool strict;
 internal bool? actual;
 bool switching;
 internal DesktopRecovery(Journal j,Process p,IntPtr h,string key,bool useStrict,Action<string> message){
  old=p;journal=j;tag=key;strict=useStrict;panel=h;update=message;originalTicks=p.StartTime.ToUniversalTime().Ticks;
 }
 internal static void Audit(string folder,string action){
  try{Home.Add(Path.Combine(folder,"actions.csv"),"local_time,action",new List<string>{Home.Local(Home.Now)+","+action});}
  catch(Exception ex){Home.Error("action",ex);}
 }
 public void Report(string action,string note){Audit(journal.folder,action);update(note);}
 public async Task<string> Check(){
  string block=await Task.Run(()=>Safety.Check(journal.start));
  if(block=="请求刚结束，请稍后再试"){
   Report("idle_cooldown","请求刚结束，正在等连接空闲。请保持面板在前台。");
   for(int i=0;i<13&&block=="请求刚结束，请稍后再试";i++){
    await Task.Delay(1000);block=await Task.Run(()=>Safety.Check(journal.start));
   }
  }
  if(block!="")return "#"+block+"。空闲后再点重开。";
  if(old.HasExited||NativeQuit.UniqueWindow(old)==IntPtr.Zero)return "window_not_unique";
  id=DesktopIdentity.Resolve(tag);
  if(tag!=""&&id=="")Report("thread_unavailable","没有找到唯一的原会话，将打开桌面主页。");
  if(!File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe")))return "missing_launcher";
  servers=await Task.Run(()=>DesktopIdentity.Backends(old));
  if(servers.Count==0)return "no_server";
  switching=servers.Any(p=>Edition.Strict(p.MainModule.FileName)!=strict);
  if(strict){
   var fail=await Task.Run(()=>Edition.Check());if(fail!="")return fail;
  }
  if(id!=""&&!strict&&!await Task.Run(()=>DesktopIdentity.Protocol(id,true))){id="";Report("protocol_unavailable","原会话链接不可用，将打开桌面主页。");}
  block=await Task.Run(()=>Safety.Check(journal.start));
  if(block!="")return "#"+block+"。空闲后再点重开。";
  journal.Scan();
  if(journal.error!="")return "log_error";
  if(old.HasExited||servers.Any(p=>p.HasExited))return "no_server";
  return "";
 }
 public Task<string> RequestQuit(){return NativeQuit.Request(old,panel);}
 public bool OldDesktopExited(){return old.HasExited;}
 public bool OldServersExited(){return servers.All(p=>p.HasExited);}
 internal bool OpeningThread{get{return id!="";}}
 public void Mark(){
  launchedAfter=DateTime.UtcNow.AddMilliseconds(-100).Ticks;
  if((strict||!switching)&&tag!=""&&OpeningThread)journal.Track(tag,Home.Now);
  else Home.Atomic(Path.Combine(Home.Root,"reconnect.txt"),"");
 }
 public Task<bool> OpenSavedThread(){return Task.Run(()=>{
  if(strict){Edition.StartStrict(id);return true;}
  if(id==""){Home.StartDesktop();return true;}
  return DesktopIdentity.Protocol(id,false);
 });}
 public void OpenDesktop(){if(OldDesktopExited()&&OldServersExited()&&!Home.Running()){if(strict)Edition.StartStrict("");else Home.StartDesktop();}}
 public bool HasReplacement(){
  if(next!=null){
   if(!next.HasExited)return true;
   next.Dispose();next=null;
  }
  var p=Home.Desktop(launchedAfter);if(p==null)return false;
  try{
   if(p.HasExited||p.StartTime.ToUniversalTime().Ticks<=originalTicks||p.Id==old.Id||p.MainWindowHandle==IntPtr.Zero)return false;
   next=p;return true;
  }finally{if(next!=p)p.Dispose();}
 }
 public bool Attached(){
  if(!HasReplacement())return false;
  var children=DesktopIdentity.Backends(next);
  try{
   if(children.Count==0||children.Any(p=>p.HasExited||servers.Any(prior=>prior.Id==p.Id)))return false;
   actual=Edition.Strict(children[0].MainModule.FileName);
   if(children.Any(p=>Edition.Strict(p.MainModule.FileName)!=actual.Value))return false;
   if(actual.Value!=strict||strict&&children.Any(p=>!Edition.Metered(p.MainModule.FileName)))return false;
   Edition.Save(strict);
   return true;
  }
  finally{foreach(var p in children)p.Dispose();}
 }
 public Task Pause(int ms){return Task.Delay(ms);}
 public void Dispose(){foreach(var p in servers)p.Dispose();}
}
}