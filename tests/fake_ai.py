"""가짜 Claude API. 엔진 안 AI 탭 시험(ui_ai.txt)에서 진짜 Claude Code가 이리로 말을 건다: 파일 하나를 쓰고 한마디 한다.  python fake_ai.py 포트"""
import json, sys, http.server

FILE = '''import MikaEngine
from project import Vars

class Chaser : MikaEngine.GameObject {
    function init(Vars vars) {
        super.init("추적자", "monster")
        Vars this.vars = vars
        this.place(200, 0, 50, 50)
        this.setColor("#f03e3e")
    }

    function scripts() -> void {
        this.onStart(function() -> void {
            while (true) {
                this.follow("플레이어", 2)
                this.tick()
            }
        })
    }
}
'''


class H(http.server.BaseHTTPRequestHandler):
    def do_POST(self):
        body = json.loads(self.rfile.read(int(self.headers["Content-Length"])))
        if "count_tokens" in self.path:
            data = b'{"input_tokens": 10}'
            self.send_response(200)
            self.send_header("Content-Type", "application/json")
            self.send_header("Content-Length", str(len(data)))
            self.end_headers()
            self.wfile.write(data)
            return
        ours = next((t["name"] for t in body.get("tools", []) if t["name"].endswith("mikaengine__write_file")), None)
        used = any(b.get("type") == "tool_use" for m in body["messages"] if isinstance(m["content"], list) for b in m["content"])
        asked = "추적자" in json.dumps(body["messages"], ensure_ascii=False)
        if ours and asked and not used:
            start, delta = {"type": "tool_use", "id": "toolu_1", "name": ours, "input": {}}, {"type": "input_json_delta", "partial_json": json.dumps({"path": "scenes/게임/추적자.mika", "content": FILE})}
        else:
            start, delta = {"type": "text", "text": ""}, {"type": "text_delta", "text": "추적자를 넣었어요." if used else "ok"}
        self.send_response(200)
        self.send_header("Content-Type", "text/event-stream")
        self.send_header("Connection", "close")
        self.end_headers()
        self.close_connection = True
        for kind, rest in [
            ("message_start", {"message": {"id": "msg_1", "type": "message", "role": "assistant", "model": body["model"], "content": [], "stop_reason": None, "stop_sequence": None, "usage": {"input_tokens": 10, "output_tokens": 1}}}),
            ("content_block_start", {"index": 0, "content_block": start}),
            ("content_block_delta", {"index": 0, "delta": delta}),
            ("content_block_stop", {"index": 0}),
            ("message_delta", {"delta": {"stop_reason": "tool_use" if start["type"] == "tool_use" else "end_turn", "stop_sequence": None}, "usage": {"output_tokens": 20}}),
            ("message_stop", {}),
        ]:
            self.wfile.write(f"event: {kind}\ndata: {json.dumps(dict(type=kind, **rest))}\n\n".encode())

    def do_GET(self):
        self.send_error(404)

    def log_message(self, *a):
        pass


http.server.ThreadingHTTPServer(("127.0.0.1", int(sys.argv[1])), H).serve_forever()
