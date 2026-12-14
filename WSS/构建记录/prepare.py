import pathlib,os,sys,urllib.request,shutil,subprocess,tarfile,re,hashlib,time,concurrent.futures
P=pathlib.Path(os.environ['WSSBUILD']);os.chdir(P)
def get(u,name,size=125000000):
 p=P/name
 if not p.exists():
  for i in range(3):
   try:
    req=urllib.request.Request(u,headers={'User-Agent':'CodexLinkWatch-LocalBuild/1.0.2'})
    with urllib.request.urlopen(req,timeout=80)as r,p.with_suffix('.partial').open('wb')as fp:
     while data:=r.read(524288):
      fp.write(data)
      if fp.tell()>size:raise ValueError('size limit')
    p.with_suffix('.partial').replace(p);break
   except Exception as e:
    print('retry',name,repr(e)[:165],flush=True);time.sleep(2+i)
 if not p.exists():raise ValueError('missing '+name)
 print(p.name,p.stat().st_size,flush=True)
 return p
def rust():
 url='https://static.rust-lang.org/rustup/dist/x86_64-pc-windows-msvc/rustup-init.exe'
 sha=get(url+'.sha256','bootstrap.sha256',1000).read_text().split()[0]
 boot=get(url,'rustup-init.exe',64000000)
 if hashlib.sha256(boot.read_bytes()).hexdigest()!=sha:raise ValueError('rustup checksum mismatch')
 tool=pathlib.Path(os.environ['RUSTUP_HOME'])/'toolchains'/os.environ['RUSTUP_TOOLCHAIN']/'bin/rustc.exe'
 if not tool.exists():
  with open('rustup-init.log','w',encoding='utf8')as f:
   ret=subprocess.run([str(boot),'-y','--no-modify-path','--profile','minimal','--default-host','x86_64-pc-windows-msvc','--default-toolchain',os.environ['RUSTUP_TOOLCHAIN']],stdout=f,stderr=subprocess.STDOUT)
  print('rustup',ret.returncode)
  if ret.returncode:raise RuntimeError('Rust installation failed, see the local rustup-init.log')
 print(subprocess.check_output([str(tool),'--version']).decode())
def source():
 tg=get('https://codeload.github.com/openai/codex/tar.gz/refs/tags/rust-v0.177.4','openai-codex-0.177.4.tar.gz')
 if hashlib.sha256(tg.read_bytes()).hexdigest()!='d1e67f0f56911a1760bb3364e0e9b290cde570f2381974200a58d15c41656549':
  raise ValueError('unexpected source archive')
 dst=P/'source';dst.mkdir(exist_ok=True)
 if not (dst/'codex-rs/core/src/client.rs').is_file():
  count=0;links=0
  with tarfile.open(tg,'r:gz')as t:
   for member in t:
    if not member.isfile():continue
    name=member.name.split('/',1)[-1]
    if not name or name.startswith('/') or '..' in name.split('/') or ':' in name:continue
    path=dst/name
    if not path.resolve().is_relative_to(dst.resolve()):raise ValueError('invalid path')
    if len(str(path))>236:path=pathlib.Path('\\\\?\\'+str(path))
    path.parent.mkdir(parents=True,exist_ok=True)
    with t.extractfile(member)as inf,path.open('wb')as f:shutil.copyfileobj(inf,f)
    count+=1
  print('files',count)
 for name,part in [('client.rs','core/src/client.rs'),('Cargo.lock','Cargo.lock'),('retry.rs','core/src/responses_retry.rs')]:
  assert (P/name).read_bytes()==(dst/'codex-rs'/part).read_bytes(),name
 print('source matched',hashlib.sha256(tg.read_bytes()).hexdigest())
if __name__=='__main__':
 with concurrent.futures.ThreadPoolExecutor(max_workers=2)as ex:
  results=[ex.submit(f)for f in [source,rust]]
  for f in results:f.result()
