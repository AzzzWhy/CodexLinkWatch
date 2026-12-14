using System;
using System.Linq;
using System.IO;
using System.Diagnostics;
using System.Collections.Generic;
using System.Management;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace LinkWatch {
// Windows app 0.177.4 registers its built-in Quit menu action as Ctrl+Q.
// Closing the last BrowserWindow can leave both the application and app-server alive.
internal static class NativeQuit {
 [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32.dll")]static extern bool IsWindowEnabled(IntPtr h);
 [DllImport("user32.dll")]static extern bool IsIconic(IntPtr h);
 [DllImport("user32.dll")]static extern bool ShowWindowAsync(IntPtr h,int how);
 [DllImport("user32.dll")]static extern IntPtr GetWindow(IntPtr h,int which);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetClassName(IntPtr h,StringBuilder dst,int n);
 [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
 [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")]static extern bool SetForegroundWindow(IntPtr h);
 [DllImport("user32.dll")]static extern short GetAsyncKeyState(int key);
 [DllImport("user32.dll")]static extern bool EnumWindows(WindowsCallback cb,IntPtr lp);
 [DllImport("dwmapi.dll")]static extern int DwmGetWindowAttribute(IntPtr h,int attr,out int value,int size);
 delegate bool WindowsCallback(IntPtr h,IntPtr lp);
 [StructLayout(LayoutKind.Explicit,Size=40)]
 internal struct Key {
  [FieldOffset(0)] public uint type;
  [FieldOffset(8)] public ushort vk;
  [FieldOffset(12)] public uint flags;
  internal Key(ushort code,bool up){type=1;vk=code;flags=up?2u:0u;}
 }
 [DllImport("user32.dll",SetLastError=true)]static extern uint SendInput(uint count,[In] Key[] keys,int size);
 internal static Key[] Chord(){return new[]{new Key(0x11,false),new Key(0x51,false),new Key(0x51,true),new Key(0x11,true)};}
 static bool Belongs(IntPtr h,int pid){
  uint id;return h!=IntPtr.Zero && GetWindowThreadProcessId(h,out id)!=0 && id==pid;
 }
 internal static bool RevealExisting(Process p){
  if(p==null)return false;
  try{
   var h=p.MainWindowHandle;
   if(h==IntPtr.Zero||!Belongs(h,p.Id))return false;
   if(IsIconic(h))ShowWindowAsync(h,9);
   SetForegroundWindow(h);return true;
  }catch(InvalidOperationException){return false;}catch(System.ComponentModel.Win32Exception){return false;}
 }
 internal static IntPtr UniqueWindow(Process owner){
  if(owner==null||owner.HasExited||!Home.IsDesktop(owner))return IntPtr.Zero;
  var hits=new List<IntPtr>();
  if(!EnumWindows(delegate(IntPtr h,IntPtr ignored){
   if(!Belongs(h,owner.Id)||!IsWindowVisible(h)||GetWindow(h,4)!=IntPtr.Zero)return true;
   var n=new StringBuilder(80);GetClassName(h,n,n.Capacity);
   if(!n.ToString().StartsWith("Chrome_WidgetWin_",StringComparison.Ordinal))return true;
   int cloaked;if(DwmGetWindowAttribute(h,14,out cloaked,4)==0&&cloaked!=0)return true;
   hits.Add(h);return true;
  },IntPtr.Zero))return IntPtr.Zero;
  return hits.Count==1&&IsWindowEnabled(hits[0])?hits[0]:IntPtr.Zero;
 }
 static bool KeyHeld(){return new[]{1,2,4,0x10,0x11,0x12,0x5b,0x5c,0x51}.Any(k=>GetAsyncKeyState(k)<0);}
 internal static bool CanDispatch(bool official,IntPtr expected,IntPtr front,bool keysDown,bool enabled){
  return official&&expected!=IntPtr.Zero&&front==expected&&!keysDown&&enabled;
 }
 // Called only by a click on the local panel. No forced exit and no background key dispatch.
 internal static async Task<string> Request(Process owner,IntPtr panel){
  if(IntPtr.Size!=8)return "wrong_arch";
  IntPtr h=UniqueWindow(owner);
  if(h==IntPtr.Zero)return "window_not_unique";
  IntPtr front=GetForegroundWindow();
  if(front!=panel&&front!=h)return "focus_changed";
  if(KeyHeld())return "keys_down";
  if(IsIconic(h)){ShowWindowAsync(h,9);await Task.Delay(140);}
  front=GetForegroundWindow();
  if(front!=panel&&front!=h)return "focus_changed";
  if(front!=h)SetForegroundWindow(h);
  for(int i=0;i<18&&GetForegroundWindow()!=h;i++)await Task.Delay(40);
  if(GetForegroundWindow()!=h)return "focus_denied";
  await Task.Delay(100);
  if(owner.HasExited||UniqueWindow(owner)!=h)return "window_changed";
  var keys=Chord();int size=Marshal.SizeOf(typeof(Key));
  bool valid=Home.IsDesktop(owner)&&Belongs(h,owner.Id)&&!owner.HasExited;
  if(!CanDispatch(valid,h,GetForegroundWindow(),KeyHeld(),IsWindowEnabled(h)))return "focus_changed";
  if(GetForegroundWindow()!=h)return "focus_changed";
  uint n=SendInput(4,keys,size);
  if(n==4)return "";
  if(n>0&&n<4){
   var releases=n==2?new[]{keys[2],keys[3]}:new[]{keys[3]};
   SendInput((uint)releases.Length,releases,size);
  }
  return "shortcut_rejected";
 }
}

internal static class DesktopIdentity {
 // Follow only the packaged app's own parent chain. A standalone CLI or a second installation is not a target.
 internal static List<Process> Backends(Process root){bool ignored;return Backends(root,out ignored);}
 internal static List<Process> Backends(Process root,out bool another){
  another=false;
  var result=new List<Process>();
  if(root==null||root.HasExited||!Home.IsDesktop(root))return result;
  string parentExe=root.MainModule.FileName;
  string expected=Path.Combine(Path.GetDirectoryName(parentExe),"resources","codex.exe");
  var links=new Dictionary<int,int>();var ids=new List<int>();
  using(var q=new ManagementObjectSearcher("SELECT ProcessId,ParentProcessId,SessionId,Name,ExecutablePath,CommandLine FROM Win32_Process WHERE Name='ChatGPT.exe' OR Name='codex.exe'"))
  using(var rows=q.Get()){
   foreach(ManagementObject w in rows){
    int pid=Convert.ToInt32(w["ProcessId"]);string path=Convert.ToString(w["ExecutablePath"]);
    if(String.Equals(path,parentExe,StringComparison.OrdinalIgnoreCase)){
     links[pid]=Convert.ToInt32(w["ParentProcessId"]);
     string args=Convert.ToString(w["CommandLine"]);
     if(pid!=root.Id&&Convert.ToInt32(w["SessionId"])==root.SessionId&&args!=""&&!Regex.IsMatch(args,@"(?:^|\s)--type(?:=|\s)"))another=true;
    }
    if((String.Equals(path,expected,StringComparison.OrdinalIgnoreCase)||Edition.Strict(path))&&Regex.IsMatch(Convert.ToString(w["CommandLine"]),@"(?:^|\s|"")app-server(?:\s|""|$)")){
     links[pid]=Convert.ToInt32(w["ParentProcessId"]);ids.Add(pid);
    }
   }
  }
  foreach(int id in ids){
   int cursor=id;
   for(int i=0;i<12&&cursor!=root.Id;i++){
    int parent;if(!links.TryGetValue(cursor,out parent))break;cursor=parent;
   }
   if(cursor!=root.Id)continue;
   try{
    var p=Process.GetProcessById(id);
    if(p.StartTime>=root.StartTime&&p.SessionId==root.SessionId&&(String.Equals(p.MainModule.FileName,expected,StringComparison.OrdinalIgnoreCase)||Edition.Strict(p.MainModule.FileName))&&p.Handle!=IntPtr.Zero)result.Add(p);
    else p.Dispose();
   }catch(ArgumentException){}catch(InvalidOperationException){}
  }
  return result;
 }
 internal static string Resolve(string tag){
  if(String.IsNullOrEmpty(tag)||!Regex.IsMatch(tag,@"\A[0-9a-fA-F]{14}\z"))return "";
  using(var db=new ReadDb(Home.DB("state"))){
   var rows=db.Query("SELECT id FROM threads WHERE archived=0 AND substr(id,1,8)||substr(id,-6,6)='"+tag+"' LIMIT 2");
   Guid v;
   if(rows.Count==1&&Guid.TryParseExact(rows[0][0],"D",out v))return v.ToString("D");
   return "";
  }
 }
 internal static string ThreadUri(string thread){
  Guid id;if(!Guid.TryParseExact(thread,"D",out id))throw new ArgumentException("thread");
  return "codex://threads/"+id.ToString("D");
 }
 internal static string Ps {get{return Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe");}}
 // Use Windows' package-targeted protocol activation, never an untrusted default browser.
 // The URI only selects an existing saved thread. It contains no prompt or send verb.
 internal static bool Protocol(string thread,bool queryOnly){
  string uri=ThreadUri(thread);
  string script=@"$ErrorActionPreference='Stop'
$ProgressPreference='SilentlyContinue'
Add-Type -AssemblyName System.Runtime.WindowsRuntime
$L=[Windows.System.Launcher,Windows.System,ContentType=WindowsRuntime]
$O=[Windows.System.LauncherOptions,Windows.System,ContentType=WindowsRuntime]::new()
$O.TargetApplicationPackageFamilyName='OpenAI.Codex_2p2nqsd0c76g0'
$U=[Uri]'"+uri+@"'
$AsTask=[System.WindowsRuntimeSystemExtensions].GetMethods() | Where-Object {$_.Name -eq 'AsTask' -and $_.IsGenericMethod -and $_.GetGenericArguments().Length -eq 1 -and $_.GetParameters().Length -eq 1 -and $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncOperation~1'} | Select-Object -First 1
"+(queryOnly?@"$op=$L::QueryUriSupportAsync($U,[Windows.System.LaunchQuerySupportType,Windows.System,ContentType=WindowsRuntime]::Uri,$O.TargetApplicationPackageFamilyName)
$t=$AsTask.MakeGenericMethod([Windows.System.LaunchQuerySupportStatus,Windows.System,ContentType=WindowsRuntime]).Invoke($null,@($op))
if($t.GetAwaiter().GetResult().ToString() -ne 'Available'){exit 2}":@"$op=$L::LaunchUriAsync($U,$O)
$t=$AsTask.MakeGenericMethod([bool]).Invoke($null,@($op))
if(-not $t.GetAwaiter().GetResult()){exit 3}");
  script=script.Replace("Operation~1","Operation"+(char)96+"1");
  var pi=new ProcessStartInfo(Ps,"-NoLogo -NoProfile -NonInteractive -EncodedCommand "+Convert.ToBase64String(Encoding.Unicode.GetBytes(script))){
   UseShellExecute=false,WindowStyle=ProcessWindowStyle.Hidden,CreateNoWindow=true
  };
  using(var p=Process.Start(pi)){return p!=null&&p.WaitForExit(10000)&&p.ExitCode==0;}
 }
}
}
