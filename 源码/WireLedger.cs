using System;
using System.IO;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace LinkWatch {
// WSS frame counters are cumulative per backend. Seek over complete rows only.
// This ledger is rebuilt from local counters if the panel is restarted.
internal sealed class WireLedger {
 sealed class Cursor {internal long offset,rx,tx;internal bool read;}
 readonly Dictionary<string,Cursor> files=new Dictionary<string,Cursor>(StringComparer.OrdinalIgnoreCase);
 readonly Dictionary<long,long[]> recent=new Dictionary<long,long[]>();
 readonly string dir;
 readonly long startedMs;
 internal bool available,partial;
 internal long rx,tx,lastMs,firstMs,rx600,tx600;
 internal long[] rxBars=new long[60],txBars=new long[60];
 internal long Total{get{return rx+tx;}}
 internal long Recent{get{return rx600+tx600;}}
 internal WireLedger(string root,DateTime began){
  dir=Path.Combine(root,"wire");
  startedMs=new DateTimeOffset(began).ToUnixTimeMilliseconds();
 }
 internal static string Format(long n){
  if(n<1000)return n+" B";
  if(n<1000000)return (n/1000.0).ToString("0.0",CultureInfo.InvariantCulture)+" KB";
  return Home.MB(n);
 }
 internal string State{get{return partial?"partial":available?"measured":"unavailable";}}
 internal long? Measured(long n){return available?(long?)n:null;}
 static bool Number(string s,out long n){return long.TryParse(s,NumberStyles.None,CultureInfo.InvariantCulture,out n);}
 void Row(Cursor log,string line,long now){
  if(line=="unix_ms,rx_frame_bytes_total,tx_frame_bytes_total")return;
  var q=line.Split(','); long ms,r,t;
  if(q.Length!=3||!Number(q[0],out ms)||!Number(q[1],out r)||!Number(q[2],out t)
   ||ms<startedMs||ms/1000>now+60||r<log.rx||t<log.tx||r>1000000000000000L||t>1000000000000000L){partial=true;return;}
  long down=r-log.rx,up=t-log.tx;
  if(!log.read){log.read=true;firstMs=available?Math.Min(ms,firstMs):ms;available=true;}
  log.rx=r;log.tx=t;rx+=down;tx+=up;lastMs=Math.Max(ms,lastMs);
  long sec=ms/1000;
  if(sec<=now-600||down+up==0)return;
  long[] v;
  if(!recent.TryGetValue(sec,out v))recent[sec]=v=new long[2];
  v[0]+=down;v[1]+=up;
 }
 void Read(string path,long now){
  Cursor log;
  if(!files.TryGetValue(path,out log))files[path]=log=new Cursor();
  using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
   if(f.Length<log.offset){partial=true;return;}
   if(f.Length==log.offset)return;
   f.Seek(log.offset,SeekOrigin.Begin);
   byte[] buf=new byte[8192];int n;
   var line=new StringBuilder(80);
   while((n=f.Read(buf,0,buf.Length))>0){
    for(int i=0;i<n;i++){
     if(buf[i]==10){
      Row(log,line.ToString().TrimEnd('\r'),now);
      log.offset=f.Position-n+i+1;line.Length=0;
     }else if(line.Length<128)line.Append((char)buf[i]);
     else partial=true;
    }
   }
  }
 }
 internal bool Scan(long now){
  long previous=lastMs,oldSum=Total;
  bool oldPartial=partial;
  try{
   if(Directory.Exists(dir)){
    foreach(var path in Directory.EnumerateFiles(dir,"*.csv")){
     string name=Path.GetFileName(path);
     if(!Regex.IsMatch(name,@"^\d{13}-\d{1,10}\.csv$")||Home.Num(name.Substring(0,13))<startedMs)continue;
     try{Read(path,now);}catch(IOException){partial=true;}catch(UnauthorizedAccessException){partial=true;}
    }
   }
  }catch(IOException){partial=true;}catch(UnauthorizedAccessException){partial=true;}
  Array.Clear(rxBars,0,60);Array.Clear(txBars,0,60);rx600=tx600=0;
  var expire=new List<long>();
  foreach(var mark in recent){
   long age=now-mark.Key;
   if(age>=600){expire.Add(mark.Key);continue;}
   if(age<0)continue;
   int i=59-(int)(age/10);rxBars[i]+=mark.Value[0];txBars[i]+=mark.Value[1];
   rx600+=mark.Value[0];tx600+=mark.Value[1];
  }
  foreach(long k in expire)recent.Remove(k);
  return previous!=lastMs||oldSum!=Total||oldPartial!=partial;
 }
 internal static int Test(string scratch){
  var begin=DateTime.Now.AddMinutes(-20);
  var dir=Path.Combine(scratch,"wire-test");
  var folder=Path.Combine(dir,"wire");Directory.CreateDirectory(folder);
  var ledger=new WireLedger(dir,begin);
  long now=Home.Now,epoch=(now-800)*1000;
  var f=Path.Combine(folder,epoch+"-123.csv");
  var g=Path.Combine(folder,(epoch+1)+"-456.csv");
  File.WriteAllText(Path.Combine(folder,(epoch-900000)+"-456.csv"),epoch+",999,888\n",Encoding.ASCII);
  ledger.Scan(now);
  if(ledger.Measured(ledger.Total)!=null)throw new InvalidDataException("old counters");
  File.WriteAllText(f,"unix_ms,rx_frame_bytes_total,tx_frame_bytes_total\n"+epoch+",100,200\n"+(now*1000)+",165,25",Encoding.ASCII);
  ledger.Scan(now);if(!ledger.available||ledger.Total!=300||ledger.Recent!=0)throw new InvalidDataException("partial read");
  File.AppendAllText(f,"0\n"+(now*1000)+",165,250\n",Encoding.ASCII);
  File.WriteAllText(g,(now*1000-11000)+",11,15\n",Encoding.ASCII);
  ledger.Scan(now);ledger.Scan(now);
  if(ledger.rx!=176||ledger.tx!=265||ledger.rx600!=76||ledger.tx600!=65||ledger.txBars[58]!=15||ledger.rxBars[59]!=65||ledger.partial)throw new InvalidDataException("delta");
  var resumed=new WireLedger(dir,begin);resumed.Scan(now);
  if(resumed.Total!=441||resumed.Recent!=141)throw new InvalidDataException("resume");
  resumed.Scan(now+600);if(resumed.Total!=441||resumed.Recent!=0)throw new InvalidDataException("600s");
  File.AppendAllText(f,(now*1000)+",1,1\n",Encoding.ASCII);
  resumed.Scan(now);if(!resumed.partial||resumed.Total!=441)throw new InvalidDataException("counter reset");
  return 6;
 }
}
}
