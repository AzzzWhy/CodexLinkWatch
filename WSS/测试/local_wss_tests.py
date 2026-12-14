"""Isolated local TLS fixture. Uses stdlib plus Git for Windows OpenSSL. Never reads Codex auth."""
import pathlib,os,sys,time,subprocess,hashlib,base64,ssl,socket,threading,struct,json,traceback,uuid
P=pathlib.Path(os.environ['WSSBUILD']); T=P/'fixture';T.mkdir(exist_ok=True)
SSL=pathlib.Path('C:/Program Files/Git/mingw64/bin/openssl.exe')
if not SSL.is_file():SSL=pathlib.Path('C:/Program Files/Git/usr/bin/openssl.exe')
def certificate():
 if (T/'test.pem').exists() and (T/'test.key').exists():return
 conf='[req]\ndistinguished_name=dn\nprompt=no\n[dn]\nCN=Loopback Test CA\n'
 (T/'test.cnf').write_text(conf)
 def run(*argv):
  proc=subprocess.run([str(SSL),*argv],env={**os.environ,'OPENSSL_CONF':str(T/'test.cnf')},cwd=T,timeout=15,capture_output=True)
  if proc.returncode:raise ValueError(proc.stderr.decode(errors='replace')[-300:])
 run('req','-x509','-newkey','rsa:2048','-nodes','-days','3','-keyout','ca.key','-out','ca.pem','-subj','/CN=LinkWatch fixture CA','-addext','basicConstraints=critical,CA:TRUE','-addext','keyUsage=critical,keyCertSign,cRLSign')
 run('req','-new','-newkey','rsa:2048','-nodes','-keyout','test.key','-out','test.csr','-subj','/CN=localhost')
 (T/'ext.cnf').write_text('basicConstraints=critical,CA:FALSE\nsubjectAltName=DNS:localhost,IP:127.0.0.1\nkeyUsage=critical,digitalSignature,keyEncipherment\nextendedKeyUsage=serverAuth\n')
 run('x509','-req','-in','test.csr','-CA','ca.pem','-CAkey','ca.key','-CAcreateserial','-days','3','-out','test.pem','-extfile','ext.cnf')
def recv(sock,n):
 b=bytearray()
 while len(b)<n:
  s=sock.recv(n-len(b))
  if not s:raise EOFError()
  b+=s
 return bytes(b)
def frame(sock,payload,opcode=1):
 if isinstance(payload,dict):payload=json.dumps(payload).encode()
 n=len(payload)
 hdr=bytes([128|opcode])+(bytes([n])if n<126 else b'\x7e'+struct.pack('!H',n)if n<65536 else b'\x7f'+struct.pack('!Q',n))
 sock.sendall(hdr+payload)
def client_frame(sock):
 message=bytearray()
 while True:
  a,b=recv(sock,2);size=b&127
  if size==126:size=struct.unpack('!H',recv(sock,2))[0]
  elif size==127:size=struct.unpack('!Q',recv(sock,8))[0]
  if size>8000000:raise ValueError('unexpected size')
  key=recv(sock,4) if b&128 else None
  data=recv(sock,size)
  if key:data=bytes(v^key[i%4]for i,v in enumerate(data))
  if a&15==8:raise EOFError()
  if a&15==9:frame(sock,data,10);continue
  if a&15==10:continue
  message.extend(data)
  if a&128:return json.loads(message)
class Fixture:
 def __init__(self,behavior):
  certificate();self.behavior=behavior;self.req=[];self.frames=[];self.err=[];self.handshakes=0
  self.ssl=ssl.SSLContext(ssl.PROTOCOL_TLS_SERVER);self.ssl.load_cert_chain(T/'test.pem',T/'test.key')
  self.sock=socket.socket(socket.AF_INET,socket.SOCK_STREAM);self.sock.bind(('127.0.0.1',0));self.port=self.sock.getsockname()[1]
  self.sock.listen(16);self.sock.settimeout(0.5);self.closed=False
  threading.Thread(target=self.server,daemon=True).start()
 def server(self):
  while not self.closed:
   try:sock,addr=self.sock.accept()
   except TimeoutError:continue
   except OSError:break
   threading.Thread(target=self.handle,args=(sock,),daemon=True).start()
 def handle(self,sock):
  try:
   sock.settimeout(12)
   if self.behavior=='tls_eof':
    self.handshakes+=1;sock.close();return
   with self.ssl.wrap_socket(sock,server_side=True) as conn:
    content=b''
    while b'\r\n\r\n' not in content:
     part=conn.recv(2048)
     if not part:return
     content+=part
     if len(content)>65536:raise ValueError('headers too large')
    lines=content.split(b'\r\n\r\n',1)[0].decode('latin1').split('\r\n')
    method,path,_=lines[0].split(' ');path=path.split('?',1)[0]
    hdr={k.strip().lower():v.strip()for k,v in (l.split(':',1)for l in lines[1:] if ':' in l)}
    upgrade=hdr.get('upgrade','').lower()=='websocket'
    self.req.append([method,path,upgrade])
    if not upgrade:
     conn.sendall(b'HTTP/1.1 409 Unexpected POST\r\nContent-Length: 0\r\nConnection: close\r\n\r\n');return
    self.handshakes+=1
    if self.behavior=='426':
     conn.sendall(b'HTTP/1.1 426 Upgrade Required\r\nContent-Length: 0\r\nConnection: close\r\n\r\n');return
    digest=hashlib.sha1((hdr['sec-websocket-key']+'258EAFA5-E914-47DA-95CA-C5AB0DC85B11').encode()).digest()
    extra=b'x-codex-websocket-max-message-bytes: 24\r\n' if self.behavior=='oversize' else b''
    conn.sendall(b'HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: '+base64.b64encode(digest)+b'\r\n'+extra+b'\r\n')
    if self.behavior=='disconnect':return
    while True:
     q=client_frame(conn);warm=q.get('generate',True)==False
     self.frames.append((q.get('type'),warm))
     if self.behavior=='server_fallback':
      frame(conn,dict(type='error',status=400,error=dict(type='invalid_request_error',code='websocket_connection_limit_reached',message='local fixture requests HTTP fallback')));return
     uid='res_'+uuid.uuid4().hex[:14]
     frame(conn,dict(type='response.created',response=dict(id=uid,status='in_progress',output=[])))
     msg=dict(id='msg_'+uid,type='message',role='assistant',status='completed',content=[dict(type='output_text',text='LOCAL_WSS_OK',annotations=[])])
     if not warm:
      frame(conn,dict(type='response.output_item.added',output_index=0,item=dict(msg,content=[],status='in_progress')))
      frame(conn,dict(type='response.output_text.delta',item_id=msg['id'],output_index=0,content_index=0,delta='LOCAL_WSS_OK'))
      frame(conn,dict(type='response.output_item.done',output_index=0,item=msg))
     frame(conn,dict(type='response.completed',response=dict(id=uid,status='completed',output=[]if warm else [msg],usage=dict(input_tokens=10,output_tokens=2,total_tokens=12))))
  except (EOFError,BrokenPipeError,ConnectionResetError,ConnectionAbortedError,socket.timeout):pass
  except Exception as e:self.err.append(str(e)[:168])
  finally:
   try:sock.close()
   except:pass
 def close(self):
  self.closed=True;self.sock.close()
def opts(h,fixture,websockets):
 h.mkdir(parents=True,exist_ok=True)
 (h/'config.toml').write_text('''model_provider = "loopback"
model = "gpt-5"
approval_policy = "never"
sandbox_mode = "read-only"
check_for_update_on_startup = false
[analytics]
enabled = false
[feedback]
enabled = false
[model_providers.loopback]
name = "Offline TLS fixture"
base_url = "https://127.0.0.1:%d/v1"
wire_api = "responses"
requires_openai_auth = false
supports_websockets = %s
stream_max_retries = 1
request_max_retries = 0
websocket_connect_timeout_ms = 2500
stream_idle_timeout_ms = 5000
'''%(fixture.port,str(websockets).lower()),encoding='utf8')
 env={k:v for k,v in os.environ.items() if not k.upper().startswith(('CODEX','OPENAI','AZURE_OPENAI','CHATGPT','ANTHROPIC','OTEL_','GH_','GITHUB_','GOOGLE_','AWS_')) and 'PROXY' not in k.upper()}
 env.update(CODEX_HOME=str(h),CODEX_CA_CERTIFICATE=str(T/'ca.pem'),SSL_CERT_FILE=str(T/'ca.pem'),NO_PROXY='127.0.0.1,localhost',HTTP_PROXY='http://127.0.0.1:1',HTTPS_PROXY='http://127.0.0.1:1',ALL_PROXY='http://127.0.0.1:1',RUST_LOG='codex_core::client=warn,codex_api::endpoint::responses_websocket=warn')
 env.update(HOME=str(h),USERPROFILE=str(h),APPDATA=str(h/'Roaming'),LOCALAPPDATA=str(h/'Local'),TEMP=str(h),TMP=str(h),LINKWATCH_TEST='1')
 return env
def check(exe,name,expect_original=False):
 fx=Fixture(name)
 home=T/('home-'+uuid.uuid4().hex[:12])
 env=opts(home,fx,name!='not_supported')
 cmd=[str(exe),'exec','--color','never','--skip-git-repo-check','--ephemeral','--json','Reply with just LOCAL_WSS_OK. No tools.']
 try:
  proc=subprocess.run(cmd,env=env,cwd=home,capture_output=True,timeout=42,creationflags=0x08000000)
  output=proc.stdout.decode('utf8',errors='replace')+'\n'+proc.stderr.decode('utf8',errors='replace')
  (home/'test-output.txt').write_text(output,encoding='utf8')
  posts=sum(i[0]=='POST'and i[1].rstrip('/').endswith('/responses') for i in fx.req)
  passed=posts>0 if expect_original else (posts==0 and (proc.returncode==0 and 'LOCAL_WSS_OK' in output and any(not w for k,w in fx.frames) if name=='success'else proc.returncode!=0 and (fx.handshakes>0 or name=='not_supported' and 'WSS-only' in output)))
  result=dict(test=name,original=expect_original,rc=proc.returncode,ws_attempts=fx.handshakes,frames=len(fx.frames),https_posts=posts,passed=passed,explicit='WSS-only' in output,server_errors=fx.err[:1])
  print(json.dumps(result),flush=True)
  if not passed:print('details',home.name,repr(output[-410:]),flush=True)
  return result
 finally:fx.close()
if __name__=='__main__':
 exe=pathlib.Path(sys.argv[1]).resolve()
 original='--stock' in sys.argv
 scenarios=[x for x in sys.argv[2:]if x!='--stock'] or ['success','426','disconnect','tls_eof','not_supported','oversize']
 results=[check(exe,case,original)for case in scenarios]
 (P/('stock-tests.json'if original else 'strict-tests.json')).write_text(json.dumps(results,indent=2))
 if not all(r['passed']for r in results):raise SystemExit(1)
