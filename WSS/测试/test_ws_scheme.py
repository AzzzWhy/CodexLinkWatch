"""Ensure the strict binary rejects a non-TLS model WebSocket before connecting."""
from pathlib import Path
from types import SimpleNamespace
import argparse, os, socket, subprocess, tempfile, threading

def run(exe, root):
    os.environ['WSSBUILD'] = str(root)
    from local_wss_tests import opts, certificate
    certificate()
    with socket.socket(socket.AF_INET, socket.SOCK_STREAM) as listener:
        listener.bind(('127.0.0.1', 0))
        listener.listen()
        listener.settimeout(.15)
        received = []
        stop = threading.Event()

        def observe():
            while not stop.is_set():
                try:
                    conn, _ = listener.accept()
                    conn.close()
                    received.append(1)
                except socket.timeout:
                    pass
        worker = threading.Thread(target=observe, daemon=True)
        home = root/'test-home'
        env = opts(home, SimpleNamespace(port=listener.getsockname()[1]), True)
        cfg = home/'config.toml'
        body = cfg.read_text(encoding='utf8').replace('https://127.0.0.1:', 'http://127.0.0.1:')
        cfg.write_text(body, encoding='utf8')
        worker.start()
        try:
            outcome = subprocess.run([exe, 'exec', '--skip-git-repo-check', '--ephemeral', '--json',
                                      'Offline transport check. No tools.'],
                                     cwd=home, env=env, timeout=35, capture_output=True,
                                     creationflags=0x08000000)
        finally:
            stop.set()
            worker.join(timeout=2)
        result = outcome.stdout + outcome.stderr
        message = b'insecure model WebSocket URL rejected'
        if outcome.returncode == 0 or received or message not in result:
            raise RuntimeError(f'rejection evidence missing: rc={outcome.returncode}, '
                               f'connections={len(received)}, explicit={message in result}')
        print('Cleartext model socket rejected before any TCP connection.')

if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('exe', type=Path)
    args = parser.parse_args()
    with tempfile.TemporaryDirectory(prefix='lw-scheme-', ignore_cleanup_errors=True) as temp:
        run(args.exe.resolve(strict=True), Path(temp))
