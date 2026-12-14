using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Windows.Forms;
namespace LinkWatch {
internal static class Edition {
 internal const string Version="0.177.4";
 internal static string ModeFile {get{return Path.Combine(Home.Root,"preferred-engine.txt");}}
 internal static string Folder {get{return Path.Combine(Home.Root,"engines",Version+"-wss-meter");}}
 internal static string Exe {get{return Path.Combine(Folder,"codex.exe");}}
 internal static string Alias {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"Microsoft\WindowsApps\OpenAI.Codex_2p2nqsd0c76g0\chatgpt-desktop.exe");}}
 internal static bool Preferred {
  get{
   if(!File.Exists(ModeFile))return File.Exists(Exe);
   return File.ReadAllText(ModeFile).Trim()!="official";
  }
 }
 internal static void Save(bool strict){Home.Atomic(ModeFile,strict?"wss-only":"official");}
 internal static bool Metered(string file){return String.Equals(file,Exe,StringComparison.OrdinalIgnoreCase);}
 internal static bool Strict(string file){return Metered(file)||String.Equals(file,Path.Combine(Home.Root,"engines",Version+"-wss","codex.exe"),StringComparison.OrdinalIgnoreCase);}
 internal static bool? Inspect(Process p){bool unused,other;return Inspect(p,out unused,out other);}
 internal static bool? Inspect(Process p,out bool measured,out bool other){
  measured=false;other=false;
  if(p==null||p.HasExited)return null;
  var back=DesktopIdentity.Backends(p,out other);
  try{
   if(back.Count==0)return null;
   bool first=Strict(back[0].MainModule.FileName);
   if(back.Any(x=>Strict(x.MainModule.FileName)!=first))return null;
   measured=first&&back.All(x=>Metered(x.MainModule.FileName));
   return first;
  }finally{foreach(var a in back)a.Dispose();}
 }
 internal static bool Valid(string filename,string expected){
  if(!File.Exists(filename))return false;
  using(var algo=SHA256.Create())using(var s=new FileStream(filename,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete,1024*1024,FileOptions.SequentialScan)){
   string hash=BitConverter.ToString(algo.ComputeHash(s)).Replace("-","");
   return String.Equals(expected,hash,StringComparison.OrdinalIgnoreCase);
  }
 }
 internal static string Check(){
  if(!File.Exists(Alias))return "alias_missing";
  if(!String.IsNullOrEmpty(Environment.GetEnvironmentVariable("CODEX_APP_SERVER_WS_URL")))return "custom_server";
  if(!File.Exists(Exe))return "engine_missing";
  foreach(var pair in EngineFiles.Hashes){
   if(!Valid(Path.Combine(Folder,pair.Key),pair.Value))return "engine_mismatch";
  }
  return "";
 }
 // Per-process environment only. Do not change the user's environment, auth or WindowsApps.
 internal static ProcessStartInfo StrictStart(string id){
  string args=String.IsNullOrEmpty(id)?"":DesktopIdentity.ThreadUri(id);
  var pi=new ProcessStartInfo(Alias,args){UseShellExecute=false,WorkingDirectory=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)};
  pi.EnvironmentVariables["CODEX_CLI_PATH"]=Exe;
  pi.EnvironmentVariables["CODEX_LINKWATCH_WIRE_DIR"]=Path.Combine(Home.Root,"wire");
  pi.EnvironmentVariables["CODEX_APP_SERVER_FORCE_CLI"]="1";
  pi.EnvironmentVariables.Remove("CODEX_APP_RUNTIME_CLI_PATH");
  return pi;
 }
 internal static void StartStrict(string id){
  if(Check()!="")throw new InvalidOperationException("WSS runtime unavailable");
  Directory.CreateDirectory(Path.Combine(Home.Root,"wire"));
  using(var child=Process.Start(StrictStart(id))){if(child==null)throw new InvalidOperationException("WSS launcher failed");}
 }
 internal static void OpenPreferred(){
  using(var p=Home.Desktop()){
   if(NativeQuit.RevealExisting(p))return;
   if(p!=null){Home.StartDesktop();return;}
  }
  if(!Preferred){Home.StartDesktop();return;}
  try{StartStrict("");}
  catch(Exception e){
   Home.Error("launch_wss",e);
   if(MessageBox.Show(Ui.L("无法验证或打开 WSS 专用版，已停止启动。是否改用官方原版？原版允许回退到 HTTPS。","The WSS-only engine could not be verified or launched. Switch to the official engine? It can fall back to HTTPS."),Ui.Name,MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)==DialogResult.Yes){
    Save(false);Home.StartDesktop();
   }
  }
 }
}
}
