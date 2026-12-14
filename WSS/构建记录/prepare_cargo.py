import pathlib,os,re,json,tomllib
P=pathlib.Path(os.environ['WSSBUILD'])
root=P/'source/codex-rs'
data=json.loads((P/'deps.json').read_text())
manifest=(P/'workspace.toml').read_text()
assert tomllib.loads(manifest)['workspace']['package']['version']=='0.177.4'
actual=(root/'Cargo.toml').read_text()
if 'git = "https://github.com/' in actual:assert actual==manifest
def repl(m):
 crate,part,url,rev=m.groups();src='git+'+url+'?rev='+rev+'#'+rev
 loc=data[src][crate]
 relative='../../'+loc
 assert (root/relative/'Cargo.toml').is_file()
 return crate+part+'path = "'+relative+'"'
mod,cnt=re.subn(r'(?m)^([\w-]+)(\s*=\s*\{\s*)git\s*=\s*"([^"]+)",\s*rev\s*=\s*"([0-9a-f]{40})"',repl,manifest)
print('replaced',cnt, [s[:35]for s in mod.splitlines() if 'git = "' in s])
assert cnt>=10
(root/'Cargo.toml').write_text('# Modified by CodexLinkWatch for the pinned local build.\n'+mod,newline='\n')
lock=(P/'Cargo.lock').read_text()
lock=re.sub('(?m)^source = "git\\+[^"]+"\\n','',lock)
lock=re.sub(r' \(git\+[^)]+\)(?=")','',lock)
(root/'Cargo.lock').write_text(lock,newline='\n')
print('git locked', [a[:84]for a in lock.splitlines() if 'git+https' in a][:5])
print('vendor refs',[(k.split('/')[-1].split('?')[0],list(v))for k,v in data.items() if not v])
