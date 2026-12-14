"""Offline checks for the extracted Windows panel, plugin, and test fixtures.

Usage: python -X utf8 WSS/测试/test_monitor.py [--ledger-exe NEW_PATH]
No quit, real desktop activation, cloud request or user-profile query.
"""
from pathlib import Path
import argparse, json, os, sqlite3, subprocess, tempfile, time

here = Path(__file__).resolve().parent
root = here.parents[1]
csc = Path(os.environ['WINDIR'])/'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
sources = sorted((root/'源码').glob('*.cs'))

def check(condition, reason):
    if not condition:
        raise RuntimeError(reason)

def build(name, dest):
    check(not dest.exists(), 'Choose an unused output path')
    subprocess.run([csc, '/nologo','/utf8output','/codepage:65001','/optimize+','/platform:x64',
                    '/target:exe','/main:'+name, '/out:'+str(dest),
                    '/r:System.Windows.Forms.dll','/r:System.Web.Extensions.dll',
                    '/r:System.Management.dll','/r:System.Drawing.dll',
                    '/r:System.Core.dll','/r:System.dll', *sources, here/(name+'.cs')],
                   check=True, timeout=60)

def fixture(tmp):
    (tmp/'synthetic-log.fixture').touch()
    db=sqlite3.connect(tmp/'logs_2.sqlite')
    try:
        db.execute('create table logs (id integer primary key, ts integer, thread_id text, target text, feedback_log_body text)')
        thread='12345678-1234-1234-1234-12345690abcd'
        amount='transport="responses_http" pre_compression_bytes=1000 post_compression_bytes=123 NOT_FOR_LOGS'
        entries=[
            ('unrelated','NOT_FOR_LOGS'),
            ('codex_core::client','WSS-only: http_status_code=426'),
            ('codex_core::client','falling back to HTTP'),
            ('codex_http_client::request',amount),
            ('codex_http_client::request',amount),
            ('codex_core::client','WSS-only: websocket_message_too_large'),
            ('feedback_tags','transport="responses_websocket" endpoint="/responses"'),
            ('feedback_tags','transport="responses_websocket" auth_connection_reused="true"')]
        db.executemany('insert into logs(ts,thread_id,target,feedback_log_body) values(?,?,?,?)',
                       [(int(time.time()),thread,t,b) for t,b in entries])
        db.commit()
    finally:
        db.close()

def plugin(tmp, env):
    panel = root/'CodexLinkWatch.exe'
    sidecar = root/'catalog/plugins/codex-link-watch/CodexLinkWatch.exe'
    check(panel.read_bytes()==sidecar.read_bytes(), 'panel and plugin differ')
    params=[('initialize',{'protocolVersion':'2025-06-18','capabilities':{},'clientInfo':{'name':'test','version':'1'}}),
            ('tools/list',{}),('ping',{}),('tools/call',{'name':'linkwatch_status','arguments':{}}),
            ('invalid_method',{})]
    requests = ''.join(json.dumps(dict(jsonrpc='2.0',method=m,id=i+1,params=p))+'\n' for i,(m,p) in enumerate(params))
    result = subprocess.run([sidecar,'--mcp'],cwd=tmp,input=requests,
                            env=env,capture_output=True,encoding='utf-8',timeout=20,check=True)
    responses = [json.loads(x) for x in result.stdout.splitlines() if x]
    check([r['id'] for r in responses]==[1,2,3,4,5], 'JSON-RPC reply IDs')
    check(responses[0]['result']['serverInfo']['version']=='1.2.0', 'plugin version')
    tools = responses[1]['result']['tools']
    check(len(tools)==1 and tools[0]['name']=='linkwatch_status' and tools[0]['annotations']['readOnlyHint'], 'tools/list')
    check(responses[2]['result']=={} and responses[4]['error']['code']==-32601, 'ping and invalid method')
    check(responses[3]['result']['content'][0]['type']=='text', 'status type')
    print('MCP initialize/list/ping/status/unknown method OK')

if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--ledger-exe',type=Path)
    args = parser.parse_args()
    with tempfile.TemporaryDirectory(prefix='LinkWatch-test-') as name:
        tmp = Path(name)
        env = {k:v for k,v in os.environ.items() if not k.upper().startswith(('CODEX','OPENAI','CHATGPT','GH_','GITHUB_'))}
        env.update(CODEX_HOME=name, LINKWATCH_TEST='1')
        fixture(tmp)
        test = tmp/'MonitorChecks.exe'
        build('MonitorChecks',test)
        subprocess.run([test],cwd=tmp,env=env,check=True,timeout=30)
        plugin(tmp,env)
    if args.ledger_exe:
        build('CheckLedger',args.ledger_exe.resolve())
