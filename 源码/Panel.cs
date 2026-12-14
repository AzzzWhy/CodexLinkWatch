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
internal sealed partial class MeterForm:Form {
 readonly Color bg=Color.FromArgb(17,22,30),panel=Color.FromArgb(28,35,46),pale=Color.FromArgb(236,240,246),muted=Color.FromArgb(167,183,202),mint=Color.FromArgb(81,212,182),sand=Color.FromArgb(255,190,111),blue=Color.FromArgb(118,171,239);
 readonly NotifyIcon tray=new NotifyIcon();
 readonly System.Windows.Forms.Timer clock=new System.Windows.Forms.Timer();
 readonly EventWaitHandle show;
 readonly EventWaitHandle quit;
 readonly Icon orange,green,gray;
 readonly bool startVisible;
 readonly Label mode,session,note,count,time10,last,net,sub,caption,reason,legend;
 readonly Button restart,openRecords,reminder,language;
 readonly Label heading,adapterTitle,restartAfter;
 readonly ContextMenuStrip languages=new ContextMenuStrip();
 readonly ToolStripMenuItem trayLanguage=new ToolStripMenuItem();
 readonly SignalChart chart;
 Journal data;
 Process owner;
 readonly ContextMenuStrip context=new ContextMenuStrip(),threads=new ContextMenuStrip();
 string shownTag="",lastAction="";bool failedLaunch,versionMismatch;long attemptUtc;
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
  ShowEngine();
 }
 void ShowEngine(){
  engineLabel.Text=Ui.L("现用  ","Active · ")+(currentMode==true?
   (meteredEngine?Ui.L("WSS 计量版","Metered WSS"):Ui.L("WSS 专用版","WSS only")):
   currentMode==false?Ui.L("官方原版","Official"):Ui.L("等待核实","Checking…"));
  engineLabel.ForeColor=currentMode==true?mint:muted;
 }
 bool Switching {get{return currentMode.HasValue&&currentMode.Value!=chooseWss.Checked;}}
 void ButtonState(bool bad){
  if(asked||failedLaunch)return;
  bool wants=chooseWss.Checked;
  restart.Enabled=data.error==""&&owner!=null&&currentMode.HasValue;
  restart.Text=Switching?
   (wants?Ui.L("切到 WSS 专用版","Switch to WSS only"):Ui.L("切回官方原版","Switch to official")):
   wants?(meteredEngine?Ui.L("重开 WSS 专用版","Restart with WSS only"):Ui.L("重开并启用 WSS 计量","Restart with WSS metering")):
   Ui.L("重开 Codex","Restart Codex");
  if(lastAction!="")return;
  if(!currentMode.HasValue)reason.Text=Ui.L("正在核对客户端后台。未确认前不会执行重开。","Checking the backend. Restart will be available once verified.");
  else if(Switching)reason.Text=wants?
   Ui.L("将重开客户端。模型只用 WSS，失败会报错。请先保存草稿。","Save drafts first. Codex will restart. Model requests will fail if WSS is unavailable."):
   Ui.L("将重开客户端。官方原版在 WSS 失败时可回退 HTTPS。","Codex will restart. The official engine can fall back to HTTPS.");
  else if(wants&&!meteredEngine)reason.Text=otherWindow?
   Ui.L("另有 Codex 实例。仅重开当前客户端，其他后台不随之切换。","Only this instance will restart. Other instances will keep their current engine."):
   Ui.L("当前专用版不记录帧大小。任务结束后，点击下方按钮启用计量。","This engine has no frame counters. Once tasks finish, restart to enable metering.");
  else if(wants&&otherWindow)reason.Text=Ui.L("其他 Codex 实例可能使用 HTTPS。WSS 只统计计量版。","Other instances may use HTTPS. Only metered WSS frames are counted.");
  else if(wants)reason.Text=Ui.L("模型连接失败会明确报错。登录和工具仍可以使用 HTTPS。","Model requests fail if WSS is unavailable. Sign-in and tools can still use HTTPS.");
  else if(bad)reason.Text=Ui.L("重开会退出整个客户端，请先保存草稿。运行中的任务会拦截重开。","Restart closes all windows in this instance. Save drafts and finish active tasks first.");
  else reason.Text=Ui.L("上面显示选定会话，图表和网卡统计包含其他会话。","Status is per thread. Charts and adapter totals include other threads.");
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
 internal MeterForm(Journal d,Process proc,EventWaitHandle ev,bool visible,bool testing=false){
  Testing=testing;
  quit=new EventWaitHandle(false,EventResetMode.AutoReset,testing?null:Sidecar.ExitName);
  data=d;owner=proc;show=ev;startVisible=visible;
  ClientSize=new Size(590,716);AutoScaleMode=AutoScaleMode.Dpi;AutoScaleDimensions=new SizeF(96,96);
  BackColor=bg;StartPosition=FormStartPosition.CenterScreen;
  MaximizeBox=false;MinimizeBox=true;FormBorderStyle=FormBorderStyle.FixedSingle;
  orange=MakeIcon(sand);green=MakeIcon(mint);gray=MakeIcon(blue);Icon=gray;
  heading=L("",24,14,196,36,14,pale,true);
  picker=L("",222,16,100,31,9,blue,true);
  picker.Cursor=Cursors.Hand;picker.Click+=(s,e)=>ChooseThread();
  time10=L("",320,18,155,26,9,muted);time10.TextAlign=ContentAlignment.MiddleRight;
  language=B("中 / EN ▾",486,17,80,panel,blue,(s,e)=>ShowLanguages());
  language.Height=30;language.Font=new Font("Microsoft YaHei UI",9,FontStyle.Bold);
  language.AccessibleName="界面语言 / Interface language";
  AddLanguages(languages.Items);
  AddLanguages(trayLanguage.DropDownItems);
  var top=Box(63,112);
  mode=L("",18,11,288,42,18,mint,true,top);
  session=L("",305,13,218,34,9,muted,false,top);session.TextAlign=ContentAlignment.MiddleRight;
  note=L("",18,53,505,25,10,pale,false,top);
  caption=L("",18,77,505,24,9,muted,false,top);
  var chartBox=Box(188,183);
  wireTitle=L("",17,8,257,25,9,muted,false,chartBox);
  count=L("",16,32,248,40,18,pale,true,chartBox);
  wireUp=L("",267,7,255,27,10,sand,true,chartBox);wireUp.TextAlign=ContentAlignment.MiddleRight;
  wireDown=L("",267,34,255,27,10,mint,true,chartBox);wireDown.TextAlign=ContentAlignment.MiddleRight;
  wireHint=L("",17,82,505,49,10,muted,false,chartBox);wireHint.TextAlign=ContentAlignment.MiddleCenter;
  chart=new SignalChart{Location=new Point(21,81),Size=new Size(500,67),BackColor=panel};chartBox.Controls.Add(chart);
  chartRoute=L("",17,150,108,24,9,blue,true,chartBox);
  chartRoute.Cursor=Cursors.Hand;
  chartRoute.Click+=(s,e)=>{graphHttp=!graphHttp;Poll();};
  legend=L("",129,150,391,24,9,muted,false,chartBox);legend.TextAlign=ContentAlignment.MiddleRight;
  var http=Box(384,61);
  httpSummary=L("",17,4,323,25,9,pale,true,http);
  last=L("",342,4,180,25,9,muted,false,http);last.TextAlign=ContentAlignment.MiddleRight;
  sub=L("",17,28,504,25,9,muted,false,http);
  var bottom=Box(458,93);
  adapterTitle=L("",17,5,498,23,9,muted,false,bottom);
  net=L("",17,28,506,57,10,pale,false,bottom);
  engineLabel=L("",25,564,194,36,9,muted,true);
  restartAfter=L("",219,564,87,36,9,muted);
  chooseWss=Radio("",307,140);
  chooseOfficial=Radio("",453,113);
  chooseWss.Checked=Edition.Preferred;chooseOfficial.Checked=!chooseWss.Checked;
  reason=L("",25,603,541,43,9,muted);
  openRecords=B("",24,655,128,panel,pale,(s,e)=>OpenFiles());
  reminder=B("",163,655,127,panel,pale,(s,e)=>{lastNotify=DateTime.Now;warned="";Hide();});
  restart=B("",313,655,253,sand,bg,(s,e)=>Reopen());
  chooseWss.CheckedChanged+=(s,e)=>{lastAction="";reason.ForeColor=muted;previous="";Poll();};
  context.Items.Add("",null,(s,e)=>Reveal());
  context.Items.Add("",null,(s,e)=>{
   string path=Path.Combine(Home.Root,"wire");Directory.CreateDirectory(path);Process.Start(new ProcessStartInfo(path){UseShellExecute=true});
  });
  context.Items.Add("",null,(s,e)=>OpenFiles());
  context.Items.Add(trayLanguage);
  context.Items.Add("",null,(s,e)=>{if(!shutting){allowClose=true;Close();Application.ExitThread();}});
  ApplyLanguage();
  tray.Text=Ui.Name;tray.Icon=gray;tray.ContextMenuStrip=context;tray.Visible=!Testing;
  tray.MouseClick+=(s,e)=>{if(e.Button==MouseButtons.Left)Reveal();};tray.BalloonTipClicked+=(s,e)=>Reveal();
  FormClosing+=(s,e)=>{if(!allowClose&&e.CloseReason==CloseReason.UserClosing){e.Cancel=true;Hide();}};
  Resize+=(s,e)=>{if(WindowState==FormWindowState.Minimized)Hide();};
  clock.Interval=1500;clock.Tick+=(s,e)=>Poll();if(!Testing)clock.Start();
 }
 void ShowLanguages(){
  if(!asked&&!shutting)languages.Show(language,new Point(0,language.Height));
 }
 void AddLanguages(ToolStripItemCollection items){
  foreach(string value in new[]{Ui.Auto,Ui.Chinese,Ui.English}){
   string choice=value;
   var item=new ToolStripMenuItem{Tag=choice,Text=choice==Ui.Auto?"跟随系统 / System":choice==Ui.Chinese?"简体中文":"English"};
   item.Click+=(s,e)=>ChangeLanguage(choice);
   items.Add(item);
  }
 }
 void SetLanguageChecks(ToolStripItemCollection items){
  foreach(ToolStripMenuItem item in items)item.Checked=(string)item.Tag==Ui.Preference;
 }
 void ApplyLanguage(){
  Text=Ui.Name+"   ·   "+Ui.Version;
  heading.Text=Ui.L("Codex  /  流量卫士","Codex LinkWatch");
  adapterTitle.Text=Ui.L("整机网卡  ·  计数有重叠，请勿相加","All apps  ·  Adapter counts may overlap. Do not add them.");
  restartAfter.Text=Ui.L("重开后","On restart");
  chooseWss.Text=Ui.L("WSS 专用版","WSS only");
  chooseOfficial.Text=Ui.L("官方原版","Official");
  openRecords.Text=Ui.L("打开记录","Open logs");
  reminder.Text=Ui.L("稍后提醒","Snooze");
  chartRoute.Text=Ui.L("切换图表 ⇄","Switch chart ⇄");
  context.Items[0].Text=Ui.L("查看流量","Show monitor");
  context.Items[1].Text=Ui.L("WSS 帧记录","WSS frame logs");
  context.Items[2].Text=openRecords.Text;
  trayLanguage.Text="语言 / Language";
  context.Items[4].Text=Ui.L("退出本次监测","Quit monitor");
  SetLanguageChecks(languages.Items);SetLanguageChecks(trayLanguage.DropDownItems);
  ShowEngine();
 }
 void ChangeLanguage(string choice){
  if(asked||shutting)return;
  var saved=Ui.Select(choice);
  SuspendLayout();
  try{
   ApplyLanguage();
   reason.Text=Ui.Message(lastAction);
   RenderStatus(false);
   if(failedLaunch)ShowFailedLaunch();
   try{data.SaveSummary();}catch(Exception ex){Home.Error("language_summary",ex);}
  }finally{ResumeLayout(true);}
  if(!saved&&!Testing)MessageBox.Show(Ui.L("语言已切换，但无法保存。下次启动会读取原设置。","Language changed for this session. The preference could not be saved."),Ui.Name);
 }
 void ShowFailedLaunch(){
  mode.Text=Ui.L("重开未完成","Restart incomplete");mode.ForeColor=sand;
  note.Text=Ui.L("请查看下方说明","See the message below.");
  restart.Text=Ui.L("等待手动打开","Waiting for manual launch");
  reason.Text=Ui.Message(lastAction);tray.Icon=orange;tray.Text=mode.Text;
 }
 void ShowAction(string raw){lastAction=raw;reason.Text=Ui.Message(raw);}
 void ChooseThread(){
  if(asked||shutting||failedLaunch)return;
  threads.Items.Clear();
  if(data.Awaiting!="")threads.Items.Add(Ui.L("取消等待原会话","Stop waiting for the original thread"),null,(s,e)=>SelectThread(""));
  var auto=(ToolStripMenuItem)threads.Items.Add(Ui.L("自动选择 · 优先最近回退","Auto-select · prioritize recent fallback"),null,(s,e)=>SelectThread(""));
  auto.Checked=data.Selected=="";
  foreach(var p in data.sessions.Values.OrderByDescending(x=>x.seen).Take(24)){
   string tag=p.thread;
   var item=(ToolStripMenuItem)threads.Items.Add(Journal.Short(tag)+"     "+Ui.Mode(p.mode)+"     "+Home.Local(p.seen).Substring(11),null,(s,e)=>SelectThread(tag));
   item.Checked=data.Selected==tag;
  }
  if(!Testing)threads.Show(picker,new Point(0,picker.Height));
 }
 void SelectThread(string tag){
  if(data.Awaiting!=""&&data.Awaiting!=tag){
   try{Home.Atomic(Path.Combine(Home.Root,"reconnect.txt"),"");data.Awaiting="";DesktopRecovery.Audit(data.folder,"user_ended_tracking");}
   catch(Exception ex){Home.Error("stop_following",ex);return;}
  }
  data.Selected=tag;lastAction="";previous="";Poll();}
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
     Adopt(fresh,data.Selected);failedLaunch=false;chooseWss.Enabled=chooseOfficial.Enabled=true;lastAction="";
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
   data.Scan();
   RenderStatus(true);
  }catch(Exception x){Home.Error("watch",x);reason.Text=Ui.L("读取失败，已禁止重开。稍后自动重试。","Read failed. Restart is disabled. Retrying shortly.");restart.Enabled=false;}
 }
 void RenderStatus(bool allowNotifications){
   var q=data.Display;
   shownTag=q.thread;
   picker.Text=data.Awaiting!=""?Ui.L("验证原会话 ▾","Verifying ▾"):
    data.Selected!=""?Ui.L("已选会话 ▾","Selected ▾"):Ui.L("切换会话 ▾","Threads ▾");
   picker.Enabled=!failedLaunch;
   bool bad=data.error==""&&q.warning;
   bool known=data.error==""&&q.seen>0;
   bool ok=known&&q.mode=="WSS";
   string line=data.error!=""?Ui.L("状态未知","Status unknown"):
    q.mode=="IDLE"?(data.Awaiting==""?Ui.L("等待首个请求","Awaiting request"):Ui.L("等待 WSS 验证","Awaiting WSS")):
    q.mode=="HTTPS"?"HTTPS POST":ok?Ui.L("WSS 长连接","WSS reused"):
    q.mode=="失败"?Ui.L("WSS 失败","WSS failed"):Ui.L("WSS 待验证","Verifying WSS");
   mode.Text=line;mode.ForeColor=!known?blue:ok?mint:sand;
   tray.Icon=bad||q.mode=="失败"?orange:ok?green:gray;Icon=tray.Icon;
   session.Text=known?Journal.Short(q.thread)+"  ·  "+Home.Local(q.seen).Substring(11):
    q.thread!=""?Journal.Short(q.thread):Ui.L("等待本机日志","Waiting for local logs");
   if(data.error!="")note.Text=Ui.Message(data.error);
   else if(q.mode=="失败")note.Text=Ui.Message(q.reason);
   else if(currentMode==true&&bad)note.Text=Ui.L("检测到 HTTPS 记录，请核实其他客户端或后台版本","HTTPS detected. Check other instances and the active engine.");
   else if(data.Awaiting!=""&&!bad)note.Text=Ui.L("已指定原会话，等待真实请求复用 WSS","Waiting for the original thread to reuse WSS.");
   else if(bad){
    note.Text=data.Awaiting!=""?Ui.L("原会话仍为 HTTPS，请检查网络后再试","Still on HTTPS. Check the network before retrying."):
     q.reason!=""?Ui.L(q.reason+"，后续请求使用 HTTPS",Ui.Message(q.reason)):
     Ui.L("当前会话使用 HTTPS POST，重开可重新尝试连接","This thread uses HTTPS POST. Restart to retry WSS.");
   }else note.Text=ok?Ui.L("这条会话已复用 WSS，其他会话分开判断","WSS reuse confirmed for this thread. Other threads may differ."):
    Ui.L("等待复用记录，不发送测试消息","Waiting for WSS reuse. No test message will be sent.");
   var wire=data.wire;
   caption.Text=otherWindow?Ui.L("另有 Codex 在后台运行。官方原版的 WSS 流量未计入。","Multiple instances. WSS bytes from the official engine are excluded."):
    Ui.L("WSS 按帧计量，含帧头及掩码，不含握手、TLS 或代理开销。","WSS counts headers and masks. Excludes handshake, TLS and proxy overhead.");
   caption.ForeColor=otherWindow?sand:muted;
   time10.Text=Ui.L("启动于 ","Since ")+data.since.ToString("MM/dd HH:mm:ss",System.Globalization.CultureInfo.InvariantCulture);
   wireTitle.Text=wire.partial?Ui.L("WSS  ·  部分记录不可读","WSS  ·  Incomplete records"):Ui.L("WSS  ·  本次收发合计","WSS  ·  Total since launch");
   count.Text=wire.available?WireLedger.Format(wire.Total):Ui.L("未统计","Unmetered");
   wireUp.Text=Ui.L("↑  上传    ","↑  Sent    ")+(wire.available?WireLedger.Format(wire.tx):"—");
   wireDown.Text=Ui.L("↓  下载    ","↓  Received    ")+(wire.available?WireLedger.Format(wire.rx):"—");
   wireHint.Visible=!wire.available&&!graphHttp;
   chart.Visible=wire.available||graphHttp;
   wireHint.Text=wire.partial?Ui.L("无法完整读取本机计量文件","Some local frame records could not be read."):
    currentMode==false?Ui.L("官方原版没有帧计数，切换至 WSS 计量版后开始记录","The official engine has no frame counter. Switch to the metered engine to start counting."):
    !currentMode.HasValue?Ui.L("等待核实当前引擎","Checking which engine is running…"):
    !meteredEngine?Ui.L("当前引擎不提供字节数，重开启用后从新连接开始计量","This engine has no frame counter. Restart with metering to count new connections."):
    Ui.L("正在等待本次启动的第一条 WSS 计量记录","Waiting for the first WSS sample since launch.");
   httpSummary.Text=Ui.F("HTTPS  ·  本次上传    {0}   /   {1} 次",data.posts==1?"HTTPS  ·  Sent   {0}   /   1 request":"HTTPS  ·  Sent   {0}   /   {1} requests",WireLedger.Format(data.total),data.posts);
   last.Text=data.stamp==0?Ui.L("暂无 POST 记录","No POST logged"):Ui.L("上次 POST   ","Last POST   ")+Home.Local(data.stamp).Substring(11);
   sub.Text=Ui.L("近 10 分钟   ","Last 10 min   ")+WireLedger.Format(data.Recent())+
    Ui.L("     ·     仅计压缩请求体","    ·    Compressed bodies only")+(data.stamp==0?"":Ui.L("     ·     上次 ","    ·    Last ")+WireLedger.Format(data.last));
   net.Text=Ui.F("物理网卡      上传 {0}       下载 {1}\r\n虚拟网卡      发送 {2}       接收 {3}",
    "Physical      Sent {0}       Received {1}\r\nTunnel        Sent {2}       Received {3}",
    Home.MB(data.net[1]),Home.MB(data.net[0]),Home.MB(data.net[3]),Home.MB(data.net[2]));
   if(graphHttp){
    long now=Home.Now;chart.Rx=new long[60];chart.Tx=new long[60];
    foreach(var evt in data.all){
     long age=now-evt.stamp;
     if(age>=0&&age<600&&evt.kind=="HTTP_BODY")chart.Tx[59-(int)(age/10)]+=evt.bytes;
    }
    legend.Text=Ui.F("HTTPS   ·   近 10 分钟上传  {0}   ·   每格 10 秒","HTTPS  ·  {0} sent in 10 min  ·  10 s/bar",WireLedger.Format(data.Recent()));
   }else{
    chart.Rx=wire.rxBars;chart.Tx=wire.txBars;
    legend.Text=wire.available?Ui.F("WSS   ·   近 10 分钟收发  {0}   ·   每格 10 秒","WSS  ·  {0} in 10 min  ·  10 s/bar",WireLedger.Format(wire.Recent)):
     Ui.L("暂无 WSS 帧记录","No WSS frames recorded");
   }
   chart.Invalidate();
   string tip=(currentMode==true?Ui.L("WSS 专用 · ","WSS only · "):"Codex · ")+line+"  /  WSS "+count.Text;
   tray.Text=tip.Length>63?tip.Substring(0,63):tip;
   if(previous!=line||initial){
    previous=line;
    if(lastAction=="")reason.Text=Ui.L("各会话的连接方式可能不同。图表与网卡统计包含其他会话。","Charts and adapter totals include other threads.");
   }
   if(versionMismatch)ShowAction("上次切换未通过核验，请检查左下角的现用版本。");
   else if(q.mode=="失败"&&currentMode==true)ShowAction("请检查网络后重试。专用版不会改走 HTTPS。");
   else if(data.Verified!=""&&ok&&data.Verified==q.thread&&data.Verified==data.Selected)ShowAction("已核实原会话复用 WSS。");
   else if(ok&&currentMode==true&&lastAction.StartsWith("请检查网络"))ShowAction("当前会话已重新复用 WSS。");
   else if(bad&&data.Awaiting!=""&&lastAction!=""){
    reason.Text=Ui.L("重开已完成，原会话又出现 HTTPS，未自动再次重开。","Restarted. The original thread still uses HTTPS. No further restart is scheduled.");
   }
   ButtonState(bad);
   if(!allowNotifications)return;
   if(bad&&DateTime.Now.Subtract(lastNotify).TotalSeconds>300&&warned!=q.thread&&q.seen>=Home.Now-1800){
    warned=q.thread;
    Notify(Ui.L("Codex 正在使用 HTTPS POST","Codex is using HTTPS POST"),
     Ui.F("会话 {0}，点开查看。确认前不会重开。","Thread {0}. Click for details. Restart requires your confirmation.",Journal.Short(q.thread)),ToolTipIcon.Warning);
   }
   if(q.mode=="失败"&&currentMode==true&&q.seen>Home.Now-120&&warned!=q.thread&&DateTime.Now.Subtract(lastNotify).TotalSeconds>90){
    warned=q.thread;
    Notify(Ui.L("WSS 连接未完成","WSS connection failed"),Ui.Message(q.reason)+Ui.L("。网络恢复后可以再试。",". Try again when the network recovers."),ToolTipIcon.Warning);
   }
   if(!versionMismatch&&!bad&&ok){
    warned="";
    if(data.Restored==q.thread&&data.Restored!=""&&!initial){
     Notify(Ui.L("已看到 WSS 复用","WSS reuse confirmed"),Ui.F("会话 {0} 已再次使用长连接。","Thread {0} is reusing WSS.",data.Restored),ToolTipIcon.Info);
     data.Restored="";
    }
   }
   if(initial)data.Restored="";initial=false;
 }
 void Adopt(Process fresh,string selected){
  var next=new Journal(fresh.StartTime,Home.Root);
  next.Selected=selected;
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
  language.Enabled=trayLanguage.Enabled=false;
  restart.Text=Ui.L("正在核对…","Checking…");reason.ForeColor=sand;
  string folder=data.folder;
  attemptUtc=DateTime.UtcNow.Ticks;
  var flow=new Recovery();
  try{
   using(var job=new DesktopRecovery(data,owner,Handle,tag,strict,delegate(string m){
    ShowAction(m);
    if(m.StartsWith("请在 Codex 确认退出"))Notify(Ui.L("等待退出确认","Waiting for confirmation"),Ui.Message(m),ToolTipIcon.Info);
    restart.Text=flow.stage=="checking"?Ui.L("正在核对…","Checking…"):flow.stage=="quitting"?Ui.L("等待正常退出…","Waiting for exit…"):Ui.L("正在重新打开…","Reopening…");
   })){
    DesktopRecovery.Audit(folder,strict?"selected_wss_only":"selected_official");
    bool success=await flow.Run(job);
    if(job.next!=null&&!job.next.HasExited){
     Adopt(job.next,job.OpeningThread?tag:"");
     if(!success||currentMode!=strict){versionMismatch=true;ShowAction("后台版本未通过核验。请先不要发送消息，检查当前版本。");success=false;}
     else if(!strict&&data.Awaiting==""){ShowAction("已核实官方原版，保留自动回退。");}
     else if(strict){ShowAction(data.Awaiting==""?"已核实 WSS 专用版，请打开保存的会话。":"已核实 WSS 专用版。等待原会话的真实连接记录。");}
     DesktopRecovery.Audit(data.folder,success?(strict?"wss_only_engine_verified":"official_engine_verified"):"desktop_opened_server_unverified");
     Notify(success?Ui.L("已重开 Codex","Codex restarted"):Ui.L("需要核对连接","Check your connection"),Ui.Message(lastAction),success?ToolTipIcon.Info:ToolTipIcon.Warning);
    }else if(!success){
     if(flow.closed){failedLaunch=true;ShowFailedLaunch();}
     Notify(Ui.L("Codex 重开未完成","Codex restart incomplete"),Ui.Message(lastAction),ToolTipIcon.Warning);
    }
   }
  }catch(Exception ex){
   DesktopRecovery.Audit(folder,"restart_failed_"+flow.stage+"_"+ex.GetType().Name);Home.Error("restart",ex);
   try{failedLaunch=owner.HasExited;}catch{}
   ShowAction(failedLaunch?"Codex 已退出，请从桌面重新打开。":"重开未完成，未强制结束。可在记录里查看失败步骤。");
   Notify(Ui.L("Codex 重开未完成","Codex restart incomplete"),Ui.Message(lastAction),ToolTipIcon.Warning);
  }finally{
   shutting=false;asked=false;
   if(!IsDisposed){
    language.Enabled=trayLanguage.Enabled=true;
    chooseWss.Enabled=chooseOfficial.Enabled=!failedLaunch;
    if(failedLaunch)ShowFailedLaunch();else Poll();
   }
  }
 }
 protected override void Dispose(bool disposing){
  if(disposing){clock.Stop();clock.Dispose();quit.Dispose();tray.Visible=false;tray.Dispose();languages.Dispose();context.Dispose();threads.Dispose();green.Dispose();orange.Dispose();gray.Dispose();}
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
