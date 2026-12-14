"""Offline app-server reconnect and monitor-ingestion check. Temporary user profiles only."""
from pathlib import Path
import os, sys, subprocess, csv, json, tempfile

def require(val, message):
    if not val:
        raise RuntimeError(message)

def run(exe, checker, tmp):
    os.environ["WSSBUILD"] = str(tmp)
    from contextlib import redirect_stdout
    import appserver_tests as app
    original = app.opts
    wire = tmp / "wire"
    wire.mkdir()
    def isolated(home, fixture, web):
        options = original(home, fixture, web)
        options.update(CODEX_LINKWATCH_WIRE_DIR=str(wire), HOME=str(home),
                       APPDATA=str(home/"Roaming"), LOCALAPPDATA=str(home/"Local"),
                       USERPROFILE=str(home), TEMP=str(home), TMP=str(home))
        return options
    app.opts = isolated
    with (tmp / "result.log").open("w",encoding="utf8") as log, redirect_stdout(log):
        results = [app.check_same(exe, mode) for mode in ["426", "disconnect"]]
    require(all(t["passed"] and not t["post_count"] for t in results), "reconnect or POST")
    files = list(wire.glob("*.csv"))
    require(len(files)==2,"missing independent process data")
    rx=tx=0
    for file in files:
        with file.open("r",encoding="ascii",newline="") as stream:
            entries=list(csv.DictReader(stream))
        dr=int(entries[-1]["rx_frame_bytes_total"])
        dt=int(entries[-1]["tx_frame_bytes_total"])
        require(min(dr,dt)>0,"empty meter")
        rx+=dr
        tx+=dt
    value={"ok":True,"processes":len(files),"rx":rx,"tx":tx,"tests":results}
    if checker:
        read = subprocess.check_output([str(checker),str(tmp)], creationflags=0x08000000)
        ledger=json.loads(read)
        require(ledger=={"rx":rx,"tx":tx,"recent":rx+tx,"resumed":rx+tx},"ledger aggregation mismatch")
        value["monitor"]=ledger
    print(json.dumps(value))

if __name__ == "__main__":
    sys.dont_write_bytecode=True
    with tempfile.TemporaryDirectory(prefix="WssBridge-",ignore_cleanup_errors=True) as base:
        try:
            run(Path(sys.argv[1]).resolve(strict=True),Path(sys.argv[2]).resolve(strict=True) if len(sys.argv)>2 else None,Path(base))
        finally:
            # Some Windows helper handles are released after app-server itself has exited.
            import time
            time.sleep(2.0)
