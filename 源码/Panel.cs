using System;
using System.Linq;
using System.IO;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Threading;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Drawing.Drawing2D;

namespace LinkWatch {
internal sealed class MeterForm:Form {
 readonly Color bg=Color.FromArgb(17,22,30),panel=Color.FromArgb(28,35,46),pale=Color.FromArgb(236,240,246),muted=Color.FromArgb(167,183,202),mint=Color.FromArgb(81,212,182),sand=Color.FromArgb(255,190,111),blue=Color.FromArgb(118,171,239);
 readonly NotifyIcon tray=new NotifyIcon();
 readonly System.Windows.Forms.Timer clock=new System.Windows.Forms.Timer();
 readonly EventWaitHandle show;
 readonly EventWaitHandle quit=new EventWaitHandle(false,EventResetMode.AutoReset,Sidecar.ExitName);
 readonly Icon orange,green,gray;
 readonly bool startVisible;
 readonly Label mode,session,note,count,time10,last,net,sub,caption,reason,legend;
 readonly Button restart;
 readonly SignalChart chart;
 Journal data;
 Process owner;
 readonly ContextMenuStrip context=new ContextMenuStrip(),threads=new ContextMenuStrip();
 string selected="",shownTag="",lastAction="";bool failedLaunch,versionMismatch;long attemptUtc;
 readonly Label picker,engineLabel,wireTitle,wireUp,wireDown,wireHint,httpSummary;
 bool meteredEngine,otherWindow,graphHttp;
 readonly Label chartRoute;
 readonly RadioButton chooseWss,chooseOfficial;
 bool? currentMode;
 RadioButton Radio(string text,int x,int width){
  var r=new RadioButton{Location=new Point(x,564),Size=new Size(width,36),Font=new Font("Microsoft YaHei UI",9,FontStyle.Regular),Text=text,ForeColor=pale,FlatStyle=FlatStyle.Standard,BackColor=bg,Cursor=Cursors.Hand};Controls.Add(r);return r;
 }
 void DetectMode(){
  meteredEngine=false;otherWindow=false;
  try{currentMode=Edition.Inspect(owner,out meteredEngine,out otherWindow);}catch(Exception e){currentMode=null;Home.Error("inspect",e);}
  data.Engine=currentMode==true?"wss-only":currentMode==false?"official":"unknown";
  data.OtherDesktop=otherWindow;
  engineLabel.Text="现用  "+(currentMode==true?(meteredEngine?"WSS 计量版":"WSS 专用版"):currentMode==false?"官方原版":"等待核实");
  engineLabel.ForeColor=currentMode==true?mint:muted;
 }
 bool Switching {get{return currentMode.HasValue&&currentMode.Value!=chooseWss.Checked;}}
 void ButtonState(bool bad){
  if(asked||failedLaunch)return;
  bool wants=chooseWss.Checked;
  restart.Enabled=data.error==""&&owner!=null&&currentMode.HasValue;
  restart.Text=Switching?(wants?"切到 WSS 专用版":"切回官方原版"):wants?(meteredEngine?"重开 WSS 专用版":"重开并启用 WSS 计量"):"重开 Codex";
  if(lastAction==""){
   if(!currentMode.HasValue)reason.Text="正在核对客户端后台。未确认前不会执行重开。";
   else if(Switching)reason.Text=wants?"将重开客户端。模型只用 WSS，失败会报错。请先保存草稿。":"将重开客户端。官方原版在 WSS 失败时可回退 HTTPS。";
   else if(wants&&!meteredEngine)reason.Text=otherWindow?"另有 Codex 实例。仅重开当前客户端，其他后台不随之切换。":"当前专用版不记录帧大小。任务结束后，点击下方按钮启用计量。";
   else if(wants&&otherWindow)reason.Text="其他 Codex 实例可能使用 HTTPS。WSS 只统计计量版。";
   else if(wants)reason.Text="模型连接失败会明确报错。登录和工具仍可以使用 HTTPS。";
   else if(bad)reason.Text="重开会退出整个客户端，请先保存草稿。运行中的任务会拦截重开。";
   else reason.Text="上面显示选定会话，图表和网卡统计包含其他会话。";
  }
 }
 bool shutting,allowClose,asked,initial=true;
 internal bool Testing;
 DateTime lastNotify=DateTime.MinValue;
 int tick;
 string previous="",warned="";
 [DllImport("user32.dll")]static extern bool DestroyIcon(IntPtr h);
 internal static Icon MakeIcon(Color c){
  using(var b=new Bitmap(32,32))using(var g=Graphics.FromImage(b)){
   g.SmoothingMode=SmoothingMode.AntiAlias;
   using(var brush=new SolidBrush(c))g.FillEllipse(brush,1,1,30,30);
   using(var p=new Pen(Color.FromArgb(15,23,31),3)){p.LineJoin=LineJoin.Round;p.StartCap=p.EndCap=LineCap.Round;g.DrawLines(p,new Point[]{new Point(6,17),new Point(11,17),new Point(14,9),new Point(18,23),new Point(21,15),new Point(26,15)});}
   var h=b.GetHicon();try{return (Icon)Icon.FromHandle(h).Clone();}finally{DestroyIcon(h);}
  }
 }
 Label L(string s,int x,int y,int w,int h,float sz,Color color,bool bold=false,Control parent=null){
  var t=new Label{Text=s,Font=new Font("Microsoft YaHei UI",sz,bold?FontStyle.Bold:FontStyle.Regular),ForeColor=color,BackColor=Color.Transparent,Location=new Point(x,y),Size=new Size(w,h),TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true};
  (parent??this).Controls.Add(t);return t;
 }
 Panel Box(int y,int h){var t=new Panel{Location=new Point(24,y),Size=new Size(542,h),BackColor=panel};Controls.Add(t);return t;}
 Button B(string s,int x,int y,int w,Color color,Color ink,EventHandler click){
  var b=new Button{Text=s,UseVisualStyleBackColor=false,BackColor=color,ForeColor=ink,Font=new Font("Microsoft YaHei UI",10,FontStyle.Bold),Location=new Point(x,y),Size=new Size(w,40),FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand};b.FlatAppearance.BorderSize=0;b.Click+=click;Controls.Add(b);return b;
 }
 internal MeterForm(Journal d,Process proc,EventWaitHandle ev,bool visible){
  data=d;owner=proc;show=ev;startVisible=visible;
  ClientSize=new Size(590,716);AutoScaleMode=AutoScaleMode.Dpi;AutoScaleDimensions=new SizeF(96,96);
  BackColor=bg;Text="Codex 流量卫士   ·   1.2.0";StartPosition=FormStartPosition.CenterScreen;
  MaximizeBox=false;MinimizeBox=true;FormBorderStyle=FormBorderStyle.FixedSingle;
  orange=MakeIcon(sand);green=MakeIcon(mint);gray=MakeIcon(blue);Icon=gray;
  L("Codex  /  流量卫士",24,14,216,36,15,pale,true);
  picker=L("切换会话 ▾",241,16,102,31,9,blue,true);
  picker.Cursor=Cursors.Hand;picker.Click+=(s,e)=>ChooseThread();
  time10=L("",339,18,227,26,9,muted);time10.TextAlign=ContentAlignment.MiddleRight;
  var top=Box(63,112);
  mode=L("读取中",18,11,281,42,19,mint,true,top);
  session=L("",228,13,295,34,9,muted,false,top);session.TextAlign=ContentAlignment.MiddleRight;
  note=L("",18,53,505,25,10,pale,false,top);
  caption=L("",18,77,505,24,9,muted,false,top);
  var chartBox=Box(188,183);
  wireTitle=L("WSS  ·  本次收发合计",17,8,257,25,9,muted,false,chartBox);
  count=L("",16,32,248,40,18,pale,true,chartBox);
  wireUp=L("",267,7,255,27,10,sand,true,chartBox);wireUp.TextAlign=ContentAlignment.MiddleRight;
  wireDown=L("",267,34,255,27,10,mint,true,chartBox);wireDown.TextAlign=ContentAlignment.MiddleRight;
  wireHint=L("",17,82,505,49,10,muted,false,chartBox);wireHint.TextAlign=ContentAlignment.MiddleCenter;
  chart=new SignalChart{Location=new Point(21,81),Size=new Size(500,67),BackColor=panel};chartBox.Controls.Add(chart);
  chartRoute=L("切换图表 ⇄",17,150,108,24,9,blue,true,chartBox);
  chartRoute.Cursor=Cursors.Hand;
  chartRoute.Click+=(s,e)=>{graphHttp=!graphHttp;Poll();};
  legend=L("",116,150,400,24,9,muted,false,chartBox);legend.TextAlign=ContentAlignment.MiddleRight;
  var http=Box(384,61);
  httpSummary=L("",17,4,318,25,9,pale,true,http);
  last=L("",311,4,211,25,9,muted,false,http);last.TextAlign=ContentAlignment.MiddleRight;
  sub=L("",17,28,504,25,9,muted,false,http);
  var bottom=Box(458,93);
  L("整机网卡  ·  计数有重叠，请勿相加",17,5,498,23,9,muted,false,bottom);
  net=L("",17,28,506,57,10,pale,false,bottom);
  engineLabel=L("现用  正在检查",25,564,194,36,9,muted,true);
  L("重开后",225,564,72,36,9,muted);
  chooseWss=Radio("WSS 专用版",296,149);
  chooseOfficial=Radio("官方原版",447,119);
  chooseWss.Checked=Edition.Preferred;chooseOfficial.Checked=!chooseWss.Checked;
  reason=L("",25,603,541,43,9,muted);
  B("打开记录",24,655,128,panel,pale,(s,e)=>OpenFiles());
  B("稍后提醒",163,655,127,panel,pale,(s,e)=>{lastNotify=DateTime.Now;warned="";Hide();});
  restart=B("重开 Codex",313,655,253,sand,bg,(s,e)=>Reopen());
  chooseWss.CheckedChanged+=(s,e)=>{lastAction="";reason.ForeColor=muted;previous="";Poll();};
  context.Items.Add("查看流量",null,(s,e)=>Reveal());
  context.Items.Add("WSS 帧记录",null,(s,e)=>{
   string path=Path.Combine(Home.Root,"wire");Directory.CreateDirectory(path);Process.Start(new ProcessStartInfo(path){UseShellExecute=true});
  });
  context.Items.Add("打开记录",null,(s,e)=>OpenFiles());
  context.Items.Add("退出本次监测",null,(s,e)=>{if(!shutting){allowClose=true;Close();Application.ExitThread();}});
  tray.Text="Codex 流量卫士";tray.Icon=gray;tray.ContextMenuStrip=context;tray.Visible=true;
  tray.MouseClick+=(s,e)=>{if(e.Button==MouseButtons.Left)Reveal();};tray.BalloonTipClicked+=(s,e)=>Reveal();
  FormClosing+=(s,e)=>{if(!allowClose&&e.CloseReason==CloseReason.UserClosing){e.Cancel=true;Hide();}};
  Resize+=(s,e)=>{if(WindowState==FormWindowState.Minimized)Hide();};
  clock.Interval=1500;clock.Tick+=(s,e)=>Poll();clock.Start();
 }
 void ChooseThread(){
  if(asked||shutting||failedLaunch)return;
  threads.Items.Clear();
  if(data.Awaiting!="")threads.Items.Add("取消等待原会话",null,(s,e)=>SelectThread(""));
  var auto=(ToolStripMenuItem)threads.Items.Add("自动选择 · 优先最近回退",null,(s,e)=>SelectThread(""));
  auto.Checked=selected=="";
  foreach(var p in data.sessions.Values.OrderByDescending(x=>x.seen).Take(24)){
   string tag=p.thread;
   var item=(ToolStripMenuItem)threads.Items.Add(Journal.Short(tag)+"     "+p.mode+"     "+Home.Local(p.seen).Substring(11),null,(s,e)=>SelectThread(tag));
   item.Checked=selected==tag;
  }
  threads.Show(picker,new Point(0,picker.Height));
 }
 void SelectThread(string tag){
  if(data.Awaiting!=""&&data.Awaiting!=tag){
   try{Home.Atomic(Path.Combine(Home.Root,"reconnect.txt"),"");data.Awaiting="";DesktopRecovery.Audit(data.folder,"user_ended_tracking");}
   catch(Exception ex){Home.Error("stop_following",ex);return;}
  }
  selected=tag;lastAction="";previous="";Poll();}
 void OpenFiles(){Process.Start(new ProcessStartInfo(data.folder){UseShellExecute=true});}
 void Reveal(){Show();WindowState=FormWindowState.Normal;Activate();}
 public void Launch(){DetectMode();Poll();if(startVisible)Reveal();}
 internal void TestGraph(bool http){
  if(!Testing)throw new InvalidOperationException("test only");
  graphHttp=http;Poll();Refresh();
  if(!chart.Visible||!legend.Text.StartsWith(http?"HTTPS":"WSS"))throw new InvalidDataException("graph state");
 }
 void Notify(string title,string msg,ToolTipIcon kind){
  if(Testing||!tray.Visible)return;tray.ShowBalloonTip(16000,title,msg,kind);lastNotify=DateTime.Now;
 }
 void Poll(){
  try{
   if(quit.WaitOne(0)&&!shutting&&!asked){data.Scan();allowClose=true;Close();Application.ExitThread();return;}
   if(show.WaitOne(0))Reveal();
   if(shutting||asked)return;
   if(failedLaunch){
    Process fresh=Home.Desktop(attemptUtc);
    if(fresh!=null&&fresh.Id!=owner.Id&&fresh.MainWindowHandle!=IntPtr.Zero){
     bool requested=chooseWss.Checked;
     Adopt(fresh);failedLaunch=false;chooseWss.Enabled=chooseOfficial.Enabled=true;lastAction="";
     versionMismatch=currentMode!=requested;
     if(!versionMismatch)Edition.Save(requested);
     DesktopRecovery.Audit(data.folder,versionMismatch?"delayed_server_unverified":"delayed_server_verified");
    }else{
     if(fresh!=null)fresh.Dispose();
     return;
    }
   }
   tick++;if((!currentMode.HasValue&&tick%4==0)||tick%10==0)DetectMode();
   if(owner!=null&&tick%4==0&&owner.HasExited){data.Scan();allowClose=true;Close();Application.ExitThread();return;}
   data.Scan();var q=data.Display;
   var key=data.Awaiting!=""?data.Awaiting:selected!=""?selected:data.ToRecover();
   if(key!=""&&!data.sessions.TryGetValue(key,out q))q=new Protocol{thread=key};
   shownTag=q.thread;
   picker.Text=data.Awaiting!=""?"验证原会话 ▾":selected!=""?"已选会话 ▾":"切换会话 ▾";
   picker.Enabled=true;

   bool bad=data.error==""&&q.warning;
   bool known=data.error==""&&q.seen>0;
   bool ok=known&&q.mode=="WSS";
   string line=data.error!=""?"状态未知":q.mode=="IDLE"?(data.Awaiting==""?"等待首个请求":"等待 WSS 验证"):q.mode=="HTTPS"?"HTTPS POST":ok?"WSS 长连接":q.mode=="失败"?"WSS 失败":"WSS 待验证";
   mode.Text=line;mode.ForeColor=!known?blue:ok?mint:sand;
   tray.Icon=bad||q.mode=="失败"?orange:ok?green:gray;Icon=tray.Icon;
   session.Text=known?Journal.Short(q.thread)+"  ·  "+Home.Local(q.seen).Substring(11):q.thread!=""?Journal.Short(q.thread):"等待本机日志";
   note.Text=data.error!=""?data.error:q.mode=="失败"?q.reason:currentMode==true&&bad?"检测到 HTTPS 记录，请核实其他客户端或后台版本":data.Awaiting!=""&&!bad?"已指定原会话，等待真实请求复用 WSS":bad?(data.Awaiting!=""?"原会话仍为 HTTPS，请检查网络后再试":q.reason!=""?q.reason+"，后续请求使用 HTTPS":"当前会话使用 HTTPS POST，重开可重新尝试连接"):ok?"这条会话已复用 WSS，其他会话分开判断":"等待复用记录，不发送测试消息";
   var wire=data.wire;
   caption.Text=otherWindow?"另有 Codex 在后台运行。官方原版的 WSS 流量未计入。":"WSS 按帧计量，含帧头及掩码，不含握手、TLS 或代理开销。";
   caption.ForeColor=otherWindow?sand:muted;
   time10.Text="启动于 "+data.since.ToString("MM/dd HH:mm:ss");
   wireTitle.Text=wire.partial?"WSS  ·  部分记录不可读":"WSS  ·  本次收发合计";
   count.Text=wire.available?WireLedger.Format(wire.Total):"未统计";
   wireUp.Text="↑  上传    "+(wire.available?WireLedger.Format(wire.tx):"—");
   wireDown.Text="↓  下载    "+(wire.available?WireLedger.Format(wire.rx):"—");
   wireHint.Visible=!wire.available&&!graphHttp;
   chart.Visible=wire.available||graphHttp;
   wireHint.Text=wire.partial?"无法完整读取本机计量文件":currentMode!=true?"官方原版没有帧计数，切换至 WSS 计量版后开始记录":!meteredEngine?"当前引擎不提供字节数，重开启用后从新连接开始计量":"正在等待本次启动的第一条 WSS 计量记录";
   httpSummary.Text="HTTPS  ·  本次上传    "+WireLedger.Format(data.total)+"   /   "+data.posts+" 次";
   last.Text=data.stamp==0?"暂无 POST 记录":"上次 POST   "+Home.Local(data.stamp).Substring(11);
   sub.Text="近 10 分钟   "+WireLedger.Format(data.Recent())+"     ·     仅计压缩请求体"+(data.stamp==0?"":"     ·     上次 "+WireLedger.Format(data.last));
   net.Text="物理网卡      上传 "+Home.MB(data.net[1])+"       下载 "+Home.MB(data.net[0])+"\r\n虚拟网卡      发送 "+Home.MB(data.net[3])+"       接收 "+Home.MB(data.net[2]);
   if(graphHttp){
    long now=Home.Now;chart.Rx=new long[60];chart.Tx=new long[60];
    foreach(var evt in data.all){
     long age=now-evt.stamp;
     if(age>=0&&age<600&&evt.kind=="HTTP_BODY")chart.Tx[59-(int)(age/10)]+=evt.bytes;
    }
    legend.Text="HTTPS   ·   近 10 分钟上传  "+WireLedger.Format(data.Recent())+"   ·   每格 10 秒";
   }else{
    chart.Rx=wire.rxBars;chart.Tx=wire.txBars;
    legend.Text=wire.available?"WSS   ·   近 10 分钟收发  "+WireLedger.Format(wire.Recent)+"   ·   每格 10 秒":"暂无 WSS 帧记录";
   }
   chart.Invalidate();
   tray.Text=(currentMode==true?"WSS 专用 · ":"Codex · ")+line+"  /  WSS "+(wire.available?WireLedger.Format(wire.Total):"未统计");
   if(previous!=line||initial){
    if(lastAction=="")reason.Text=bad?"重开会退出整个客户端，请先保存草稿。运行中的任务会拦截重开。":"各会话的连接方式可能不同。图表与网卡统计包含其他会话。";
    previous=line;
   }
   if(versionMismatch){reason.Text=lastAction="上次切换未通过核验，请检查左下角的现用版本。";}
   else if(q.mode=="失败"&&currentMode==true){reason.Text=lastAction="请检查网络后重试。专用版不会改走 HTTPS。";}
   else if(data.Verified!=""&&ok&&data.Verified==q.thread&&data.Verified==selected){
    lastAction="已核实原会话复用 WSS。";reason.Text=lastAction;
   }else if(ok&&currentMode==true&&lastAction.StartsWith("请检查网络")){reason.Text=lastAction="当前会话已重新复用 WSS。";}
   else if(bad&&data.Awaiting!=""&&lastAction!=""){
    reason.Text="重开已完成，原会话又出现 HTTPS，未自动再次重开。";
   }
   ButtonState(bad);
   if(bad&&DateTime.Now.Subtract(lastNotify).TotalSeconds>300&&warned!=q.thread&&q.seen>=Home.Now-1800){
    warned=q.thread;Notify("Codex 正在使用 HTTPS POST","会话 "+Journal.Short(q.thread)+"，点开查看。确认前不会重开。",ToolTipIcon.Warning);
   }
   if(q.mode=="失败"&&currentMode==true&&q.seen>Home.Now-120&&warned!=q.thread&&DateTime.Now.Subtract(lastNotify).TotalSeconds>90){
    warned=q.thread;Notify("WSS 连接未完成",q.reason+"。网络恢复后可以再试。",ToolTipIcon.Warning);
   }
   if(!versionMismatch&&!bad&&ok){warned="";if(data.Restored==q.thread&&data.Restored!=""&&!initial){Notify("已看到 WSS 复用","会话 "+data.Restored+" 已再次使用长连接。",ToolTipIcon.Info);data.Restored="";}}
   if(initial)data.Restored="";initial=false;
  }catch(Exception x){Home.Error("watch",x);reason.Text="读取失败，已禁止重开。稍后自动重试。";restart.Enabled=false;}
 }
 void Adopt(Process fresh){
  var next=new Journal(fresh.StartTime,Home.Root);
  var prior=owner;
  data=next;owner=fresh;previous="";warned="";reason.ForeColor=muted;DetectMode();
  if(prior!=null&&prior!=fresh)prior.Dispose();
  data.Scan();
 }
 async void Reopen(){
  if(Testing||asked||shutting||owner==null||failedLaunch||data.error!=""||!currentMode.HasValue)return;
  var tag=shownTag;
  bool strict=chooseWss.Checked;
  versionMismatch=false;asked=true;shutting=true;restart.Enabled=false;picker.Enabled=false;chooseWss.Enabled=chooseOfficial.Enabled=false;
  restart.Text="正在核对…";reason.ForeColor=sand;
  string folder=data.folder;
  attemptUtc=DateTime.UtcNow.Ticks;
  var flow=new Recovery();
  try{
   using(var job=new DesktopRecovery(data,owner,Handle,tag,strict,delegate(string m){
    reason.Text=lastAction=m;
    if(m.StartsWith("请在 Codex 确认退出"))Notify("等待退出确认",m,ToolTipIcon.Info);
    restart.Text=flow.stage=="checking"?"正在核对…":flow.stage=="quitting"?"等待正常退出…":"正在重新打开…";
   })){
    DesktopRecovery.Audit(folder,strict?"selected_wss_only":"selected_official");
    bool success=await flow.Run(job);
    if(job.next!=null&&!job.next.HasExited){
     selected=job.OpeningThread?tag:"";Adopt(job.next);
     if(!success||currentMode!=strict){versionMismatch=true;reason.Text=lastAction="后台版本未通过核验。请先不要发送消息，检查当前版本。";success=false;}
     else if(!strict&&data.Awaiting==""){reason.Text=lastAction="已核实官方原版，保留自动回退。";}
     else if(strict){reason.Text=lastAction=data.Awaiting==""?"已核实 WSS 专用版，请打开保存的会话。":"已核实 WSS 专用版。等待原会话的真实连接记录。";}
     DesktopRecovery.Audit(data.folder,success?(strict?"wss_only_engine_verified":"official_engine_verified"):"desktop_opened_server_unverified");
     Notify(success?"已重开 Codex":"需要核对连接",lastAction,success?ToolTipIcon.Info:ToolTipIcon.Warning);
    }else if(!success){
     if(flow.closed){failedLaunch=true;mode.Text="重开未完成";mode.ForeColor=sand;note.Text=lastAction;tray.Icon=orange;}
     Notify("Codex 重开未完成",lastAction,ToolTipIcon.Warning);
    }
   }
  }catch(Exception ex){
   DesktopRecovery.Audit(folder,"restart_failed_"+flow.stage+"_"+ex.GetType().Name);Home.Error("restart",ex);
   try{failedLaunch=owner.HasExited;}catch{}
   reason.Text=lastAction=failedLaunch?"Codex 已退出，请从桌面重新打开。":"重开未完成，未强制结束。可在记录里查看失败步骤。";
   Notify("Codex 重开未完成",lastAction,ToolTipIcon.Warning);
  }finally{
   shutting=false;asked=false;
   if(!IsDisposed){chooseWss.Enabled=chooseOfficial.Enabled=!failedLaunch;restart.Text=failedLaunch?"等待手动打开":"重开 Codex";if(!failedLaunch)Poll();}
  }
 }
 protected override void Dispose(bool disposing){
  if(disposing){clock.Stop();clock.Dispose();quit.Dispose();tray.Visible=false;tray.Dispose();context.Dispose();threads.Dispose();green.Dispose();orange.Dispose();gray.Dispose();}
  base.Dispose(disposing);
 }
}
internal sealed class SignalChart:Control{
 internal long[] Rx=new long[60],Tx=new long[60];
 public SignalChart(){DoubleBuffered=true;}
 protected override void OnPaint(PaintEventArgs e){
  base.OnPaint(e);
  long max=1;
  for(int i=0;i<60;i++)max=Math.Max(max,Rx[i]+Tx[i]);
  using(var up=new SolidBrush(Color.FromArgb(255,190,111)))
  using(var down=new SolidBrush(Color.FromArgb(81,212,182)))
  using(var dim=new SolidBrush(Color.FromArgb(65,81,99))){
   for(int i=0;i<60;i++){
    int x=(int)(i*Width/60.0),w=Math.Max(2,Width/60-2);
    int a=Tx[i]>0?Math.Max(1,(int)Math.Round((Height-4)*(double)Tx[i]/max)):0;
    int b=Rx[i]>0?Math.Max(1,(int)Math.Round((Height-4)*(double)Rx[i]/max)):0;
    if(a+b==0)e.Graphics.FillRectangle(dim,x,Height-2,w,2);
    if(a>0)e.Graphics.FillRectangle(up,x,Height-a,w,a);
    if(b>0)e.Graphics.FillRectangle(down,x,Height-a-b,w,b);
   }
  }
 }
}
}
