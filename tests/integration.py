"""Verify the app with a loopback fixture and (optionally) the native Rime engine."""
import json
import os
import subprocess
import sys
import threading
import uuid
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path


class Fixture(BaseHTTPRequestHandler):
    requests = []

    def send_json(self, data):
        body = json.dumps(data).encode()
        self.send_response(200)
        self.send_header("Content-Type", "application/json")
        self.send_header("Content-Length", str(len(body)))
        self.end_headers()
        self.wfile.write(body)

    def do_GET(self):
        assert self.path == "/v1/models"
        self.send_json({"data": [{"id": "fixture"}, {"id": "fixture:cloud"}]})

    def do_POST(self):
        assert self.path == "/v1/chat/completions"
        body = json.loads(self.rfile.read(int(self.headers["Content-Length"])))
        assert body["model"] == "fixture"
        text = body["messages"][-1]["content"]
        target = {"中国": "China", "A new sentence.": "一个新句子。"}[text]
        self.requests.append(text)
        self.send_json({"choices": [{"message": {"content": target}, "finish_reason": "stop"}]})


def run(executable, with_rime):
    folder = executable.parent / ("check-" + uuid.uuid4().hex)
    print("Test directory", folder, flush=True)
    with ThreadingHTTPServer(("127.0.0.1", 0), Fixture) as server:
        threading.Thread(target=server.serve_forever, daemon=True).start()
        cmd = [str(executable), str(folder), str(server.server_port)]
        with subprocess.Popen(cmd, stdin=subprocess.PIPE, stdout=subprocess.PIPE) as proc:
            try:
                for line in proc.stdout:
                    print(line.decode("utf-8", errors="replace").rstrip(), flush=True)
                    if line.strip() == b"READY":
                        break
                else:
                    raise RuntimeError("C# checks failed")
                expected = ["A new sentence."]
                if with_rime:
                    engine = Path(__file__).with_name("engine_test.py").resolve()
                    env = dict(os.environ, PYTHONUTF8="1")
                    subprocess.run([sys.executable, str(engine), str(folder / "Rime"), "candidate"],
                                   cwd=folder, check=True, env=env, timeout=300)
                    expected.append("中国")
                assert Fixture.requests == expected, Fixture.requests
            finally:
                proc.stdin.close()
                proc.wait(timeout=30)
                print(proc.stdout.read().decode("utf-8", errors="replace").rstrip())
                server.shutdown()
            assert proc.returncode == 0, proc.returncode
    print("PASS integration")


if __name__ == "__main__":
    run(Path(sys.argv[1]).resolve(), "--rime" in sys.argv[2:])
