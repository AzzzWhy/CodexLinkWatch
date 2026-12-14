using System;
using System.Linq;
using System.IO;
using LinkWatch;
internal static class CheckLedger {
 public static int Main(string[] args){
  DateTime baseTime=DateTime.Now.AddMinutes(-8);
  var meter=new WireLedger(args[0],baseTime);
  meter.Scan(Home.Now);meter.Scan(Home.Now);
  var again=new WireLedger(args[0],baseTime);again.Scan(Home.Now);
  if(!meter.available||meter.partial||again.partial||again.rx!=meter.rx||again.tx!=meter.tx||meter.txBars.Sum()!=meter.tx||meter.rxBars.Sum()!=meter.rx)return 1;
  Console.WriteLine(Home.Json(new{rx=meter.rx,tx=meter.tx,recent=meter.Recent,resumed=again.Total}));
  return 0;
 }
}
