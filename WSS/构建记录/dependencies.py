from prepare import get,P
import pathlib,os,concurrent.futures,tomllib,collections,json,tarfile,shutil
d=tomllib.loads((P/'Cargo.lock').read_text())['package']
git=collections.defaultdict(list)
for m in d:
 s=m.get('source','')
 if s.startswith('git+'):git[s].append((m['name'],m['version']))
def vendor(source):
 repo,rev=source.split('github.com/',1)[1].split('?rev=')
 repo=repo.removesuffix('.git')
 rev,real=rev.split('#')
 assert rev==real and len(rev)==40
 name=repo.split('/')[-1]
 root=P/'vendor'/name
 if not (root/'_archive.json').exists():
  tg=get('https://codeload.github.com/'+repo+'/tar.gz/'+rev,name+'.tar.gz',55000000)
  import hashlib
  pins=json.loads((P/'pinned-git-sources.json').read_text('utf-8-sig'))
  if not any(p['origin']==repo and p['commit']==rev and p['sha256']==hashlib.sha256(tg.read_bytes()).hexdigest() for p in pins):
   raise ValueError('Git archive did not match pinned-git-sources.json: '+name)
  root.mkdir(parents=True,exist_ok=True)
  with tarfile.open(tg,'r:gz') as t:
   for m in t:
    if not m.isfile():continue
    rel=m.name.split('/',1)[-1]
    if not rel or rel.startswith('/') or '..' in rel.split('/') or ':' in rel:continue
    dst=root/rel
    if not dst.resolve().is_relative_to(root.resolve()):raise ValueError('invalid path')
    if len(str(dst))>236:dst=pathlib.Path('\\\\?\\'+str(dst))
    dst.parent.mkdir(parents=True,exist_ok=True)
    with t.extractfile(m) as inp,dst.open('wb')as out:shutil.copyfileobj(inp,out)
  import hashlib
  (root/'_archive.json').write_text(json.dumps(dict(origin=repo,commit=real,sha256=hashlib.sha256(tg.read_bytes()).hexdigest())))
 entries={}
 for f in root.rglob("Cargo.toml"):
  try:pkg=tomllib.loads(f.read_text(encoding='utf8')).get("package",{})
  except Exception:continue
  if pkg.get("name") in [q[0]for q in git[source]]:entries[pkg['name']]=f.parent.relative_to(P).as_posix()
 print(name,entries,flush=True)
 return (source,entries)
if __name__=='__main__':
 collection={}
 with concurrent.futures.ThreadPoolExecutor(max_workers=4) as ex:
  jobs=[ex.submit(vendor,x)for x in git]
  for f in concurrent.futures.as_completed(jobs):
   try:k,v=f.result();collection[k]=v
   except Exception as e:print('fail',repr(e)[:175],flush=True)
 (P/'deps.json').write_text(json.dumps(collection,indent=1))
 if len(collection)<len(git):raise ValueError('not all sources')
