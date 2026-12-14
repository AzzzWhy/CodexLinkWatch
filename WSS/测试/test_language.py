"""Test the actual WinForms panel and MCP in an isolated, synthetic profile."""
import argparse
import json
import os
from pathlib import Path
import random
import re
import sqlite3
import subprocess
import tempfile
import time

here = Path(__file__).resolve().parent
root = here.parents[1]
sources = sorted((root / '源码').glob('*.cs'))

def messages():
    # Only user-facing recovery strings. Audit IDs are intentionally invariant.
    recovery=(root/'源码/Recovery.cs').read_text(encoding='utf-8-sig')
    phrases=set(re.findall(r'"([^"\n]*[\u4e00-\u9fff][^"\n]*)"',recovery))
    phrases.discard('。空闲后再点重开。')
    phrases.update(['有任务运行中 · 12345678。空闲后再点重开。',
                    '会话状态尚未确认 · 12345678。空闲后再点重开。',
                    '活动会话过多，暂不重开。空闲后再点重开。',
                    '无法确认会话状态。空闲后再点重开。',
                    '部分任务记录无法核实。空闲后再点重开。',
                    '状态不完整，不执行重开。空闲后再点重开。'])
    return sorted(phrases)

def seed(folder):
    (folder/'language-test.fixture').touch()
    (folder/'messages.txt').write_text('\n'.join(messages()),encoding='utf8')
    now=int(time.time())
    db=sqlite3.connect(folder/'logs_2.sqlite')
    try:
        db.execute('create table logs (id integer primary key, ts integer, thread_id text, target text, feedback_log_body text)')
        db.execute('insert into logs(ts,thread_id,target,feedback_log_body) values(?,?,?,?)',
                   (now-5,'12345678-1234-1234-1234-12345690abcd','feedback_tags',
                    'transport="responses_websocket" auth_connection_reused="true"'))
        db.commit()
    finally:
        db.close()
    wire=folder/'link-watch/wire'
    wire.mkdir(parents=True)
    stamp=(now-772)*1000
    rows=['unix_ms,rx_frame_bytes_total,tx_frame_bytes_total',f'{stamp},0,0']
    rand=random.Random(20261214)
    rx,tx=7052010,2089812
    rows.append(f'{stamp+52000},{rx},{tx}')
    for n in range(60):
        peak=rand.choice((0,0,.06,.1,.2,.26,.45,.5,.82,1.0))
        rx+=int(rand.randint(10000,1035800)*peak)
        tx+=int(rand.randint(20000,534000)*peak)
        rows.append(f'{(now-593+n*10)*1000},{rx},{tx}')
    (wire/f'{stamp}-123.csv').write_text('\n'.join(rows)+'\n',encoding='ascii')

def mcp(folder,env):
    exe=root/'catalog/plugins/codex-link-watch/CodexLinkWatch.exe'
    for code,phrase in [('zh-CN','读取本机'),('en','Read the latest')]:
        (folder/'link-watch/language.txt').write_text(code,encoding='ascii')
        request=json.dumps(dict(jsonrpc='2.0',id=1,method='tools/list',params={}))+'\n'
        run=subprocess.run([exe,'--mcp'],cwd=folder,env=env,input=request,capture_output=True,
                           encoding='utf8',creationflags=0x08000000,timeout=15,check=True)
        if phrase not in json.loads(run.stdout)['result']['tools'][0]['description']:
            raise RuntimeError('MCP description language mismatch')
    print('MCP descriptions in both languages OK')

if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--screenshots',type=Path,help='Optional new directory for synthetic screenshots')
    args=parser.parse_args()
    with tempfile.TemporaryDirectory(prefix='lw-language-') as name:
        t=Path(name)
        seed(t)
        dest=t/'LanguageChecks.exe'
        csc=Path(os.environ['WINDIR'])/'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
        subprocess.run([csc,'/nologo','/utf8output','/platform:x64','/codepage:65001',
                        '/main:LinkWatch.MeterForm','/target:exe','/out:'+str(dest),
                        '/r:System.Windows.Forms.dll','/r:System.Web.Extensions.dll',
                        '/r:System.Management.dll','/r:System.Drawing.dll','/r:System.Core.dll',
                        '/r:System.dll',*sources,here/'LanguageChecks.cs'],timeout=45,check=True)
        env={k:v for k,v in os.environ.items() if not k.upper().startswith(('CODEX','OPENAI','CHATGPT','GH_','GITHUB_'))}
        env.update(CODEX_HOME=name,LINKWATCH_TEST='1')
        argv=[dest]
        if args.screenshots:
            args.screenshots.mkdir(parents=True,exist_ok=False)
            argv.append(args.screenshots.resolve())
        child=subprocess.run(argv,env=env,cwd=t,timeout=45,capture_output=True,creationflags=0x08000000)
        print(child.stdout.decode('utf8','replace').strip())
        if child.returncode:
            print(child.stderr.decode('utf8','replace')[:400])
            raise SystemExit(1)
        mcp(t,env)
