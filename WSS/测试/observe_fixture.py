"""Run the real stdio app-server against an offline WSS fixture. No desktop launch."""
from local_wss_tests import *
import queue
def check_same(exe,initial='426',stock=False):
 fx=Fixture(initial);temp=T/('same-session-'+uuid.uuid4().hex[:12]);env=opts(temp,fx,True)
 env.pop("RUST_LOG",None)
 cfg=temp/'config.toml'
 cfg.write_text(cfg.read_text(encoding='utf8').replace('[feedback]\nenabled = false','[feedback]\nenabled = true'),encoding='utf8')
 q=queue.Queue();events=[];result={};idx=0
 cmd=[str(exe),'-c','features.code_mode_host=true','app-server']
 log=(temp/'app-server.log').open('wb')
 main=subprocess.Popen(cmd,cwd=temp,env=env,stdin=subprocess.PIPE,stdout=subprocess.PIPE,stderr=log,creationflags=0x08000000)
 def reader():
  for line in main.stdout:
   try:
    v=json.loads(line);q.put(v)
   except:pass
  q.put(None)
 threading.Thread(target=reader,daemon=True).start()
 def send(data):
  main.stdin.write(json.dumps(data).encode()+b'\n');main.stdin.flush()
 def wait(pred,timeout=45):
  start=time.time()
  while time.time()-start<timeout:
   msg=q.get(timeout=max(.1,timeout-(time.time()-start)))
   if msg is None:raise RuntimeError("server exited "+str(main.poll()))
   if 'method' in msg:events.append(msg['method'])
   if 'method' in msg and 'id' in msg:
    send(dict(id=msg['id'],error=dict(code=-32601,message='No client tools in fixture')))
   if pred(msg):return msg
  raise TimeoutError('RPC timed out')
 def rpc(name,params):
  nonlocal idx
  idx+=1;send(dict(id=idx,method=name,params=params))
  reply=wait(lambda m:m.get('id')==idx and 'method' not in m)
  if 'error' in reply:raise RuntimeError(str(reply['error'])[:220])
  return reply['result']
 try:
  init=rpc('initialize',{'clientInfo':{'name':'linkwatch_fixture','version':'1.1.0'},'capabilities':{'experimentalApi':True}})
  send(dict(method='initialized',params={}))
  thread=rpc('thread/start',dict(model='gpt-5',modelProvider='loopback',cwd=str(temp),ephemeral=False,approvalPolicy='never',sandbox='read-only'))['thread']['id']
  def do_turn():
   turn=rpc('turn/start',dict(threadId=thread,input=[dict(type='text',text='Return LOCAL_WSS_OK without tools.',text_elements=[])]))['turn']['id']
   ev=wait(lambda msg: msg.get('method')=='turn/completed' and msg['params']['threadId']==thread and msg['params']['turn']['id']==turn)
   t=ev['params']['turn']
   return t['status'],(t.get('error')or{}).get('message','')[:200]
  first,err=do_turn();n=fx.handshakes;before=sum(r[0]=='POST' for r in fx.req);fx.behavior='success'
  second,err2=do_turn()
  stats=dict(case=initial,stock=stock,first=first,second=second,post_before=before,ws_before=n,ws_after=fx.handshakes,post_count=len([a for a in fx.req if a[0]=='POST']),single_thread=True,explained='WSS-only' in err,server_errors=fx.err[:1])
  stats['passed']=first=='failed'and second=='completed' and n>0 and fx.handshakes>n and stats['post_count']==0
  if stock:stats['passed']=first=='failed' and second=='failed' and n>0 and fx.handshakes==n and stats['post_count']>before>=1
  print(json.dumps(stats),flush=True)
  if not stats['passed']:print('fixture details',repr(err),repr(err2),events[-7:])
  third,extra=do_turn()
  assert third=="completed"
  time.sleep(11.5)
  return stats
 except Exception as ex:
  print('offline test failure',repr(ex)[:175],events[-14:],temp.name,fx.req[:4],fx.err[:2]);raise
 finally:
  fx.close()
  try:main.stdin.close()
  except OSError:pass
  try:main.wait(timeout=8)
  except subprocess.TimeoutExpired:
   # Only the ephemeral server this script started, with its own empty HOME.
   main.terminate();main.wait(timeout=8)
  log.close()
if __name__=='__main__':
 stock='--stock' in sys.argv[2:]
 scenarios=[a for a in sys.argv[2:] if a!='--stock'] or (['426','disconnect','oversize'] if stock else ['426','disconnect','oversize','tls_eof'])
 tests=[check_same(pathlib.Path(sys.argv[1]),b,stock)for b in scenarios]
 (P/('stock-app-tests.json' if stock else 'test-observed.json')).write_text(json.dumps(tests,indent=2))
 if not all(t['passed']for t in tests):raise SystemExit(1)
