"""Deterministic local account-service fixture for the login/session regression.

Only stdlib. It emulates the same reply objects as the self-hosted protocol; CloudAccount's
authenticated reply parsing/import/upload/conflict code is the production code under test.
  --port 48001 --log login_mock_calls.jsonl
First login -> rev100 token "mock-conflict-token"; every upload with it returns conflict.
Second login -> rev50 token "mock-fresh-token"; upload at base50 succeeds with rev51.
No user password is checked here; never run this as a real account service.
"""
import argparse
import json
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--port", type=int, default=48001)
    ap.add_argument("--log", default="login_mock_calls.jsonl")
    args = ap.parse_args()
    log_path = Path(args.log)
    state = {"logins": 0, "uploads": 0}

    class Handler(BaseHTTPRequestHandler):
        protocol_version = "HTTP/1.1"

        def log_message(self, *a):
            pass

        def reply(self, obj):
            raw = json.dumps(obj, ensure_ascii=False).encode("utf-8")
            self.send_response(200)
            self.send_header("Content-Type", "application/json; charset=utf-8")
            self.send_header("Content-Length", str(len(raw)))
            self.end_headers()
            self.wfile.write(raw)

        def record(self, kind, obj, answer):
            with log_path.open("a", encoding="utf-8") as f:
                f.write(json.dumps({"kind": kind, "request": obj, "reply": answer}, ensure_ascii=False) + "\n")

        def do_POST(self):
            n = int(self.headers.get("Content-Length", "0"))
            obj = json.loads(self.rfile.read(n).decode("utf-8") or "{}")
            if self.path == "/api/login":
                state["logins"] += 1
                conflict = state["logins"] == 1
                answer = {
                    "ok": True, "error": "", "code": "",
                    "token": "mock-conflict-token" if conflict else "mock-fresh-token",
                    "account": {"user": "xinyi", "created": 1700000000,
                                "revision": 100 if conflict else 50,
                                "data": [{"key": "Char", "value": "0"}]},
                }
                self.record("login", {"user": obj.get("user"), "loginNumber": state["logins"]}, answer)
                return self.reply(answer)
            if self.path == "/api/sync":
                state["uploads"] += 1
                token = obj.get("token")
                base = obj.get("baseRevision")
                if token == "mock-conflict-token":
                    answer = {"ok": False, "error": "云端存档已在其他设备更新，请重新登录同步", "code": "conflict", "revision": 120}
                elif token == "mock-fresh-token" and isinstance(base, int) and base >= 50:
                    # The menu callback after login may legitimately save before the test's explicit save.
                    answer = {"ok": True, "error": "", "code": "", "revision": base + 1}
                elif token == "mock-unauthorized-token":
                    answer = {"ok": False, "error": "登录凭据无效", "code": "unauthorized", "revision": 0}
                else:
                    answer = {"ok": False, "error": "unexpected base revision or token in deterministic fixture", "code": "conflict", "revision": 50}
                self.record("sync", {"token": token, "baseRevision": base, "keys": [e.get("key") for e in obj.get("data", [])]}, answer)
                return self.reply(answer)
            if self.path == "/api/logout":
                answer = {"ok": True}
                self.record("logout", {}, answer)
                return self.reply(answer)
            self.send_response(404)
            self.send_header("Content-Length", "0")
            self.end_headers()

    server = ThreadingHTTPServer(("127.0.0.1", args.port), Handler)
    print("mock account fixture listening", args.port, flush=True)
    server.serve_forever()


if __name__ == "__main__":
    main()
