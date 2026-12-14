using System;
using System.IO;
using System.Linq;
using LinkWatch;
internal class FixtureLogCheck {
 [STAThread]static int Main(string[] args){
  var j=new Journal(DateTime.Now.AddHours(-1),Path.Combine(Home.Codex,"journal-check"));
  j.Scan();var tag=j.Current.thread;var signs=j.all.Where(x=>x.thread==tag).Select(x=>x.kind).ToArray();
  Console.WriteLine("tagged_events="+signs.Length+" http_count="+j.posts+" mode="+j.Current.mode+" signals="+string.Join("|",signs));
  if(j.error!=""||j.posts!=0||!signs.Contains("WS_TOO_LARGE")||!signs.Contains("WS_REUSED")||j.Current.mode!="WSS")return 1;
  return 0;
 }
}