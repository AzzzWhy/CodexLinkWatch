"""Apply the LinkWatch Responses policy to the official OpenAI Codex rust-v0.177.4 tree."""
import difflib,hashlib,pathlib,sys,os,tarfile,json
base=pathlib.Path(os.environ["WSSBUILD"])
root=base/'source/codex-rs'
out=pathlib.Path(os.environ["WSSSRC"])
out.mkdir(parents=True,exist_ok=True)
changes={}
def edit(name,rows):
 f=root/name
 # Use a saved pristine source for a repeatable, checked patch.
 orig=base/'unmodified'/name
 if not orig.exists():
  orig.parent.mkdir(parents=True,exist_ok=True)
  orig.write_bytes(f.read_bytes())
 src=orig.read_text(encoding='utf8');s=src
 for a,b,count in rows:
  if s.count(a)!=count:raise ValueError((name,a[:55],s.count(a),count))
  s=s.replace(a,b)
 changes[name]=(src,'// Modified for CodexLinkWatch: WSS-only Responses transport. See WSS/NOTICE.\n'+s)
def once(a,b):return a,b,1
def insert(a,extra):return once(a,a+extra)
edit('core/src/client.rs',[
 once('enum WebsocketStreamOutcome {','''/// Local transport policy for the dedicated LinkWatch executable only.
/// The official binary is left untouched. Auth, tools and other APIs keep their own transports.
pub(crate) const LINKWATCH_WSS_ONLY: bool = true;

enum WebsocketStreamOutcome {'''),
 insert('    fn force_http_fallback(&self, session_telemetry: &SessionTelemetry, err: &CodexErr) -> bool {','''
        if LINKWATCH_WSS_ONLY {
            let reason: &'static str = CodexErrKind::from(err).into();
            let http_status_code = err.http_status_code_value();
            warn!(reason, http_status_code, "WSS-only: HTTP fallback blocked");
            self.store_cached_websocket_session(WebsocketSession::default());
            return false;
        }'''),
 ('''                    self.try_switch_fallback_transport(
                        session_telemetry,
                        &provider.map_api_error(err),
                    );''','''                    let err = provider.map_api_error(err);
                    self.try_switch_fallback_transport(session_telemetry, &err);
                    if LINKWATCH_WSS_ONLY {
                        return Err(CodexErr::Fatal(format!(
                            "WSS-only: the server refused the WebSocket upgrade (426). No HTTP POST was sent. {err}"
                        )));
                    }''',2),
 insert('''                        Err(err) if err.requires_http_fallback() => {
                            self.try_switch_fallback_transport(session_telemetry, &err);''','''
                            if LINKWATCH_WSS_ONLY {
                                return Err(err);
                            }'''),
 once('''                ResponsesHttpExecutor::new(&self.client)
                    .stream_responses_http(''','''                if LINKWATCH_WSS_ONLY {
                    warn!("WSS-only: Responses HTTP POST blocked before serialization");
                    return Err(CodexErr::Fatal(
                        "WSS-only: this model provider did not open a WebSocket. HTTP POST is disabled.".to_owned(),
                    ));
                }
                ResponsesHttpExecutor::new(&self.client)
                    .stream_responses_http('''),
 once('''    ) -> Result<OpenedModelResponse> {
        let auth_manager = self.client.state.provider.auth_manager();''','''    ) -> Result<OpenedModelResponse> {
        // Shared final guard for every core Responses HTTP call, including background compaction.
        if LINKWATCH_WSS_ONLY {
            warn!("WSS-only: Responses HTTP executor blocked");
            return Err(CodexErr::Fatal("WSS-only: Responses HTTP executor disabled.".into()));
        }
        let auth_manager = self.client.state.provider.auth_manager();'''),
 once('''    /// Permanently disables WebSockets for this Codex session and resets WebSocket state.''','''    /// In the dedicated build only the failed WebSocket state is reset. No switch is allowed.''')
])
edit('core/src/responses_retry.rs',[
 once('''    if turn_context
        .config
        .features
        .enabled(Feature::UnboundedConnectionRetries)''','''    if !crate::client::LINKWATCH_WSS_ONLY
        && turn_context
            .config
            .features
            .enabled(Feature::UnboundedConnectionRetries)'''),
 insert('''    let requires_http_fallback = err.requires_http_fallback();''','''
    // The normal loop resets the retry budget when a server requests HTTP.
    // Surface the error instead. A future user request can open a fresh WSS connection.
    if crate::client::LINKWATCH_WSS_ONLY
        && (requires_http_fallback || retry_state.retries >= max_retries)
    {
        client_session.try_switch_fallback_transport(&turn_context.session_telemetry, &err);
        return Err(CodexErr::Fatal(format!(
            "WSS-only: WebSocket request failed. No HTTP fallback. Retry after connectivity returns. {err}"
        )));
    }''')
])
edit('core/src/session/async_compaction.rs',[
 once('''    features.enabled(Feature::AsyncCompaction)
        && sess.allows_auto_compaction()''','''    // The background implementation is HTTP-only. Foreground compaction uses
    // ModelClientSession::open_model_response and shares the WSS-only policy.
    !crate::client::LINKWATCH_WSS_ONLY
        && features.enabled(Feature::AsyncCompaction)
        && sess.allows_auto_compaction()''')
])
edit('codex-api/src/endpoint/responses_websocket/connector.rs',[
 insert('''            .map_err(|err| ApiError::Stream(format!("failed to build websocket URL: {err}")))?;''','''
        if ws_url.scheme() != "wss" {
            return Err(ApiError::Stream(
                "WSS-only: insecure model WebSocket URL rejected before connecting".into(),
            ));
        }''')
])
if __name__=='__main__':
 diff=[]
 for name,(orig,new) in changes.items():
  path=root/name
  if path.read_text('utf8') not in (orig,new):raise ValueError('unexpected local edit: '+name)
  if path.read_text('utf8')!=new:path.write_text(new,encoding='utf8',newline='\n')
  diff.extend(difflib.unified_diff(orig.splitlines(True),new.splitlines(True),fromfile='a/codex-rs/'+name,tofile='b/codex-rs/'+name))
 (out/'codex-0.177.4-wss-only.patch').write_text(''.join(diff),encoding='utf8',newline='\n')
 print('patched',len(changes),'files,',len(diff),'lines with context')
