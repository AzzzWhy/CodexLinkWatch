using System;
using System.IO;
using System.Threading;
using System.Linq;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Text;
using System.Reflection;
namespace LinkWatch {
internal static class Program {
 [DllImport("user32.dll")]static extern bool SetProcessDPIAware();
 static void Assert(bool value,string name){if(!value)throw new InvalidOperationException(name);}
 static void SelfTest(string dest){
  string scratch=Path.Combine(Path.GetTempPath(),"LinkWatchTest-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(scratch);
  var p=new Protocol();
  Assert(!p.Feed(new LinkEvent{kind="WS_TRY",stamp=100,thread="aaaaaaaa"})&&p.mode!="WSS","handshake");
  Assert(p.Feed(new LinkEvent{kind="FALLBACK",stamp=101,thread="aaaaaaaa"})&&p.warning,"fallback");
  Assert(!p.Feed(new LinkEvent{kind="HTTP_BODY",stamp=102,thread="aaaaaaaa",bytes=35000000})&&p.charged==35000000,"post");
  p.Feed(new LinkEvent{kind="WS_AUTH",stamp=103,thread="aaaaaaaa"});Assert(p.warning,"auth-not-proof");
  p.Feed(new LinkEvent{kind="WS_REUSED",stamp=104,thread="aaaaaaaa"});Assert(!p.warning&&p.mode=="WSS","restore");
  p.Feed(new LinkEvent{kind="HTTP_BODY",stamp=105,thread="aaaaaaaa",bytes=1});Assert(p.warning&&p.mode=="HTTPS"&&!p.reason.Contains("复用"),"clear stale WSS hint");
  var a=new Dictionary<string,Counter>{{"a",new Counter{read=2,write=5,category="adapter"}},{"v",new Counter{read=13,write=16,category="tunnel"}}};
  var b=new Dictionary<string,Counter>{{"a",new Counter{read=3,write=7,category="adapter"}},{"v",new Counter{read=18,write=10,category="tunnel"}}};
  Assert(Counter.Delta(a,b).SequenceEqual(new long[]{1,2,5,0}),"counter-reset");
  var lf=Path.Combine(scratch,"turn.txt");
  string fmt="{\"timestamp\":\"2026-12-14T00:00:00Z\",\"ordinal\":826,\"type\":\"event_msg\",\"payload\":{\"type\":\"";
  File.WriteAllText(lf,fmt+"task_started\"}}\n"+new string('a',140200),new UTF8Encoding(false));Assert(Safety.LastState(lf)=="task_started","active");
  File.AppendAllText(lf,"\n"+fmt+"task_complete\"}}\n");Assert(Safety.LastState(lf)=="task_complete","done");
  File.AppendAllText(lf,"\n"+fmt+"turn_aborted\"}}\n");Assert(Safety.LastState(lf)=="turn_aborted","abort");
  var proc=Home.Desktop();Assert(proc!=null,"desktop");
  var wireChecks=WireLedger.Test(scratch);
  var restartChecks=RecoveryValidation.Check(proc,scratch);
  var j=new Journal(proc.StartTime,scratch);j.Scan();
  Assert(j.error==""&&j.Current.thread.Length>0,"local-log");
  var second=new Journal(proc.StartTime,scratch);second.Scan();
  Assert(second.total>=j.total&&second.posts>=j.posts,"resume");
  string gate=Safety.Check(j.start);
  var snap=Path.Combine(scratch,"panel.png");
  using(var ev=new EventWaitHandle(false,EventResetMode.AutoReset))
  using(var ui=new MeterForm(j,proc,ev,false,true)){
   ui.Testing=true;ui.StartPosition=FormStartPosition.Manual;ui.Location=new Point(-12000,-12000);ui.ShowInTaskbar=false;ui.Opacity=0;ui.Show();ui.Launch();Application.DoEvents();ui.Refresh();
   using(var bmp=new Bitmap(ui.Width,ui.Height)){
    ui.DrawToBitmap(bmp,new Rectangle(0,0,bmp.Width,bmp.Height));bmp.Save(snap,System.Drawing.Imaging.ImageFormat.Png);
    // All samples go in the private test directory, never in the active journal.
    string sampleDir=Path.Combine(scratch,"wire");Directory.CreateDirectory(sampleDir);
    long t=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
    long first=Math.Max(t-589000L,new DateTimeOffset(j.since).ToUnixTimeMilliseconds());
    long tx=0,rx=0;
    var sample=new StringBuilder("unix_ms,rx_frame_bytes_total,tx_frame_bytes_total\n");
    for(int k=0;k<60;k++){
     tx+=k%9==0?235710:1000*(k%3);
     rx+=k%7==0?81116:1000*(k%11);
     sample.AppendLine((first+(t-first)*k/60)+","+rx+","+tx);
    }
    File.WriteAllText(Path.Combine(sampleDir,first+"-777.csv"),sample.ToString(),Encoding.ASCII);
    ui.TestGraph(false);
    Assert(j.wire.available&&!j.wire.partial&&j.wire.tx==tx&&j.wire.rx==rx&&j.Summary().Contains("\"websocketBytes\":"+ (tx+rx)),"wire totals in summary");
    ui.DrawToBitmap(bmp,new Rectangle(0,0,bmp.Width,bmp.Height));bmp.Save(Path.Combine(scratch,"panel-metered.png"),System.Drawing.Imaging.ImageFormat.Png);
    ui.TestGraph(true);
   }
  }
  Home.Atomic(dest,Home.Json(new{recovery=restartChecks,otherDesktop=j.OtherDesktop,wireChecks=wireChecks,protocol=true,network=true,idleTest=true,process=proc.Id,first=j.total,second=second.total,posts=j.posts,ws=j.all.Count(e=>e.kind=="WS_REUSED"),mode=j.Current.mode,gate=gate,screenshot=snap,source=Home.DB("logs")}));
 }
 [STAThread]static int Main(string[] args){
  try{
   if(args.Length==1&&args[0]=="--exit-watch"){EventWaitHandle quit;if(EventWaitHandle.TryOpenExisting(Sidecar.ExitName,out quit)){quit.Set();quit.Dispose();}return 0;}
   if(args.Length>0&&args[0]=="--mcp"){Sidecar.Mcp();return 0;}
   SetProcessDPIAware();Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
   if(args.Length==2&&args[0]=="--test"){SelfTest(args[1]);return 0;}
   bool tray=args.Contains("--watch"),start=args.Contains("--launch");
   var owner=Home.Desktop();
   if(start){
    if(owner==null||owner.MainWindowHandle==IntPtr.Zero){Edition.OpenPreferred();for(int i=0;i<80;i++){Thread.Sleep(250);owner=Home.Desktop();if(owner!=null&&owner.MainWindowHandle!=IntPtr.Zero)break;}}
    else Edition.OpenPreferred();
    tray=true;
    if(owner!=null){try{var actual=Edition.Inspect(owner);if(actual.HasValue&&actual.Value!=Edition.Preferred)tray=false;}catch{}}
   }
   bool created;
   using(var only=new Mutex(true,Sidecar.MutexName,out created)){
    if(!created){if(!tray)Sidecar.Show();return 0;}
    using(var ev=new EventWaitHandle(false,EventResetMode.AutoReset,Sidecar.EventName)){
     if(owner==null&&tray)return 0;
     if(owner==null){
      var result=MessageBox.Show(Ui.L("Codex 当前未运行。一起打开 Codex 和监测器？","Codex is closed. Open Codex and the monitor together?"),Ui.Name,MessageBoxButtons.YesNo,MessageBoxIcon.Question);
      if(result!=DialogResult.Yes)return 0;
      Edition.OpenPreferred();
      for(int i=0;i<80;i++){Thread.Sleep(250);owner=Home.Desktop();if(owner!=null&&owner.MainWindowHandle!=IntPtr.Zero)break;}
      if(owner==null)return 0;
     }
     var data=new Journal(owner.StartTime,Home.Root);
     using(var ui=new MeterForm(data,owner,ev,!tray)){
      ui.Launch();Application.Run();
     }
    }
    only.ReleaseMutex();
   }
   return 0;
  }catch(Exception x){
   Home.Error("main",x);
   if(args.Length==2&&args[0]=="--test")Home.Atomic(args[1],Home.Json(new{err=x.GetType().Name,msg=x.Message,trace=x.StackTrace}));
   if(args.Length==0)MessageBox.Show(Ui.L("启动失败。请检查本机 Codex 日志是否可用。","Startup failed. Check whether the local Codex logs are available."),Ui.Name);
   return 1;
  }
 }
}
}
