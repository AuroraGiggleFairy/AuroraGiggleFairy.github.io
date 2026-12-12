"""
Local SendLog2Admin relay. Holds the Discord webhook on this PC.

Usage:
  py SCRIPT-SendLogRelay.py
  py SCRIPT-SendLogRelay.py --port 8765
"""
from __future__ import annotations

import argparse
import io
import json
import socket
import sys
import time
import urllib.error
import urllib.request
from email import policy
from email.parser import BytesParser
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path


HERE = Path(__file__).resolve().parent
WEBHOOK_PATH = HERE / "DISCORD-WEBHOOK.txt"
MAX_BYTES = 8 * 1024 * 1024
RATE_SECONDS = 300
ZIP_MAGIC = b"PK\x03\x04"

_last_hit: dict[str, float] = {}


def read_webhook() -> str:
    if not WEBHOOK_PATH.is_file():
        raise SystemExit(f"Missing webhook file: {WEBHOOK_PATH}")
    url = WEBHOOK_PATH.read_text(encoding="utf-8").strip()
    if not url.startswith("https://discord.com/api/webhooks/") and not url.startswith(
        "https://discordapp.com/api/webhooks/"
    ):
        raise SystemExit("DISCORD-WEBHOOK.txt is not a Discord webhook URL.")
    return url


def lan_ips() -> list[str]:
    found: list[str] = []
    try:
        hostname = socket.gethostname()
        for info in socket.getaddrinfo(hostname, None, socket.AF_INET):
            ip = info[4][0]
            if ip.startswith("127.") or ip in found:
                continue
            found.append(ip)
    except OSError:
        pass
    return found


def parse_multipart(headers: bytes, body: bytes) -> dict[str, tuple[str, bytes]]:
    msg = BytesParser(policy=policy.default).parsebytes(headers + b"\r\n\r\n" + body)
    parts: dict[str, tuple[str, bytes]] = {}
    if not msg.is_multipart():
        return parts
    for part in msg.iter_parts():
        name = part.get_param("name", header="content-disposition")
        if not name:
            continue
        filename = part.get_filename() or ""
        parts[str(name)] = (filename, part.get_payload(decode=True) or b"")
    return parts


class RelayHandler(BaseHTTPRequestHandler):
    webhook = ""

    def log_message(self, fmt: str, *args) -> None:
        sys.stdout.write("%s - %s\n" % (self.address_string(), fmt % args))

    def do_GET(self) -> None:
        if self.path.rstrip("/") == "/health":
            self._send(200, b"ok\n", "text/plain")
            return
        self._send(404, b"not found\n", "text/plain")

    def do_POST(self) -> None:
        if self.path.rstrip("/") != "/sendlog":
            self._send(404, b"not found\n", "text/plain")
            return

        ip = self.client_address[0]
        now = time.time()
        last = _last_hit.get(ip, 0.0)
        if now - last < RATE_SECONDS:
            wait = int(RATE_SECONDS - (now - last))
            self._send(429, f"rate limited, wait {wait}s\n".encode("ascii"), "text/plain")
            return

        try:
            length = int(self.headers.get("Content-Length") or "0")
        except ValueError:
            length = 0
        if length <= 0 or length > MAX_BYTES:
            self._send(413, b"file too large\n", "text/plain")
            return

        body = self.rfile.read(length)
        content_type = self.headers.get("Content-Type") or ""
        header_bytes = f"MIME-Version: 1.0\r\nContent-Type: {content_type}\r\n".encode("utf-8")
        parts = parse_multipart(header_bytes, body)
        filename, blob = parts.get("files[0]", ("", b""))
        if not blob.startswith(ZIP_MAGIC):
            self._send(400, b"zip required\n", "text/plain")
            return

        payload = b'{"content":"SendLog2Admin"}'
        _name, json_blob = parts.get("payload_json", ("", b""))
        if json_blob:
            try:
                parsed = json.loads(json_blob.decode("utf-8"))
                if isinstance(parsed, dict) and parsed.get("content"):
                    payload = json.dumps({"content": str(parsed["content"])}).encode("utf-8")
            except Exception:
                pass

        if not filename.lower().endswith(".zip"):
            filename = (filename or "log") + ".zip"

        try:
            forward_discord(self.webhook, filename, blob, payload)
        except urllib.error.HTTPError as exc:
            detail = exc.read().decode("utf-8", errors="replace")
            print("Discord HTTP %s: %s" % (exc.code, detail), flush=True)
            self._send(502, ("discord %s\n" % exc.code).encode("ascii"), "text/plain")
            return
        except Exception as exc:
            print("Discord forward failed: %s" % exc, flush=True)
            self._send(502, f"forward failed: {exc}\n".encode("ascii", errors="replace"), "text/plain")
            return

        _last_hit[ip] = now
        self._send(204, b"", "text/plain")

    def _send(self, code: int, body: bytes, content_type: str) -> None:
        self.send_response(code)
        self.send_header("Content-Type", content_type)
        self.send_header("Content-Length", str(len(body)))
        self.end_headers()
        if body:
            self.wfile.write(body)


def forward_discord(webhook: str, filename: str, zip_bytes: bytes, payload_json: bytes) -> None:
    boundary = "----AGFSendLogRelay"
    buf = io.BytesIO()
    buf.write(f"--{boundary}\r\n".encode("ascii"))
    buf.write(b'Content-Disposition: form-data; name="payload_json"\r\n')
    buf.write(b"Content-Type: application/json\r\n\r\n")
    buf.write(payload_json)
    buf.write(b"\r\n")
    buf.write(f"--{boundary}\r\n".encode("ascii"))
    safe_name = filename.replace('"', "_")
    buf.write(
        f'Content-Disposition: form-data; name="files[0]"; filename="{safe_name}"\r\n'.encode(
            "ascii", errors="replace"
        )
    )
    buf.write(b"Content-Type: application/zip\r\n\r\n")
    buf.write(zip_bytes)
    buf.write(b"\r\n")
    buf.write(f"--{boundary}--\r\n".encode("ascii"))
    data = buf.getvalue()
    req = urllib.request.Request(
        webhook,
        data=data,
        method="POST",
        headers={
            "Content-Type": f"multipart/form-data; boundary={boundary}",
            "User-Agent": "AGF-SendLog2Admin/0.0.1",
        },
    )
    with urllib.request.urlopen(req, timeout=60) as resp:
        resp.read()


def main() -> None:
    parser = argparse.ArgumentParser(description="SendLog2Admin local Discord relay")
    parser.add_argument("--host", default="0.0.0.0")
    parser.add_argument("--port", type=int, default=8765)
    args = parser.parse_args()

    webhook = read_webhook()
    RelayHandler.webhook = webhook
    server = ThreadingHTTPServer((args.host, args.port), RelayHandler)

    print("SendLog2Admin relay", flush=True)
    print(f"  listen  http://127.0.0.1:{args.port}/sendlog", flush=True)
    for ip in lan_ips():
        print(f"  LAN     http://{ip}:{args.port}/sendlog", flush=True)
    print("  webhook stays in DISCORD-WEBHOOK.txt on this PC", flush=True)
    print("  testers need this bat running, and RELAY-URL.txt set to a LAN line above", flush=True)
    print("  Windows Firewall must allow TCP", args.port, flush=True)
    print("Ctrl+C to stop.", flush=True)
    try:
        server.serve_forever()
    except KeyboardInterrupt:
        print("\nStopped.")


if __name__ == "__main__":
    main()
