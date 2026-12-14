// Compile this partial class only for the isolated language tests.
// The production UI runs with an unnamed quit event, no tray icon and no timer.
using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

namespace LinkWatch {
internal sealed partial class MeterForm {
 static void Require(bool ok,string label){
  if(!ok)throw new InvalidDataException(label);
 }
 static IEnumerable<Control> AllControls(Control root){
  foreach(Control c in root.Controls){
   yield return c;
   foreach(var child in AllControls(c))yield return child;
  }
 }
 static bool Han(string value){return Regex.IsMatch(value,@"[\u4e00-\u9fff]");}
 void CheckLabels(string step){
  Refresh();
  foreach(var c in AllControls(this)){
   if(!c.Visible||String.IsNullOrEmpty(c.Text)||c==language)continue;
   if(Ui.Code==Ui.English)Require(!Han(c.Text),"Untranslated: "+c.Text);
   var size=TextRenderer.MeasureText(c.Text,c.Font,new Size(Math.Max(1,c.Width-3),Int32.MaxValue),
    TextFormatFlags.WordBreak|TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix);
   if(size.Height>c.Height||size.Width>c.Width)
    throw new InvalidDataException("Check layout "+step+" "+c.Text+" "+size+" in "+c.Size);
  }
  if(Ui.Code==Ui.English){
   foreach(ToolStripItem c in context.Items)if(c!=trayLanguage)Require(!Han(c.Text),"tray translation");
   ChooseThread();
   foreach(ToolStripItem c in threads.Items)Require(!Han(c.Text),"thread selection translation");
  }
 }
 void SavePreview(string directory,string file){
  if(!Testing||directory=="")return;
  using(var b=new Bitmap(Width,Height)){
   DrawToBitmap(b,new Rectangle(0,0,Width,Height));
   b.Save(Path.Combine(directory,file+".png"),System.Drawing.Imaging.ImageFormat.Png);
  }
 }
 void PickLanguage(bool fromTray,int index,string expected){
  var items=fromTray?trayLanguage.DropDownItems:languages.Items;
  items[index].PerformClick();
  Require(Ui.Preference==expected,"language menu");
  Ui.Refresh();
  Require(Ui.Preference==expected,"saved preference");
  foreach(var menu in new[]{trayLanguage.DropDownItems,languages.Items}){
   Require(menu.Cast<ToolStripMenuItem>().Count(i=>i.Checked)==1,"single checkmark");
   Require(((ToolStripMenuItem)menu[index]).Checked,"matching language menus");
  }
 }
 void VerifyPanel(string directory){
  Require(Testing,"isolated panel only");
  currentMode=true;meteredEngine=true;
  data.Engine="wss-only";
  ShowEngine();
  RenderStatus(false);
  var bytes=data.wire.Total;
  var sessionTag=data.Current.thread;
  Require(bytes>0&&sessionTag!=""&&data.Current.mode=="WSS","sample data");
  PickLanguage(false,1,Ui.Chinese);
  Require(mode.Text=="WSS 长连接"&&chooseOfficial.Text=="官方原版","Chinese WSS");
  CheckLabels("WSS zh");SavePreview(directory,"panel-example");
  PickLanguage(true,2,Ui.English);
  Require(mode.Text=="WSS reused"&&chooseOfficial.Text=="Official","English WSS");
  CheckLabels("WSS en");SavePreview(directory,"panel-example.en");
  Require(!Han(data.Summary())&&data.Summary().Contains("\"uiLanguage\":\"en\""),"English summary");
  Require(data.wire.Total==bytes&&data.Current.thread==sessionTag,"state retained");
  data.Selected=sessionTag;graphHttp=true;
  data.Ingest(new LinkEvent{stamp=Home.Now,thread=data.Selected,kind="HTTP_BODY",bytes=4194304,raw=7812345});
  currentMode=false;meteredEngine=false;chooseOfficial.Checked=true;
  data.Engine="official";
  RenderStatus(false);
  PickLanguage(false,1,Ui.Chinese);
  Require(mode.Text=="HTTPS POST"&&graphHttp&&data.Selected==sessionTag,"preserve chart and session");
  CheckLabels("POST zh");
  PickLanguage(false,2,Ui.English);
  Require(legend.Text.StartsWith("HTTPS")&&data.total==4194304,"preserve HTTP counters");
  CheckLabels("POST en");SavePreview(directory,"http.en");
  // A newer request in another thread must not replace the pinned thread in either snapshot.
  const string other="0abcdef7654321";
  data.Ingest(new LinkEvent{stamp=Home.Now,thread=other,kind="WS_REUSED"});
  var serializer=new System.Web.Script.Serialization.JavaScriptSerializer();
  for(int index=1;index<=2;index++){
   PickLanguage(index==1,index,index==1?Ui.Chinese:Ui.English);
   Require(mode.Text=="HTTPS POST"&&shownTag==sessionTag&&data.Current.thread==other,"selected vs latest thread");
   foreach(var path in new[]{Path.Combine(Home.Root,"current.json"),Path.Combine(data.folder,"summary.json")}){
    var obj=serializer.Deserialize<Dictionary<string,object>>(File.ReadAllText(path));
    Require((string)obj["modeCode"]=="WSS"&&(string)obj["latestThread"]==other,"latest WSS in snapshot");
    Require((string)obj["displayModeCode"]=="HTTPS"&&(string)obj["displayThread"]==sessionTag,"pinned HTTPS in snapshot");
    Require((string)obj["uiLanguage"]==Ui.Code,"snapshot language");
   }
  }
  SelectThread(other);
  Require(mode.Text=="WSS reused"&&File.ReadAllText(Path.Combine(Home.Root,"current.json")).Contains("\"displayModeCode\":\"WSS\""),"publish selection without new traffic");
  SelectThread("");
  Require(data.Display.thread==sessionTag&&shownTag==sessionTag&&mode.Text=="HTTPS POST","automatic recent fallback priority");
  SelectThread(sessionTag);
  currentMode=true;meteredEngine=true;graphHttp=false;chooseWss.Checked=true;ShowEngine();
  foreach(var signal in new[]{"WS_TRY","WS_AUTH","WS_FAIL","WS_TLS_EOF","WS_TIMEOUT","WS_DENIED","WS_BLOCKED","WS_TOO_LARGE","FALLBACK","WS_REUSED"}){
   data.Ingest(new LinkEvent{stamp=Home.Now,thread=sessionTag,kind=signal});
   RenderStatus(false);
   CheckLabels(signal);
   Require(!Han(data.Summary()),"summary translation "+signal);
   if(signal=="WS_TOO_LARGE")SavePreview(directory,"failure.en");
  }
  graphHttp=false;currentMode=false;meteredEngine=false;
  data.wire.available=false;
  PickLanguage(false,1,Ui.Chinese);CheckLabels("unmetered zh");
  PickLanguage(true,2,Ui.English);CheckLabels("unmetered en");
  Require(count.Text=="Unmetered","unmetered text");
  SavePreview(directory,"unmetered.en");
  failedLaunch=true;ShowAction("Codex 已退出，请从桌面重新打开。");
  PickLanguage(true,1,Ui.Chinese);CheckLabels("recovery zh");
  PickLanguage(true,2,Ui.English);CheckLabels("recovery en");
  Require(reason.Text.Contains("desktop")&&mode.Text=="Restart incomplete","recovery state");
  failedLaunch=false;
  PickLanguage(false,0,Ui.Auto);
  Require(data.Current.thread==sessionTag&&data.wire.Total==bytes&&data.total==4194304,"no accounting change");
 }
 [STAThread] public static int Main(string[] args){
  Console.OutputEncoding=new System.Text.UTF8Encoding(false);
  try{return RunChecks(args);}
  catch(Exception e){Console.WriteLine(e.ToString());return 1;}
 }
 static int RunChecks(string[] args){
  Require(Environment.GetEnvironmentVariable("LINKWATCH_TEST")=="1"&&File.Exists(Path.Combine(Home.Codex,"language-test.fixture")),"isolated fixture required");
  Require(Ui.Resolve(Ui.Auto,new CultureInfo("zh-TW"))==Ui.Chinese&&Ui.Resolve(Ui.Auto,new CultureInfo("zh-CN"))==Ui.Chinese,"Chinese system language");
  Require(Ui.Resolve(Ui.Auto,new CultureInfo("en-US"))==Ui.English&&Ui.Resolve(Ui.Auto,new CultureInfo("fr-FR"))==Ui.English,"English fallback");
  Require(Ui.Resolve(Ui.English,new CultureInfo("zh-CN"))==Ui.English&&Ui.Resolve(Ui.Chinese,new CultureInfo("en-US"))==Ui.Chinese,"override system");
  var originalCulture=Thread.CurrentThread.CurrentCulture;
  try{
   Thread.CurrentThread.CurrentCulture=new CultureInfo("th-TH");
   long stamp=Home.Now;
   Require(Home.Local(stamp)==DateTimeOffset.FromUnixTimeSeconds(stamp).ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture),"portable CSV timestamp");
   Thread.CurrentThread.CurrentCulture=new CultureInfo("fr-FR");
   Require(Home.MB(1250000)=="1.25 MB","consistent counter format");
  }finally{Thread.CurrentThread.CurrentCulture=originalCulture;}
  var preferenceFile=Path.Combine(Home.Root,"language.txt");
  Directory.CreateDirectory(Home.Root);
  File.WriteAllText(preferenceFile,"invalid preference");
  Ui.Refresh();Require(Ui.Preference==Ui.Auto,"invalid preference uses system");
  File.WriteAllText(preferenceFile,new string('z',100));
  Ui.Refresh();Require(Ui.Preference==Ui.Auto,"long preference uses system");
  Require(Ui.Select(Ui.English),"save");
  foreach(var line in File.ReadAllLines(Path.Combine(Home.Codex,"messages.txt"))){
   Require(!Han(Ui.Message(line)),"message missing translation: "+line);
  }
  Application.EnableVisualStyles();
  Application.SetCompatibleTextRenderingDefault(false);
  Edition.Save(true);
  var j=new Journal(DateTime.Now.AddMinutes(-14),Home.Root);
  j.Scan();
  j.net=new long[]{118467934,26780588,54634723,14674983};
  using(var p=Process.GetCurrentProcess())
  using(var ev=new EventWaitHandle(false,EventResetMode.AutoReset))
  using(var ui=new MeterForm(j,p,ev,false,true)){
   ui.StartPosition=FormStartPosition.Manual;ui.Location=new Point(-18000,-18000);
   ui.ShowInTaskbar=false;ui.Opacity=0;ui.Show();Application.DoEvents();
   ui.VerifyPanel(args.Length==1?args[0]:"");
  }
  Console.WriteLine("Language menus, preference, UI layout, protocols, summaries and restart messages OK");
  return 0;
 }
}
}
