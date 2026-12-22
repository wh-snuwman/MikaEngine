"""가짜 Claude API. 첫 답은 일부러 틀린 코드를 넣어 고치기 요청까지 시험한다.  python fake_ai.py 포트"""
import json, sys, time, http.server
calls = 0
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
                %s
                this.tick()
            }
        })
    }
}
'''
class H(http.server.BaseHTTPRequestHandler):
    def do_POST(self):
        global calls
        calls += 1
        body = json.loads(self.rfile.read(int(self.headers["Content-Length"])))
        user, system = body["messages"][0]["content"], body["system"][0]["text"]
        ok = self.path == "/v1/messages" and self.headers["x-api-key"] == "test-key" and body["model"] == "claude-opus-5-6" \
            and "추적자" in user and '<file path="scenes/게임/플레이어.mika">' in user and "this.follow(" in system and "import MikaEngine" in system
        if calls == 2:
            ok = ok and "이 답의 문제" in user and "추적자" in user.split("# 이 답의 문제")[1]
        line = 'this.follow("없는것", 2' if calls == 1 else 'this.follow("플레이어", 2)'
        answer = '<reply>하늘을 노랗게 하고 추적자를 넣었어요.</reply>\n<file path="scenes/게임/추적자.mika">\n' + FILE % line \
            + '</file>\n<background scene="게임" color="#ffe066"/>\n<delete path="scenes/게임/구름2.mika"/>'
        time.sleep(1.2)
        out = {"type": "message", "stop_reason": "end_turn", "content": [{"type": "text", "text": answer}]}
        data = json.dumps(out if ok else {"type": "error", "error": {"message": "시험 서버: 요청이 잘못됐어요"}}, ensure_ascii=False).encode()
        self.send_response(200 if ok else 400)
        self.send_header("Content-Type", "application/json"); self.send_header("Content-Length", str(len(data))); self.end_headers()
        self.wfile.write(data)
    def log_message(self, *a): pass
http.server.HTTPServer(("127.0.0.1", int(sys.argv[1])), H).serve_forever()
