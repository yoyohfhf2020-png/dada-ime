"""Verify the app with a loopback fixture and (optionally) the native Rime engine."""
import json
import os
import re
import subprocess
import sys
import threading
import uuid
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path


class Fixture(BaseHTTPRequestHandler):
    requests = []
    api_calls = []
    base_paths = {
        "deepseek": "", "qwen": "/compatible-mode/v1", "custom": "/gateway/v1", "openai": "/v1",
        "glm": "/api/paas/v4", "ark": "/api/v3", "siliconflow": "/v1",
        "gemini": "/v1beta/openai", "openrouter": "/api/v1",
    }
    mock_auth = {}
    unexpected_redirect = False

    def log_message(self, *args):
        # The fixture must never print headers, URLs or request contents.
        pass

    def api_provider(self):
        header = self.headers.get("Authorization", "")
        assert re.fullmatch(r"Bearer [a-f0-9]{32}", header)
        assert header.split()[1] not in self.path
        provider = self.path.split('/')[2]
        assert provider in self.base_paths
        assert self.mock_auth.setdefault(header, provider) == provider
        assert self.headers.get('Cookie') is None
        return provider

    def send_json(self, data):
        body = json.dumps(data).encode()
        self.send_response(200)
        self.send_header("Content-Type", "application/json")
        self.send_header("Content-Length", str(len(body)))
        self.end_headers()
        self.wfile.write(body)

    def do_GET(self):
        if self.path == "/unexpected":
            Fixture.unexpected_redirect = True
            return self.send_json({})
        if self.path.startswith("/fixture/"):
            provider = self.api_provider()
            assert self.path == "/fixture/deepseek/models"
            self.api_calls.append((provider, "list"))
            return self.send_json({"data":[{"id":"deepseek-flash","description":"x"*2097152},{"id":"deepseek-flash"},
                                           {"id":"deepseek-v4-pro"},{"id":"bad\nmodel"},{}]})
        assert self.path == "/v1/models"
        assert 'Authorization' not in self.headers
        self.send_json({"data": [{"id": "fixture"}, {"id": "fixture:cloud"}]})

    def do_POST(self):
        body = json.loads(self.rfile.read(int(self.headers["Content-Length"])))
        if self.path == "/unexpected":
            Fixture.unexpected_redirect = True
            return self.send_json({})
        if self.path.startswith("/fixture/"):
            return self.handle_api(body)
        assert self.path == "/v1/chat/completions"
        assert 'Authorization' not in self.headers
        assert body["model"] == "fixture"
        text = body["messages"][-1]["content"]
        target = {"中国": "China", "A new sentence.": "一个新句子。"}[text]
        self.requests.append(text)
        self.send_json({"choices": [{"message": {"content": target}, "finish_reason": "stop"}]})

    def handle_api(self, body):
        provider = self.api_provider()
        base = self.base_paths[provider]
        assert self.path == "/fixture/"+provider+base+"/chat/completions"
        assert self.headers['Authorization'].split()[1] not in json.dumps(body)
        assert body["stream"] is False and "chat_template_kwargs" not in body
        assert [m['role'] for m in body["messages"]] == ['system','user']
        assert ('max_completion_tokens' in body) == (provider == 'openai')
        if provider == 'deepseek':
            assert body["thinking"] == {"type":"disabled"}
        if provider == 'qwen':
            assert body['enable_thinking'] is False
        model = body["model"]
        text = body['messages'][1]['content']
        self.api_calls.append((provider,model))
        if model.startswith('fail-'):
            code=int(model.split('-')[1])
            self.send_response(code)
            if code == 307:
                self.send_header("Location","/unexpected")
            self.end_headers()
            self.wfile.write(b'{"error":{"message":"never display raw server details"}}')
            return
        if model=="invalid":
            return self.send_json({"choices":[]})
        if model=="timeout":
            threading.Event().wait(1.5)
            return
        if model in ("empty","only-thoughts"):
            note = "" if model=="empty" else "<think>private</think>"
            return self.send_json({"choices":[{"message":{"content":note,"reasoning_content":"ignored"}}]})
        if model=="oversize":
            return self.send_json({"padding":"x"*1048576})
        if model=="echo":
            return self.send_json({"choices":[{"message":{"content":self.headers['Authorization']}}]})
        prompt=body["messages"][0]["content"]
        if provider in ("ark","glm","siliconflow","openrouter","gemini"):
            assert "conversational" in prompt
        if text=="中国":
            assert "input method candidate" in prompt
        if text=="A new sentence.":
            assert "Simplified Chinese" in prompt
        if text=="今天是个好天气。":
            assert "business" in prompt
        target={"今天是个好天气。":"Lovely weather today.", "中国":"China",
                "A new sentence.":"新的句子。", "发票已收到。":"Invoice received."}[text]
        self.send_json({"choices":[{"message":{"content":"<think>private</think>"+target},
                                    "finish_reason":"length" if model=="truncated" else "stop"}]})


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
                expected = ["A new sentence.", "A new sentence.", "中国", "A new sentence.", "A new sentence."]
                expected_api = [('deepseek','list'),('deepseek','deepseek-flash'),
                                ('deepseek','deepseek-flash'),('qwen','qwen-plus'),('qwen','qwen-plus'),
                                ('custom','org/example'),('openai','gpt-4.1-mini'),
                                ('glm','glm-5.4'),('ark','ep-0001'),('siliconflow','Qwen/Qwen2.5-72B-Instruct'),
                                ('gemini','gemini-4-hydrogen'),('openrouter','org/example')]
                expected_api.extend(('deepseek',model) for model in
                                    ['fail-400','fail-401','fail-402','fail-403','fail-404','fail-429','fail-500',
                                     'fail-307','invalid','empty','only-thoughts','truncated','echo','oversize',
                                     'timeout','fail-500'])
                if with_rime:
                    engine = Path(__file__).with_name("engine_test.py").resolve()
                    env = dict(os.environ, PYTHONUTF8="1")
                    subprocess.run([sys.executable, str(engine), str(folder / "Rime"), "candidate"],
                                   cwd=folder, check=True, env=env, timeout=300)
                    expected_api.append(('deepseek','deepseek-flash'))
                assert Fixture.requests == expected, Fixture.requests
                assert Fixture.api_calls == expected_api, Fixture.api_calls
                assert not Fixture.unexpected_redirect
                print("PASS exact service routes and counts, no key forwarding or background API traffic")
            finally:
                proc.stdin.close()
                proc.wait(timeout=30)
                print(proc.stdout.read().decode("utf-8", errors="replace").rstrip())
                server.shutdown()
            assert proc.returncode == 0, proc.returncode
    subprocess.run([sys.executable, "-B", str(Path(__file__).with_name("native_resources.py").resolve()),
                    str(folder / "Keyboard")], check=True)
    print("PASS integration")


if __name__ == "__main__":
    run(Path(sys.argv[1]).resolve(), "--rime" in sys.argv[2:])
