from pathlib import Path
import os,difflib
B=Path(os.environ['WSSBUILD'])
out=Path(os.environ['WSSSRC'])
api='source/codex-rs/codex-api/src/endpoint/'
v='vendor/tungstenite-rs/src/protocol/'
changes={}
def rep(name,old,new,n=1):
    if name not in changes:
        p=B/name
        original=p.read_text('utf8') if p.exists() else ''
        changes[name]=[original,original]
    item=changes[name]
    assert item[1].count(old)==n,(name,old[:60],item[1].count(old))
    item[1]=item[1].replace(old,new)
f=v+'frame/mod.rs'
rep(f,'pub(super) struct FrameCodec {','''pub(super) struct FrameCodec {
    // LinkWatch: opt-in post-upgrade frame lengths only, no content.
    meter: Option<fn(usize, usize)> ,'''.replace('> ,','>,'))
rep(f,'            out_buffer: <_>::default(),','''            meter: None,
            out_buffer: <_>::default(),''',2)
rep(f,'impl FrameCodec {','''impl FrameCodec {
    pub(super) fn set_frame_meter(&mut self, meter: fn(usize, usize)) {
        // A first inbound frame can share the HTTP 101 read.
        if self.meter.is_none() { meter(self.in_buffer.len(), 0); }
        self.meter = Some(meter);
    }
''')
rep(f,'        self.in_buffer.truncate(len + size.as_ref().copied().unwrap_or(0));','''        let received = size.as_ref().copied().unwrap_or(0);
        self.in_buffer.truncate(len + received);
        if let Some(meter) = self.meter { meter(received, 0); }''')
rep(f,'            let len = stream.write(&self.out_buffer)?;','''            let len = stream.write(&self.out_buffer)?;
            if let Some(meter) = self.meter { meter(0, len); }''')
for name,anchor,body in [(v+'mod.rs','impl<Stream> WebSocket<Stream> {','self.context.frame.set_frame_meter(meter);'),('vendor/tokio-tungstenite/src/lib.rs','impl<S> WebSocketStream<S> {','self.inner.set_frame_meter(meter);'),('source/codex-rs/websocket-client/src/lib.rs','impl WebSocketConnection {','''match &mut self.inner {
            Some(Either::Left(s)) => s.set_frame_meter(meter),
            Some(Either::Right(s)) => s.set_frame_meter(meter),
            None => {}
        }''')]:
    rep(name,anchor,anchor+'''
    /// LinkWatch: count successful frame reads and writes before TLS.
    pub fn set_frame_meter(&mut self, meter: fn(usize, usize)) {
        '''+body+'''
    }
''')
f=api+'responses_websocket.rs'
rep(f,'use crate::RESPONSES_PATH;', '''mod linkwatch_wire;
use crate::RESPONSES_PATH;''')
rep(f,'''        Ok((stream, response)) => {
            info!(
                status = response.status().as_u16(),''','''        Ok((mut stream, response)) => {
            if url.scheme() == "wss" && linkwatch_wire::start() {
                stream.set_frame_meter(linkwatch_wire::record);
            }
            info!(
                status = response.status().as_u16(),''')
rep(f,'        self.pump_task.abort();','''        self.pump_task.abort();
        linkwatch_wire::flush();''')
f=api+'responses_websocket/linkwatch_wire.rs'
rep(f,'','''//! Optional local byte counts for model sockets only. No URL, headers, or payload are saved.
use std::io::Write;
use std::path::PathBuf;
use std::sync::Mutex;
use std::sync::OnceLock;
use std::sync::atomic::{AtomicU64, Ordering};
use std::time::{Duration, SystemTime, UNIX_EPOCH};

static RX: AtomicU64 = AtomicU64::new(0);
static TX: AtomicU64 = AtomicU64::new(0);
static REPORTER: OnceLock<Option<Mutex<Report>>> = OnceLock::new();
struct Report {
    path: PathBuf,
    last: Option<(u64, u64)>,
}
fn now() -> u128 {
    SystemTime::now().duration_since(UNIX_EPOCH).unwrap_or_default().as_millis()
}
pub(super) fn record(rx: usize, tx: usize) {
    if rx != 0 { RX.fetch_add(rx as u64, Ordering::Relaxed); }
    if tx != 0 { TX.fetch_add(tx as u64, Ordering::Relaxed); }
}
pub(super) fn flush() {
    let Some(Some(state)) = REPORTER.get() else { return; };
    let Ok(mut state) = state.lock() else { return; };
    let pair = (RX.load(Ordering::Relaxed), TX.load(Ordering::Relaxed));
    if state.last == Some(pair) { return; }
    let Ok(mut f) = std::fs::OpenOptions::new().append(true).open(&state.path) else { return; };
    let line = format!("{},{},{}\\n", now(), pair.0, pair.1);
    if f.write_all(line.as_bytes()).is_ok() { state.last = Some(pair); }
}
fn setup() -> Option<Mutex<Report>> {
    let dir = PathBuf::from(std::env::var_os("CODEX_LINKWATCH_WIRE_DIR")?);
    if !dir.is_absolute() || !dir.is_dir() { return None; }
    let path = dir.join(format!("{}-{}.csv", now(), std::process::id()));
    let mut f = std::fs::OpenOptions::new().create_new(true).write(true).open(&path).ok()?;
    f.write_all(b"unix_ms,rx_frame_bytes_total,tx_frame_bytes_total\\n").ok()?;
    std::thread::Builder::new().name("linkwatch-meter".to_owned()).spawn(|| loop {
        std::thread::sleep(Duration::from_millis(750));
        flush();
    }).ok()?;
    Some(Mutex::new(Report {path, last: None}))
}
pub(super) fn start() -> bool {
    let enabled = REPORTER.get_or_init(setup).is_some();
    if enabled { flush(); }
    enabled
}
''')
for name,pair in changes.items():
    pair[1]='// Modified for CodexLinkWatch: optional WebSocket frame accounting. See WSS/NOTICE.\n'+pair[1]
diff=[]
for name,(old,new) in changes.items():
    diff.extend(difflib.unified_diff(old.splitlines(True),new.splitlines(True),fromfile='a/'+name,tofile='b/'+name))
for name,(old,new) in changes.items():
    (B/name).write_text(new,encoding='utf8',newline='\n')
(out/'linkwatch-wire.patch').write_text(''.join(diff),encoding='utf8',newline='\n')
print('metered',len(changes),'sources')
