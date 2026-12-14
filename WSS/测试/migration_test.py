"""Check that the WSS build can reopen the exact saved thread from the unmodified client."""
from local_wss_tests import *
import queue
class Rpc:
 def __init__(self,exe,folder,fx):
  self.folder=folder
  self.q=queue.Queue();self.i=0;self.events=[]
  env=opts(folder,fx,True)
  self.log=(folder/('server-'+uuid.uuid4().hex[:5]+'.log')).open('wb')
  self.proc=subprocess.Popen([str(exe.resolve()),'-c','features.code_mode_host=true','app-server'],cwd=folder,env=env,stdin=subprocess.PIPE,stdout=subprocess.PIPE,stderr=self.log,creationflags=0x08000000)
  threading.Thread(target=self.reader,daemon=True).start()
  self.rpc('initialize',{'clientInfo':{'name':'linkwatch_fixture','version':'1.1.0'},'capabilities':{'experimentalApi':True}})
  self.send(dict(method='initialized',params={}))
 def reader(self):
  for l in self.proc.stdout:
   try:self.q.put(json.loads(l))
   except ValueError:continue
  self.q.put(None)
 def send(self,data):
  self.proc.stdin.write(json.dumps(data).encode()+b'\n');self.proc.stdin.flush()
 def stop(self):
  self.proc.stdin.close()
  try:self.proc.wait(timeout=12)
  except subprocess.TimeoutExpired:
   self.proc.terminate();self.proc.wait(timeout=10)
  self.log.close()
 def wait(self,match,timeout=45):
  end=time.monotonic()+timeout
  while time.monotonic()<end:
   try:v=self.q.get(timeout=max(.2,end-time.monotonic()))
   except queue.Empty:break
   if v is None:raise RuntimeError('test server ended')
   if 'method'in v:self.events.append(v['method'])
   if 'method'in v and 'id'in v:self.send(dict(id=v['id'],error=dict(code=-32601,message='No client tools in fixture')))
   if match(v):return v
  raise RuntimeError('RPC timeout '+str(self.events[-9:]))
 def rpc(self,op,p):
  self.i+=1;self.send({'id':self.i,'method':op,'params':p})
  r=self.wait(lambda x:x.get('id')==self.i and 'method'not in x)
  if 'error'in r:raise RuntimeError('fixture: '+op+' '+str(r['error'])[:180])
  return r['result']
 def open(self,thread=None):
  p=dict(model='gpt-5',modelProvider='loopback',cwd=str(self.folder),approvalPolicy='never',sandbox='read-only')
  if thread:p.update(threadId=thread)
  return self.rpc('thread/resume' if thread else 'thread/start',p)['thread']
 def turn(self,thread,text='Reply LOCAL_WSS_OK without tools.'):
  tid=self.rpc('turn/start',{'threadId':thread,'input':[dict(type='text',text=text,text_elements=[])]})['turn']['id']
  ev=self.wait(lambda m:m.get('method')=='turn/completed' and m['params']['threadId']==thread and m['params']['turn']['id']==tid)
  return ev['params']['turn']['status']
 def compact(self,thread):
  self.rpc('thread/compact/start',dict(threadId=thread))
  ev=self.wait(lambda m:m.get('method')=='turn/completed' and m['params']['threadId']==thread,timeout=28)
  return ev['params']['turn']['status']
def migration(stock,custom):
 fx=Fixture('success');home=T/('resume-'+uuid.uuid4().hex[:10]);old=None;new=None
 def posts():return sum(r[0]=='POST' for r in fx.req)
 try:
  old=Rpc(stock,home,fx)
  t=old.open()['id']
  assert old.turn(t)=='completed'
  old.stop();old=None
  fx.behavior='426'
  old=Rpc(stock,home,fx)
  orig=old.open(t)
  assert orig['id']==t and len(orig.get('turns',[]))>0
  assert old.turn(t)=='failed'
  old.stop();old=None
  initial=posts();assert initial>0
  fx.behavior='success';frame0=len(fx.frames)
  new=Rpc(custom,home,fx)
  current=new.open(t)
  assert current['id']==t
  history=len(current.get('turns',[]))
  assert history>=1
  reply=new.turn(t)
  assert reply=='completed'
  before=len(fx.frames)
  c=new.compact(t)
  compact_frames=len(fx.frames)-before
  last=new.turn(t)
  result=dict(originalSaved=True,originalFallbackPostCount=initial,sameThread=True,restoredTurns=history,reply=reply,compact=c,compactFrames=compact_frames,afterCompact=last,strictPostCount=posts()-initial,strictFrames=len(fx.frames)-frame0,fixtureErrors=fx.err[:1])
  result['passed']=result['strictPostCount']==0 and result['strictFrames']>=2 and last=='completed' and c=='completed' and compact_frames>0
  print(json.dumps(result))
  (P/'migration-test.json').write_text(json.dumps(result,indent=2))
  assert result['passed']
 except Exception:
  print('fixture',home.name,fx.req[-9:],fx.err[:3],len(fx.frames),flush=True)
  raise
 finally:
  if old:old.stop()
  if new:new.stop()
  fx.close()
if __name__=='__main__':migration(pathlib.Path(sys.argv[1]),pathlib.Path(sys.argv[2]))
