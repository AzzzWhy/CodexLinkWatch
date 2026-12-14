using System;
using System.IO;
using System.Diagnostics;
using System.Threading;
using System.Windows.Forms;
using System.Threading.Tasks;
using System.Linq;
using System.Collections.Generic;
using LinkWatch;

class FixtureWindow:Form{
 string dir;
 bool allow;
 Process backend;
 protected override bool ShowWithoutActivation{get{return true;}}
 public FixtureWindow(string path){
  dir=path;ShowInTaskbar=false;Opacity=0;StartPosition=FormStartPosition.Manual;Left=-22000;Top=-22000;
  var menu=new MenuStrip();var file=new ToolStripMenuItem("App");var quit=new ToolStripMenuItem("Quit");
  quit.ShortcutKeys=Keys.Control|Keys.Q;
  quit.Click+=(s,e)=>{allow=true;File.WriteAllText(Path.Combine(dir,"menu"),"quit");Close();};
  file.DropDownItems.Add(quit);menu.Items.Add(file);MainMenuStrip=menu;Controls.Add(menu);
  FormClosing+=(s,e)=>{if(!allow){e.Cancel=true;Hide();File.WriteAllText(Path.Combine(dir,"hidden"),"close was not quit");}};
  backend=Integration.Spawn("worker",dir);
  File.WriteAllText(Path.Combine(dir,"root"),Process.GetCurrentProcess().Id.ToString());
  var timer=new System.Windows.Forms.Timer();timer.Interval=60;var sw=Stopwatch.StartNew();
  timer.Tick+=(s,e)=>{
   if(sw.Elapsed.TotalSeconds>40||File.Exists(Path.Combine(dir,"end"))){allow=true;Close();return;}
   if(File.Exists(Path.Combine(dir,"try_close"))&&!File.Exists(Path.Combine(dir,"hidden"))){Close();return;}
   if(File.Exists(Path.Combine(dir,"try_quit"))){
    // Isolated fixture. Exercise the application's actual menu using only this form's message handler.
    var chord=NativeQuit.Chord();
    var msg=Message.Create(Handle,0x100,new IntPtr(chord[1].vk),IntPtr.Zero);
    ProcessCmdKey(ref msg,Keys.Control|(Keys)chord[1].vk);
   }
  };timer.Start();
  FormClosed+=(s,e)=>{timer.Stop();File.WriteAllText(Path.Combine(dir,"bye"),"");};
 }
}
class Integration:IRecoveryHost{
 static string root;string first,second;Process old,server,fresh,newServer;List<string> log=new List<string>();
 public static Process Spawn(string op,string folder){
  return Process.Start(new ProcessStartInfo(Application.ExecutablePath,op+" \""+folder+"\""){UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden});
 }
 string Make(string phase){
  string p=Path.Combine(root,phase);Directory.CreateDirectory(p);return p;
 }
 public Task<string> Check(){return Task.FromResult(old.HasExited?"unexpected":"");}
 public Task<string> RequestQuit(){File.WriteAllText(Path.Combine(first,"try_quit"),"");return Task.FromResult("");}
 public bool OldDesktopExited(){return old.HasExited;}
 public bool OldServersExited(){return server.HasExited;}
 public void Mark(){if(!old.HasExited||!server.HasExited)throw new Exception("premature launch");}
 public Task<bool> OpenSavedThread(){fresh=Spawn("window",second);return Task.FromResult(true);}
 public void OpenDesktop(){throw new Exception("multiple launch");}
 public bool HasReplacement(){return fresh!=null&&!fresh.HasExited&&fresh.Id!=old.Id&&File.Exists(Path.Combine(second,"root"));}
 public bool Attached(){
  if(!File.Exists(Path.Combine(second,"worker")))return false;
  newServer=Read(second,"worker");
  return !newServer.HasExited&&newServer.Id!=server.Id;
 }
 static Process Read(string p,string k){return Process.GetProcessById(Int32.Parse(File.ReadAllText(Path.Combine(p,k))));}
 public Task Pause(int n){return Task.Delay(n);}
 public void Report(string action,string note){log.Add(action);}
 static void WaitFile(string file){
  for(int i=0;i<70&&!File.Exists(file);i++)Thread.Sleep(60);
  if(!File.Exists(file))throw new Exception("fixture "+Path.GetFileName(file));Thread.Sleep(60);
 }
 public string TestRun(){
  first=Make("before");second=Make("after");old=Spawn("window",first);
  try{
   WaitFile(Path.Combine(first,"worker"));server=Read(first,"worker");
   File.WriteAllText(Path.Combine(first,"try_close"),"");
   WaitFile(Path.Combine(first,"hidden"));if(old.HasExited||server.HasExited)throw new Exception("fixture did not stay alive");
   var c=new Recovery();if(!c.Run(this).GetAwaiter().GetResult()||!File.Exists(Path.Combine(first,"menu")))throw new Exception("failed "+c.stage);
   return "close_kept_alive=true menu_quit=true root="+old.Id+"->"+fresh.Id+" backend="+server.Id+"->"+newServer.Id+" events="+string.Join("|",log);
  }finally{
   foreach(var p in new[]{first,second})File.WriteAllText(Path.Combine(p,"end"),"");
   foreach(var p in new[]{old,server,fresh,newServer})if(p!=null)p.WaitForExit(4000);
  }
 }
 [STAThread] public static int Main(string[] args){
  if(args.Length==2){
   var p=args[1];
   if(args[0]=="worker"){
    File.WriteAllText(Path.Combine(p,"worker"),Process.GetCurrentProcess().Id.ToString());
    for(int i=0;i<1000&&!File.Exists(Path.Combine(p,"bye"))&&!File.Exists(Path.Combine(p,"end"));i++)Thread.Sleep(50);
    Thread.Sleep(430);return 0;
   }
   Application.EnableVisualStyles();Application.Run(new FixtureWindow(p));return 0;
  }
  root=Path.Combine(Path.GetTempPath(),"LinkWatchFixture"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
  try{Console.WriteLine(new Integration().TestRun());return 0;}catch(Exception e){Console.WriteLine(e.Message);return 1;}
 }
}