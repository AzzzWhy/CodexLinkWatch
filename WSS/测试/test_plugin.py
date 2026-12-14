"""Run only the official CLI's local plugin registration in a throwaway profile."""
import tempfile, os, subprocess, tomllib
from pathlib import Path
import json, hashlib, argparse
parser=argparse.ArgumentParser(description=__doc__)
parser.add_argument("official_exe", type=Path)
cli=parser.parse_args().official_exe.resolve(strict=True)
root=Path(__file__).resolve().parents[2]
expected=json.loads((root/'WSS/runtime.json').read_text(encoding='utf-8-sig'))['officialSha256']
with cli.open('rb') as f:
 if hashlib.file_digest(f,'sha256').hexdigest().upper()!=expected:
  raise ValueError('official executable hash does not match this release')
if not __debug__:
 raise RuntimeError('Do not disable Python assertions')
catalog=root/'catalog'
assert catalog.is_dir()
assert (catalog/'plugins/codex-link-watch/CodexLinkWatch.exe').is_file()
with tempfile.TemporaryDirectory(prefix='lw-local-test-',ignore_cleanup_errors=True) as folder:
 t=Path(folder)
 for sub in ['home','state','local','roaming','tmp']:
  (t/sub).mkdir()
 env={k:v for k,v in os.environ.items() if k.upper() in ('SYSTEMROOT','WINDIR','COMSPEC','PATH','PATHEXT','PROGRAMFILES','PROGRAMFILES(X86)','PROGRAMW6432','SYSTEMDRIVE','NUMBER_OF_PROCESSORS','PROCESSOR_ARCHITECTURE','OS')}
 env.update(CODEX_HOME=str(t/'state'),HOME=str(t/'home'),USERPROFILE=str(t/'home'),
            LOCALAPPDATA=str(t/'local'), APPDATA=str(t/'roaming'),TEMP=str(t/'tmp'),TMP=str(t/'tmp'),
            HTTP_PROXY='http://127.0.0.1:1',HTTPS_PROXY='http://127.0.0.1:1',ALL_PROXY='http://127.0.0.1:1',
            NO_PROXY='127.0.0.1,localhost',LINKWATCH_TEST='1',GIT_TERMINAL_PROMPT='0',GCM_INTERACTIVE='never')
 cfg=t/'state/config.toml'
 def call(*args):
  p=subprocess.run([cli,'plugin',*args],cwd=t,env=env,capture_output=True,encoding='utf8',errors='replace',timeout=30,creationflags=0x08000000)
  print('plugin',' '.join(args[:-1]),'code',p.returncode,flush=True)
  if p.returncode:
   print('diagnostic',p.stderr[:520].replace(str(t),'temp').replace(str(root),'package'))
   raise RuntimeError('plugin subcommand failed')
  return tomllib.loads(cfg.read_text(encoding='utf-8-sig')) if cfg.exists() else {}
 name='codex-link-watch@linkwatch-local'
 cfg1=call('marketplace','add',str(catalog))
 assert 'linkwatch-local' in cfg1['marketplaces']
 cfg2=call('add',name)
 assert name in cfg2['plugins']
 value=cfg.read_text(encoding='utf8')
 print('installer header checks', '[marketplaces.linkwatch-local]' in value, '[plugins."codex-link-watch@linkwatch-local"]' in value, str(catalog) in value.replace('\\\\','\\'))
 assert '[marketplaces.linkwatch-local]' in value and '[plugins."codex-link-watch@linkwatch-local"]' in value
 assert str(catalog) in value.replace('\\\\','\\')
 cfg3=call('remove',name)
 assert name not in cfg3.get('plugins',{})
 cfg4=call('marketplace','remove','linkwatch-local')
 assert 'linkwatch-local' not in cfg4.get('marketplaces',{})
 print('isolated official plugin lifecycle OK')
