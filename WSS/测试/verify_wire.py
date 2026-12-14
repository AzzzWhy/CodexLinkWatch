"""Compare LinkWatch's WSS frame CSV to independent TLS loopback measurements.

Run: python verify_wire.py path/to/codex.exe
The optional --expect-unmetered flag is a negative control for a pre-meter build.
Requires the adjacent local_wss_tests.py and Git for Windows OpenSSL.
"""
import argparse
import base64
import csv
import hashlib
import importlib.util
import json
import os
from pathlib import Path
import socket
import struct
import subprocess
import sys
import tempfile
import time
import zlib

sys.dont_write_bytecode = True


def require(condition, detail):
    if not condition:
        raise ValueError(detail)


def load_fixture(root):
    # Keep even the disposable CA and server keys inside this run's temporary directory.
    path = Path(__file__).resolve().with_name("local_wss_tests.py")
    spec = importlib.util.spec_from_file_location("local_wss_tests", path)
    local = importlib.util.module_from_spec(spec)
    os.environ["WSSBUILD"] = str(root)
    spec.loader.exec_module(local)
    return local


def encode_frame(data, opcode, *, compressed=False, final=True):
    n = len(data)
    prefix = bytes([opcode | (0x40 if compressed else 0) | (0x80 if final else 0)])
    length = bytes([n]) if n <= 125 else (
        b"\x7e" + struct.pack("!H", n) if n < 65536 else b"\x7f" + struct.pack("!Q", n)
    )
    return prefix + length + data


def peer(local, mode):
    class Server(local.Fixture):
        def __init__(self):
            self.rx = self.tx = self.pongs = self.compressed_requests = 0
            self.uncompressed_tx = self.compressed_responses = 0
            self.finished = False
            super().__init__(mode)

        def receive(self, conn):
            # All counts are client-relative. Include headers, extended sizes, masks and
            # control frames. Unmask and decompress solely to validate the synthetic request.
            def take(n):
                data = local.recv(conn, n)
                self.tx += len(data)
                return data

            message = bytearray()
            compressed = False
            while True:
                a, b = take(2)
                n = b & 127
                if n == 126:
                    n = struct.unpack("!H", take(2))[0]
                elif n == 127:
                    n = struct.unpack("!Q", take(8))[0]
                require(n <= 8_000_000 and b & 128, "invalid client mask or size")
                key = take(4)
                chunk = bytes(v ^ key[i % 4] for i, v in enumerate(take(n)))
                opcode = a & 15
                if opcode == 8:
                    raise EOFError
                if opcode == 9:
                    self.send(conn, encode_frame(chunk, 10))
                    continue
                if opcode == 10:
                    require(chunk == b"wire", "wrong pong")
                    self.pongs += 1
                    continue
                require(opcode in (0, 1), "expected text or continuation")
                if opcode == 1:
                    compressed = bool(a & 0x40)
                message += chunk
                if a & 0x80:
                    if compressed:
                        require(mode == "deflate", "unnegotiated client compression")
                        message = zlib.decompressobj(-15).decompress(message + b"\x00\x00\xff\xff")
                        self.compressed_requests += 1
                    self.uncompressed_tx += len(message)
                    return json.loads(message)

        def send(self, conn, data):
            conn.sendall(data)
            self.rx += len(data)

        def event(self, conn, obj, fragment=False):
            data = json.dumps(obj, separators=(",", ":")).encode()
            use_deflate = mode == "deflate"
            if use_deflate:
                compressor = zlib.compressobj(wbits=-15)
                data = compressor.compress(data) + compressor.flush(zlib.Z_SYNC_FLUSH)
                require(data.endswith(b"\x00\x00\xff\xff"), "invalid deflate tail")
                data = data[:-4]
                self.compressed_responses += 1
            if fragment:
                self.send(conn, encode_frame(data[:15], 1, compressed=use_deflate, final=False))
                self.send(conn, encode_frame(data[15:], 0))
            else:
                self.send(conn, encode_frame(data, 1, compressed=use_deflate))

        def handle(self, sock):
            try:
                sock.settimeout(10)
                with self.ssl.wrap_socket(sock, server_side=True) as conn:
                    request = bytearray()
                    while b"\r\n\r\n" not in request:
                        request.extend(local.recv(conn, 1))
                        require(len(request) < 65536, "bad headers")
                    lines = request.decode("latin1").split("\r\n")
                    method, path, _ = lines[0].split()
                    headers = {k.lower(): v.strip() for k, v in
                               (line.split(":", 1) for line in lines[1:] if ":" in line)}
                    self.req.append(method)
                    if method != "GET" or headers.get("upgrade", "").lower() != "websocket":
                        conn.sendall(b"HTTP/1.1 409 Conflict\r\nContent-Length: 0\r\nConnection: close\r\n\r\n")
                        return
                    require(path.split("?")[0].endswith("/responses"), "wrong WSS endpoint")
                    self.handshakes += 1
                    if mode == "426":
                        conn.sendall(b"HTTP/1.1 426 Upgrade Required\r\nContent-Length: 0\r\nConnection: close\r\n\r\n")
                        return
                    accept = base64.b64encode(hashlib.sha1(
                        (headers["sec-websocket-key"] + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11").encode()
                    ).digest())
                    extra = b""
                    if mode == "deflate":
                        require("permessage-deflate" in headers.get("sec-websocket-extensions", ""),
                                "client did not offer permessage-deflate")
                        extra = (b"Sec-WebSocket-Extensions: permessage-deflate; "
                                 b"client_no_context_takeover; server_no_context_takeover\r\n")
                    # Include a ping in the very same TLS write as the upgrade. The HTTP
                    # handshake must be excluded, the ping and the masked pong counted.
                    ping = encode_frame(b"wire", 9)
                    conn.sendall(b"HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\n"
                                 b"Connection: Upgrade\r\nSec-WebSocket-Accept: " + accept +
                                 b"\r\n" + extra + b"\r\n" + ping)
                    self.rx += len(ping)
                    while True:
                        query = self.receive(conn)
                        warm = query.get("generate", True) is False
                        self.frames.append(warm)
                        uid = "res_linkwatch_" + str(len(self.frames))
                        # The raw case also exercises a 64-bit length and split TLS reads.
                        self.event(conn, dict(type="response.created", padding="x" * 70000,
                                              response=dict(id=uid, status="in_progress", output=[])),
                                   fragment=True)
                        msg = dict(id="msg_" + uid, type="message", role="assistant", status="completed",
                                   content=[dict(type="output_text", text="LOCAL_WSS_OK", annotations=[])])
                        if not warm:
                            self.event(conn, dict(type="response.output_item.added", output_index=0,
                                                  item=dict(msg, content=[], status="in_progress")))
                            self.event(conn, dict(type="response.output_text.delta", item_id=msg["id"],
                                                  output_index=0, content_index=0, delta="LOCAL_WSS_OK"))
                            self.event(conn, dict(type="response.output_item.done", output_index=0, item=msg))
                            # Permit a mid-request snapshot, then test the final flush independently.
                            time.sleep(1.1)
                        self.event(conn, dict(type="response.completed",
                                              response=dict(id=uid, status="completed", output=[] if warm else [msg],
                                                            usage=dict(input_tokens=10, output_tokens=2, total_tokens=12))))
            except (EOFError, BrokenPipeError, ConnectionResetError, ConnectionAbortedError, socket.timeout):
                pass
            except Exception as exc:
                self.err.append(str(exc)[:150])
            finally:
                sock.close()
                self.finished = True

    return Server()


def check(local, root, exe, mode, unmetered):
    case = root / mode
    home = case / "codex-home"
    target = case / "wire"
    target.mkdir(parents=True)
    server = peer(local, mode)
    try:
        env = local.opts(home, server, True)
        env.update(CODEX_LINKWATCH_WIRE_DIR=str(target), HOME=str(home), USERPROFILE=str(home),
                   APPDATA=str(home / "Roaming"), LOCALAPPDATA=str(home / "Local"),
                   TEMP=str(case), TMP=str(case))
        cmd = [str(exe), "exec", "--color", "never", "--skip-git-repo-check", "--ephemeral",
               "--json", "Reply LOCAL_WSS_OK only. No tools.\n" + ("loopback " * 1000)]
        result = subprocess.run(cmd, env=env, cwd=home, capture_output=True, timeout=38,
                                creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0))
        for _ in range(100):
            if server.finished:
                break
            time.sleep(.01)
        report = dict(mode=mode, rc=result.returncode, upgrades=server.handshakes,
                      https_posts=server.req.count("POST"), rx_server=server.rx, tx_server=server.tx,
                      uncompressed_tx=server.uncompressed_tx, pongs=server.pongs,
                      compressed_tx_messages=server.compressed_requests,
                      compressed_rx_messages=server.compressed_responses)
        try:
            require(server.finished and not server.err, "fixture failed: " + repr(server.err[:1]))
            require(server.handshakes > 0 and "POST" not in server.req, "missing WSS or HTTP fallback")
            files = list(target.iterdir())
            if mode == "426":
                require(result.returncode != 0 and not files and not server.rx and not server.tx,
                        "HTTP 426 must fail without opening a WSS counter")
                return report
            require(result.returncode == 0 and b"LOCAL_WSS_OK" in result.stdout and False in server.frames,
                    "model turn did not finish")
            require(server.pongs == server.handshakes, "missing masked pong")
            if mode == "deflate":
                require(server.compressed_requests and server.compressed_responses and
                        server.tx < server.uncompressed_tx and server.rx < 70000, "compression not effective")
            if unmetered:
                require(not files, "negative control unexpectedly produced counters")
                return report
            require(len(files) == 1 and files[0].suffix == ".csv", "expected one metered file")
            with files[0].open(encoding="ascii", newline="") as f:
                reader = csv.reader(f)
                require(next(reader) == ["unix_ms", "rx_frame_bytes_total", "tx_frame_bytes_total"],
                        "unexpected CSV schema")
                rows = [tuple(map(int, row)) for row in reader]
            require(len(rows) >= 3 and rows[0][1:] == (0, 0), "missing initial or periodic sample")
            require(all(len(r) == 3 and min(r) >= 0 for r in rows), "malformed sample")
            require(all(b[1] >= a[1] and b[2] >= a[2] for a, b in zip(rows, rows[1:])),
                    "counters went backwards")
            report.update(samples=len(rows), rx_csv=rows[-1][1], tx_csv=rows[-1][2])
            require(rows[-1][1:] == (server.rx, server.tx), "CSV does not match observed frame lengths")
            return report
        except Exception as exc:
            raise RuntimeError(f"{exc}: {json.dumps(report)}") from exc
    finally:
        server.close()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("exe", type=Path)
    parser.add_argument("--expect-unmetered", action="store_true")
    args = parser.parse_args()
    exe = args.exe.resolve(strict=True)
    require(exe.name.lower() == "codex.exe", "expected a dedicated test codex.exe")
    with tempfile.TemporaryDirectory(prefix="linkwatch-wire-") as scratch:
        root = Path(scratch)
        local = load_fixture(root)
        checks = [check(local, root, exe, mode, args.expect_unmetered)
                  for mode in ("426", "plain", "deflate")]
        print(json.dumps(dict(ok=True, metered=not args.expect_unmetered, checks=checks)))


if __name__ == "__main__":
    main()
