import pathlib,os,json,re,tomllib
P=pathlib.Path(os.environ['WSSBUILD']);R=P/'source/codex-rs'
data=json.loads((P/'deps.json').read_text())
for f in [*R.rglob('Cargo.toml'),P/'vendor/tokio-tungstenite/Cargo.toml']:
 s=f.read_text('utf8');before=s
 def fix(m):
  name=m.group(1);url=m.group(2);rev=m.group(3);src='git+'+url+'?rev='+rev+'#'+rev
  loc=data[src][name]
  return name+' = { path = "'+os.path.relpath(P/loc,f.parent).replace('\\','/')+'"'
 s=re.sub(r'(?m)^([\w-]+)\s*=\s*\{\s*git\s*=\s*"([^"]+)",\s*rev\s*=\s*"([0-9a-f]{40})"',fix,s)
 if f.parent.name=='tokio-tungstenite':
  s=s.replace('git = "https://github.com/openai-oss-forks/tungstenite-rs"\nrev = "e19950ef7828cb311e6d51a6bedcebf0192e055c"','path = "../tungstenite-rs"')
 if 'git = "https:' in s:print('remaining',f.name,[x[:50] for x in s.splitlines() if 'git = "https:' in x][:2])
 if s!=before:f.write_text('# Modified by CodexLinkWatch for pinned local git dependencies.\n'+s,'utf8',newline='\n');print('local git',f.relative_to(P))
p=R/'Cargo.lock'
s=p.read_text()
meta=tomllib.loads(s)['package']
n=0
for f in R.rglob('Cargo.toml'):
 try:a=tomllib.loads(f.read_text('utf8')).get('package',{})
 except:continue
 if a.get('version')!={'workspace':True}:continue
 name=a['name'];old='name = "'+name+'"\nversion = "0.0.0"'
 if old in s:s=s.replace(old,old.replace('0.0.0','0.177.4'));n+=1
 s=s.replace('"'+name+' 0.0.0"','"'+name+' 0.177.4"')
print('release stamp',n)
p.write_text('# Modified by CodexLinkWatch for the tagged release and offline build.\n'+s,encoding='utf8',newline='\n')
