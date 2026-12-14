// Run only from test_monitor.py with a synthetic log in a fresh profile.
using System;
using System.IO;
using System.Linq;
using LinkWatch;

internal static class MonitorChecks {
    static void Require(bool ok, string check) {
        if (!ok) throw new InvalidDataException(check);
    }

    [STAThread] public static int Main(string[] args) {
        Require(Environment.GetEnvironmentVariable("LINKWATCH_TEST")=="1" &&
            File.Exists(Path.Combine(Home.Codex,"synthetic-log.fixture")), "test profile required");
        RecoveryValidation.CheckOffline(Home.Codex);
        Require(WireLedger.Test(Home.Codex)==6,"ledger tests");
        DateTime start=DateTime.Now.AddMinutes(-2);
        var j=new Journal(start,Home.Root);
        j.Scan();
        Require(j.error=="" && j.Current.mode=="WSS","last reused WSS");
        Require(j.posts==2 && j.total==246 && j.raw==2000 && j.Recent()==246,"HTTPS totals");
        Require(j.all.Any(x=>x.kind=="WS_DENIED") && j.all.Any(x=>x.kind=="WS_TOO_LARGE"),"failure classification");
        Require(j.all.Count==7 && j.all.All(x=>x.thread=="1234567890abcd"),"filter and short tag");
        Require(j.Summary().Contains("\"websocketBytes\":null"),"unavailable is not zero");
        j.Scan();
        var reopened=new Journal(start,Home.Root);
        reopened.Scan();
        Require(j.total==246 && reopened.total==246 && reopened.posts==2 && reopened.Current.mode=="WSS","resume without double counting");
        foreach(string f in Directory.GetFiles(Home.Root,"*",SearchOption.AllDirectories)) {
            string s=File.ReadAllText(f);
            Require(!s.Contains("NOT_FOR_LOGS") && !s.Contains("12345678-1234-1234-1234-12345690abcd"),"raw log or full ID copied");
        }
        Console.WriteLine("Mock restart 10, session checks 5, ledger 6, synthetic journal OK");
        return 0;
    }
}
