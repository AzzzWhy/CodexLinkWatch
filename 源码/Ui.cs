using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace LinkWatch {
internal static class Ui {
 internal const string Version="1.3.0";
 internal const string Auto="auto", Chinese="zh-CN", English="en";
 static string PreferenceFile { get { return Path.Combine(Home.Root,"language.txt"); } }
 static string preference=ReadPreference();
 internal static string Preference { get { return preference; } }
 internal static string Code { get { return Resolve(preference,CultureInfo.CurrentUICulture); } }
 internal static string Name { get { return L("Codex 流量卫士","Codex LinkWatch"); } }
 internal static string L(string zh,string en){return Code==Chinese?zh:en;}
 internal static string F(string zh,string en,params object[] values){
  return String.Format(CultureInfo.InvariantCulture,L(zh,en),values);
 }
 internal static string Resolve(string p,CultureInfo system){
  if(p==Chinese||p==English)return p;
  return system.TwoLetterISOLanguageName=="zh"?Chinese:English;
 }
 static string ReadPreference(){
  try{
   var f=new FileInfo(PreferenceFile);
   if(f.Exists&&f.Length<=64){
    string value=File.ReadAllText(f.FullName).Trim();
    if(value==Chinese||value==English)return value;
   }
  }catch(IOException){}catch(UnauthorizedAccessException){}catch(System.Security.SecurityException){}
  return Auto;
 }
 internal static void Refresh(){preference=ReadPreference();}
 internal static bool Select(string value){
  if(value!=Auto&&value!=Chinese&&value!=English)throw new ArgumentException("Invalid language");
  preference=value;
  try{Home.Atomic(PreferenceFile,value);return true;}
  catch(Exception ex){Home.Error("language",ex);return false;}
 }
 // The monitor keeps its existing protocol state and audit identifiers.
 // Only translate at the display and summary boundaries, including events
 // collected before a language switch.
 internal static string ModeCode(string value){
  switch(value){case "失败":return "FAILED";case "验证中":return "VERIFYING";default:return value;}
 }
 internal static string Mode(string value){
  if(value=="失败")return L("失败","Failed");
  if(value=="验证中")return L("验证中","Verifying");
  return value;
 }
 internal static string Message(string raw){
  if(Code==Chinese||String.IsNullOrEmpty(raw))return raw;
  string result;
  if(EnglishText.TryGetValue(raw,out result))return result;
  const string blocked="，已拦截 HTTP 回退",fallback="后回退",retry="。空闲后再点重开。";
  if(raw.EndsWith(blocked,StringComparison.Ordinal))
   return Message(raw.Substring(0,raw.Length-blocked.Length))+". HTTP fallback blocked";
  if(raw.EndsWith(fallback,StringComparison.Ordinal))
   return Message(raw.Substring(0,raw.Length-fallback.Length))+". Switched to HTTPS";
  if(raw.EndsWith(retry,StringComparison.Ordinal))
   return Message(raw.Substring(0,raw.Length-retry.Length))+". Retry when all tasks are idle.";
  if(raw.StartsWith("有任务运行中 · ",StringComparison.Ordinal))return "Task running · "+raw.Substring("有任务运行中 · ".Length);
  if(raw.StartsWith("会话状态尚未确认 · ",StringComparison.Ordinal))return "Thread status unknown · "+raw.Substring("会话状态尚未确认 · ".Length);
  return raw;
 }
 static readonly Dictionary<string,string> EnglishText=new Dictionary<string,string>(StringComparer.Ordinal){
  {"长连接回退","Switched to HTTPS"},
  {"检测到模型 HTTPS 请求","Model request sent over HTTPS"},
  {"TLS 握手中断","TLS handshake interrupted"},
  {"长连接请求超时","WSS request timed out"},
  {"服务器拒绝协议升级","Server rejected the WebSocket upgrade"},
  {"握手未完成","Handshake incomplete"},
  {"已拦截 HTTP 回退，下一次仍尝试 WSS","HTTP fallback blocked. The next request will try WSS again"},
  {"请求超过 WSS 消息限制，已拦截 HTTP 回退","WSS message too large. HTTP fallback blocked"},
  {"已重新复用连接","Connection reused again"},
  {"已复用连接","Connection reused"},
  {"日志不可读，暂停判断","Cannot read local logs. Connection status is unavailable."},
  {"活动会话过多，暂不重开","Too many active threads to restart safely"},
  {"无法确认会话状态","Could not verify the thread state"},
  {"部分任务记录无法核实","Some task records could not be verified"},
  {"请求刚结束，请稍后再试","A request just finished"},
  {"状态不完整，不执行重开","Incomplete task data. Restart cancelled"},
  {"未安装 WSS 专用版，不会切换或关闭。","WSS-only engine missing. Codex will stay open."},
  {"专用版文件校验失败。保持原窗口，不启动未验证程序。","The WSS-only files failed verification. Codex will stay open."},
  {"找不到官方桌面端的启动别名，未退出。","The official app execution alias is missing. Codex will stay open."},
  {"检测到独立后台配置，不覆盖现有连接。","A custom server is configured. The existing connection is unchanged."},
  {"需要 64 位 Windows。","64-bit Windows is required."},
  {"请只保留一个可操作的 Codex 主窗口，再点重开。","Leave one Codex main window open, then try again."},
  {"窗口焦点变化，已取消。请先打开 Codex，再点重开并稍候。","Focus changed. Open Codex, click Restart again and keep the window active."},
  {"有按键未松开，请松开后重试。","Release all keys, then try again."},
  {"Windows 拒绝退出快捷键，未强制结束。","Windows rejected the quit shortcut. No process was forced to close."},
  {"无法确认原会话的连接进程，已取消。","Could not verify the original backend. Restart cancelled."},
  {"无法唯一匹配原会话，未退出。","Could not identify the original thread. Codex will stay open."},
  {"无法确认本机 Codex 启动入口，未退出。","Could not verify the launcher. Codex will stay open."},
  {"目标已变化或连接已恢复，未退出。","The target changed or the connection recovered. Codex will stay open."},
  {"无法核实连接状态，未退出。","Could not check the connection. Codex will stay open."},
  {"本次未退出，请检查窗口和任务状态。","Codex is still open. Check your windows and running tasks."},
  {"正在核对原会话、连接进程和所有任务…","Checking the original thread, backend and running tasks…"},
  {"正在调用 Codex 的退出命令，请保持窗口焦点。","Requesting a normal Codex exit. Keep the window focused."},
  {"等待 Codex 退出。若出现确认框，请在 Codex 中确认。","Waiting for Codex to close. Confirm in Codex if prompted."},
  {"请在 Codex 确认退出，或从应用菜单退出。卫士仍在等待。","Confirm in Codex or quit from its menu. LinkWatch is still waiting."},
  {"原进程仍在运行。请检查退出确认框，处理后再重试。","Codex is still running. Check for an exit prompt, then try again."},
  {"主程序已退出，等待旧连接进程结束…","Codex closed. Waiting for the previous backend to exit…"},
  {"连接后台尚未退出。未强制结束，请稍后打开 Codex。","The backend is still running. Wait for it to exit before reopening Codex."},
  {"旧连接已结束，准备打开原会话。","Previous backend closed. Preparing to reopen the thread."},
  {"无法保存验证标记，继续打开原会话。","Could not save the verification marker. Reopening the thread."},
  {"已提交打开原会话的请求，等待新进程…","Requested the original thread. Waiting for the new process…"},
  {"未能定位原会话，正在打开 Codex。","Could not locate the original thread. Opening Codex."},
  {"已使用桌面入口，等待新的 Codex 进程…","Launched from the desktop. Waiting for the new Codex process…"},
  {"未检测到新进程，可从桌面重新打开 Codex。","No new process detected. Reopen Codex from the desktop."},
  {"已检测到新主窗口，正在核对新连接进程…","New window detected. Checking its backend…"},
  {"新进程已确认，等待原会话的 WSS 复用记录。","New process verified. Waiting for WSS reuse in the original thread."},
  {"新进程已确认，请打开原会话，等待 WSS 复用记录。","New process verified. Open the original thread and wait for WSS reuse."},
  {"窗口已打开，未核实新连接后台。请查看原会话状态。","Window opened. Could not verify the new backend. Check the original thread."},
  {"请求刚结束，正在等连接空闲。请保持面板在前台。","Waiting for the connection to go idle. Keep this panel in front."},
  {"没有找到唯一的原会话，将打开桌面主页。","Could not identify the original thread. Opening the Codex home screen."},
  {"原会话链接不可用，将打开桌面主页。","The thread link is unavailable. Opening the Codex home screen."},
  {"上次切换未通过核验，请检查左下角的现用版本。","Could not verify the switch. Check the active engine before sending anything."},
  {"请检查网络后重试。专用版不会改走 HTTPS。","Check your network and retry. The WSS-only engine blocks HTTP fallback."},
  {"已核实原会话复用 WSS。","WSS reuse confirmed in the original thread."},
  {"当前会话已重新复用 WSS。","This thread is reusing WSS again."},
  {"后台版本未通过核验。请先不要发送消息，检查当前版本。","Backend verification failed. Check the active engine before sending anything."},
  {"已核实官方原版，保留自动回退。","Official engine verified. Automatic fallback is available."},
  {"已核实 WSS 专用版，请打开保存的会话。","WSS-only engine verified. Open your saved thread."},
  {"已核实 WSS 专用版。等待原会话的真实连接记录。","WSS-only engine verified. Waiting for activity in the original thread."},
  {"Codex 已退出，请从桌面重新打开。","Codex closed. Reopen it from the desktop."},
  {"重开未完成，未强制结束。可在记录里查看失败步骤。","Restart incomplete. No process was forced to close. Check the activity log."}
 };
}
}
