from pathlib import Path
import os,sys,json,subprocess,hashlib,time,concurrent.futures
B=Path(os.environ['WSSBUILD']);exe=Path(sys.argv[1]).resolve();stock=Path(os.environ['WSSCOD'])
root=Path(os.environ['WSSSRC'])
assert exe.name=='codex.exe' and exe.is_file() and exe.resolve()!=stock.resolve()
def invoke(name,*args):
 r=subprocess.run([sys.executable,'-X','utf8',str(B/(name+'.py'))]+[str(s)for s in args],cwd=B,capture_output=True,timeout=230,encoding='utf8',errors='replace')
 if r.returncode:raise RuntimeError(r.stdout[-550:]+r.stderr[-380:])
 return r.stdout
def load(f):return json.loads((B/(f+'.json')).read_text())
def sha(f):
 with f.open('rb')as io:return hashlib.file_digest(io,'sha256').hexdigest()
def check():
 successes={}
 for cmd in [('local_wss_tests',stock,'--stock','426','oversize','not_supported'),('appserver_tests',stock,'--stock'),('local_wss_tests',exe),('appserver_tests',exe),('migration_test',stock,exe)]:
  s=invoke(*cmd)
  print(cmd[0], 'stock'if '--stock' in cmd else 'strict',len(s.splitlines()),'ok',flush=True)
 def verify(data):return all(i['passed'] for i in data)
 allresults={'stockLoopback':load('stock-tests'),'stockSameThread':load('stock-app-tests'),'wssOnlyLoopback':load('strict-tests'),'wssOnlySameThread':load('app-tests')}
 for key,r in allresults.items():assert verify(r),key
 migration=load('migration-test');assert migration['passed']
 digest=sha(exe)
 output=dict(engineSha256=digest,officialSha256=sha(stock),version='0.177.4',scope='local TLS fixtures only, no live account, no paid turns',ok=True,tests=allresults,threadResumeAndCompaction=migration)
 (root/'测试结果.json').write_text(json.dumps(output,indent=2)+'\n',encoding='utf8')
 print('success',sum(map(len,allresults.values()))+1,digest[:15])
check()
