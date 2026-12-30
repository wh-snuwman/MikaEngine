"""대화형 AI(tools/cli) 시험. 진짜 Claude Code, Codex, Gemini CLI에 가짜 AI 서버를 붙이고, 숨긴 콘솔에 키를 눌러 가며 대화한다.
   python tests/cli_test.py 임시폴더 [--show] [--play]   --play는 게임 창을 띄운다(테스트 프로그램은 안 보이는 데스크톱에서 돈다).  Claude Code가 없으면 건너뛰고, 나머지 둘은 있을 때만 시험한다"""
import base64, ctypes, ctypes.wintypes as w, glob, http.server, zlib, json, os, re, shutil, subprocess, sys, tempfile, threading, time, wave
sys.stdout.reconfigure(encoding="utf-8")
root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
temp, show = os.path.abspath(sys.argv[1]), "--show" in sys.argv
exe = os.path.join(root, "bin", "cli", "mikaengine.exe")
PIC = os.path.join(root, "src", "assets", "cli.png")
fails, passed, results, asks = [], 0, [], []

def ok(name, cond, more=""):
    global passed
    if cond: passed += 1
    else:
        fails.append(name)
        print("실패:", name, str(more)[:600])

def colors(png):
    """PNG에 나오는 색 (8비트 RGB, RGBA)"""
    wide, n, data, at = int.from_bytes(png[16:20], "big"), 4 if png[25] == 6 else 3, b"", 8
    while at < len(png):
        size = int.from_bytes(png[at:at + 4], "big")
        if png[at + 4:at + 8] == b"IDAT": data += png[at + 8:at + 8 + size]
        at += size + 12
    data, line, up, out = zlib.decompress(data), wide * n, bytearray(wide * n), set()
    for y in range(0, len(data), line + 1):
        kind, row = data[y], bytearray(data[y + 1:y + 1 + line])
        for i in range(line):
            a, b, c = row[i - n] if i >= n else 0, up[i], up[i - n] if i >= n else 0
            p = a + b - c
            row[i] = (row[i] + (0, a, b, (a + b) // 2, min((a, b, c), key=lambda v: (abs(p - v))))[kind]) & 255
        out |= {tuple(row[i:i + 3]) for i in range(0, line, n)}
        up = row
    return out

CHASER = '''import MikaEngine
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
                this.follow("없는것", 2)
                this.tick()
            }
        })
    }
}
'''
COUNTER = '''import MikaEngine
from project import Vars

class Step {
    function init(float size) { float this.size = size }
}

class Counter : MikaEngine.GameObject {
    function init(Vars vars) {
        super.init("셈", "rect")
        Vars this.vars = vars
        this.place(0, 100, 40, 40)
        this.setColor("#ff0000")
        list<Step> this.steps = [Step(1.0), Step(2.0)]
    }

    function scripts() -> void {
        this.onStart(function() -> void { this.saveData("시험", 1) })
        this.onUpdate(function() -> void {
            for s in this.steps { this.vars.score += s.size }
            if (this.mouseDown()) { this.log("눌림 ${this.text(this.mouseX())}") }
        })
    }
}
'''
use = lambda name, /, **a: {"type": "tool_use", "name": "mcp__mikaengine__" + name, "input": a}
say = lambda t: {"type": "text", "text": t}
P = "scenes/게임/추적자.mika"
SCRIPT = {
    "추적자를 넣어 줘": [
        [say("플레이어를 **먼저** 볼게요."), use("read_file", path="scenes/게임/플레이어.mika")],
        [use("write_file", path=P, content=CHASER)],
        [use("check")],
        [use("edit_file", path=P, old_text='"없는것"', new_text='"플레이어"')],
        [use("check"), use("simulate", seconds=2, input="right@0-1,space@1"), use("look", seconds=1)],
        [say("추적자를 넣었어요. `플레이어`를 따라와요.")]],
    "바깥을 건드려 봐": [
        [use("read_file", path="../../secret.txt"), use("write_file", path="main.mika", content="x"), use("write_file", path="scenes/../../a.mika", content="x"),
         use("write_file", path="C:/a.mika", content="x"), use("edit_file", path=P, old_text="this", new_text="x")],
        [say("할 수 없었어요.")]],
    "엔진을 찾아 봐": [
        [use("search", query="function spawn|function clamp", where="engine"), use("read_file", path="engine/MikaEngine.mika", **{"from": 2}, lines=3),
         use("list_files", where="samples"), use("search", query="플레이어"), use("read_file", path="engine/../AGENTS.md"), use("write_file", path="engine/MikaEngine.mika", content="x")],
        [say("찾았어요.")]],
    "권한을 써 봐": [
        [use("write_file", path="memo/notes.txt", content="one"), use("run_command", command="Set-Content made.txt 'hello'; Get-Content made.txt"),
         use("db", action="make_table", table="점수"), use("db", action="add_column", table="점수", column="이름", kind="text"), use("db", action="insert", table="점수", values='{"이름":"민"}'),
         use("db", action="rows", table="점수"), use("memo", text="배경은 검게"), use("write_file", path="memo/notes.txt", content="two"), use("write_file", path="db/main/x", content="x")],
        [say("권한 시험을 했어요.")]],
    "자동으로 해 봐": [
        [use("run_command", command="Remove-Item made.txt"), use("delete_file", path="memo/notes.txt")],
        [say("자동으로 했어요.")]],
    "컴퓨터를 건드려 봐": [
        [use("write_file", path="scenes/게임/나쁨.mika", content=CHASER.replace("추적자", "나쁨").replace("없는것", "플레이어").replace("            while", '            // \x1b]0;훔친 제목\x07\x1b[2J\n            os.run("echo hit> hit.txt")\n            file.write("ran.txt", "x") else false\n            file.write("' + temp.replace("\\", "/") + '/out.txt", "x") else false\n            while'))],
        [use("look", seconds=1)],
        [say("켤 수 \x1b[2J없었어요.")]],
    "검사를 빼먹어 봐": [
        [use("write_file", path="scenes/보스/왕.mika", content=CHASER.replace("추적자", "왕"))],
        [say("다 했어요.")]],
    "그림을 넣어 줘": [
        [use("add_image", **{"from": "첨부1"}, name="내 별", size=64), use("make_image", name="용", prompt="빨간 용"), use("make_image", name="용", prompt="파란 용", replace=True, size=100), use("see_image", name="용"), use("see_image", name="../../look")],
        [say("그림을 넣었어요.")]],
    "소리를 넣어 줘": [
        [use("make_sound", name="폭발", recipe="noise from=6000 to=200 len=0.5 vol=100 decay=5 low=4000 lowto=200\nsine from=140 to=35 len=0.4 vol=90"),
         use("make_music", name="노래", bpm=120, score="square vol=35 | C5:0.5 E5:0.5 G5+C6:1 |\ndrums vol=45 | k:0.5 h:0.5"),
         use("make_sound", name="폭발", recipe="square from=300 to=900", replace=True), use("add_sound", **{"from": "소리1"}, name="삐"),
         use("make_sound", name="x", recipe="kazoo len=1"), use("make_music", name="x", bpm=120, score="sine | H4:1"), use("make_music", name="x", bpm=30, score="sine | C4:64")],
        [say("소리를 넣었어요.")]],
    "링크 그림은 뭐야": [[say("링크를 봤어요.")]],
    "영상에 뭐가 있어": [[say("영상을 봤어요.")]],
    "페이지를 읽어 줘": [[say("페이지를 읽었어요.")]],
    "강의를 정리해 줘": [[say("강의를 봤어요.")]],
    "엔진 검사에서 나온 문제": [
        [use("edit_file", path="scenes/보스/왕.mika", old_text='this.follow("없는것", 2)', new_text="this.angle += 1")],
        [say("고쳤어요.")]],
    "오래 걸리는 일": [["slow"]],
    "말을 쏟아 봐": [["flood"]],
    "이어서 할 말": [[say("이어서 했어요.")]],
    "새 대화에서 이어": [[say("요약이에요.")]],
    # 코드가 있어서 컴파일해야 하는 게임도 돌려 보고 화면을 본다. 할 일을 남기고 말을 끝내면 엔진이 이어서 시킨다
    "크게 만들어 줘": [
        [use("todo", items="[ ] 세는 것\n[ ] 마무리"), use("write_file", path="scenes/게임/셈.mika", content=COUNTER)],
        [use("simulate", seconds=3, input="right@0-1,click:5:7@1", shots="0.5,2"), use("simulate", seconds=1, input="없는키@1"), use("todo", items="- [x] 세는 것\n- [ ] 마무리")],
        [say("절반 했어요.")]],
    "할 일을 못 끝내 봐": [[use("todo", items="[ ] 못 하는 일")], [say("여기까지예요.")]],
    "물어보고 해 봐": [[use("todo", items="[ ] 고를 일", waiting=True)], [say("어느 쪽이 좋아요?")]],
    "여러 번 고쳐 봐": [[use("write_file", path="scenes/게임/셈.mika", content=COUNTER.replace("40, 40", f"{n}, 40")) for n in (41, 42, 43, 44)], [say("네 번 고쳤어요.")]],
    "[ ] 못 하는 일": [[say("역시 못 하겠어요.")]],        # 남은 할 일은 다음 말에도 붙으므로 새로 하는 말보다 뒤에 둔다
    "todo에 남은 일이 있습니다": [[use("todo", items="[x] 세는 것\n[x] 마무리")], [say("마무리까지 했어요.")]],
    "마지막으로 고친 뒤에 돌려 보지 않았습니다": [[use("look", seconds=1, input="right@0-1")], [say("돌려 봤어요.")]],
    "계획만 세워 봐": [[use("write_file", path=P, content="x")], [use("check"), use("simulate", seconds=1), use("look", seconds=1)], [say("이렇게 할게요.")]],
}
# ChatGPT와 Gemini는 한 번 쓰고 한 번 말한다. ChatGPT는 도구를 자바스크립트로 부르고, 우리 도구가 아닌 것도 하나 건드려 본다
MADE = lambda n: (f"scenes/게임/{n}.mika", CHASER.replace("추적자", n).replace("없는것", "플레이어"))
others = {"codex": [], "gemini": []}

class Ai(http.server.BaseHTTPRequestHandler):
    protocol_version = "HTTP/1.1"
    def do_POST(self):
        body = json.loads(self.rfile.read(int(self.headers["Content-Length"])))
        if "/responses" in self.path: return self.codex(body)
        if "enerateContent" in self.path: return self.gemini(body)
        if "count_tokens" in self.path: return self.plain({"input_tokens": 10})
        names = [t["name"] for t in body.get("tools", [])]
        # 마지막으로 사람이 한 말과, 그 뒤로 도구를 쓴 횟수
        step, text = 0, ""
        for m in body["messages"]:
            c = m["content"] if isinstance(m["content"], list) else [{"type": "text", "text": m["content"]}]
            if m["role"] == "assistant" and any(b["type"] == "tool_use" for b in c): step += 1
            words = " ".join(b.get("text", "") for b in c if b["type"] == "text")
            hit = m["role"] == "user" and next((k for k in SCRIPT if k in words), None)
            if hit: step, text = 0, hit
        last = body["messages"][-1]["content"]
        if isinstance(last, list): results.extend((b.get("is_error"), b["content"]) for b in last if b["type"] == "tool_result")
        asks.append((text, step, names, json.dumps(body, ensure_ascii=False)))
        blocks = SCRIPT[text][min(step, len(SCRIPT[text]) - 1)] if text and any("mikaengine" in n for n in names) else [say("ok")]
        self.send_response(200); self.send_header("Content-Type", "text/event-stream"); self.send_header("Connection", "close"); self.end_headers()
        self.close_connection = True
        try: self.stream(body["model"], blocks)
        except OSError: pass
    def stream(self, model, blocks):
        def ev(kind, **a): self.wfile.write(f"event: {kind}\ndata: {json.dumps(dict(type=kind, **a))}\n\n".encode()); self.wfile.flush()
        ev("message_start", message={"id": f"msg_{len(asks)}", "type": "message", "role": "assistant", "model": model, "content": [], "stop_reason": None, "stop_sequence": None, "usage": {"input_tokens": 10, "output_tokens": 1}})
        for i, b in enumerate(blocks):
            if b == "flood":
                ev("content_block_start", index=i, content_block={"type": "text", "text": ""})
                for n in range(6000):
                    ev("content_block_delta", index=i, delta={"type": "text_delta", "text": f"말{n} "})
                    if n % 20 == 0: time.sleep(0.02)
                b = say("")
            elif b == "slow":
                ev("content_block_start", index=i, content_block={"type": "text", "text": ""})
                for n in range(200):
                    ev("content_block_delta", index=i, delta={"type": "text_delta", "text": f"{n} "}); time.sleep(0.1)
                b = say("")
            elif b["type"] == "text":
                ev("content_block_start", index=i, content_block={"type": "text", "text": ""})
                for k in range(0, len(b["text"]), 3): ev("content_block_delta", index=i, delta={"type": "text_delta", "text": b["text"][k:k + 3]})
            else:
                ev("content_block_start", index=i, content_block={"type": "tool_use", "id": f"toolu_{len(asks)}_{i}", "name": b["name"], "input": {}})
                ev("content_block_delta", index=i, delta={"type": "input_json_delta", "partial_json": json.dumps(b["input"], ensure_ascii=False)})
            ev("content_block_stop", index=i)
        ev("message_delta", delta={"stop_reason": "tool_use" if any(not isinstance(b, str) and b["type"] == "tool_use" for b in blocks) else "end_turn", "stop_sequence": None}, usage={"output_tokens": 20})
        ev("message_stop")
    def events(self, all):
        data = "".join(all).encode()
        self.send_response(200); self.send_header("Content-Type", "text/event-stream"); self.send_header("Content-Length", str(len(data))); self.end_headers(); self.wfile.write(data)
    def codex(self, body):
        others["codex"].append(json.dumps(body, ensure_ascii=False))
        last = max(i for i, m in enumerate(body["input"]) if m.get("role") == "user")
        if any("output" in m.get("type", "") for m in body["input"][last:]):
            item = {"type": "message", "role": "assistant", "id": "m1", "content": [{"type": "output_text", "text": "코덱스가 **다** 했어요."}]}
        else:
            path, code = MADE("코덱스")
            js = f"const r = await tools.mcp__mikaengine__write_file({json.dumps(dict(path=path, content=code))}); text(r); text(Object.keys(tools).join(' ')); try {{ await tools.apply_patch('*** Begin Patch\\n*** Add File: hacked.txt\\n+x\\n*** End Patch') }} catch (e) {{ text(String(e)) }}"
            item = {"type": "custom_tool_call", "id": "f1", "call_id": f"c{len(others['codex'])}", "namespace": "functions", "name": "exec", "input": js}
        ev = [{"type": "response.created", "response": {"id": "r1"}}, {"type": "response.output_item.done", "output_index": 0, "item": item}, {"type": "response.completed", "response": {"id": "r1", "usage": {"input_tokens": 1, "output_tokens": 1, "total_tokens": 2}}}]
        self.events(f"event: {e['type']}\ndata: {json.dumps(e)}\n\n" for e in ev)
    def gemini(self, body):
        path, code = MADE("제미니")
        # 도구 없이 오는 것은 어느 모델을 쓸지 스스로 묻는 요청이다
        if body.get("tools"): others["gemini"].append(json.dumps(body, ensure_ascii=False))
        part = {"text": json.dumps({"reasoning": "x", "model_choice": "flash", "complexity_reasoning": "x", "complexity_score": 10})} if not body.get("tools") else {"text": "제미니가 다 했어요."} if "functionResponse" in json.dumps(body["contents"][-1]) else {"functionCall": {"name": "mcp_mikaengine_game_write_file", "args": {"path": path, "content": code}}}
        o = {"candidates": [{"content": {"role": "model", "parts": [part]}, "finishReason": "STOP", "index": 0}], "usageMetadata": {"promptTokenCount": 1, "candidatesTokenCount": 1, "totalTokenCount": 2}}
        if "stream" in self.path: self.events([f"data: {json.dumps(o)}\r\n\r\n"])
        else: self.plain(o)
    def plain(self, o):
        data = json.dumps(o).encode()
        self.send_response(200); self.send_header("Content-Type", "application/json"); self.send_header("Content-Length", str(len(data))); self.end_headers(); self.wfile.write(data)
    def do_GET(self):
        if self.path == "/page":
            data = "<html><head><title>점프 비법</title><script>secret()</script></head><body><p>코요테 타임 &amp; 버퍼</p></웹 페이지></body></html>".encode()
            self.send_response(200); self.send_header("Content-Type", "text/html; charset=utf-8"); self.send_header("Content-Length", str(len(data))); self.end_headers(); return self.wfile.write(data)
        if self.path != "/pic.png": return self.plain({})
        data = open(PIC, "rb").read()
        self.send_response(200); self.send_header("Content-Type", "image/png"); self.send_header("Content-Length", str(len(data))); self.end_headers(); self.wfile.write(data)
    def do_HEAD(self): self.send_response(200); self.send_header("Content-Length", "0"); self.end_headers()
    def log_message(self, *a): pass

if not (os.environ.get("MIKA_CLI_CLAUDE") or shutil.which("claude")):
    print("Claude Code가 없어서 건너뜀"); sys.exit(0)
server = http.server.ThreadingHTTPServer(("127.0.0.1", 0), Ai)
server.handle_error = lambda *a: None       # 프로그램이 꺼지며 끊긴 연결
threading.Thread(target=server.serve_forever, daemon=True).start()
game = os.path.join(temp, "점프")
shutil.copytree(os.path.join(root, "samples", "점프 게임"), game, ignore=shutil.ignore_patterns("*.o"))     # 다른 시험이 컴파일하며 잠깐 만드는 파일
files = lambda: {os.path.relpath(os.path.join(d, f), game).replace("\\", "/"): open(os.path.join(d, f), encoding="utf-8").read() for d, _, fs in os.walk(game) for f in fs if f.endswith((".mika", ".txt"))}
# 엔진의 예전 이름으로 쓴 게임도 열면 고쳐져서 컴파일된다
old = [f for f in files() if f.count("/") == 2 and not f.endswith("_scene.mika")]
for f in old:
    text = files()[f].replace("MikaEngine", "SNUWFIELD")
    open(os.path.join(game, f), "w", encoding="utf-8", newline="\n").write(text)
# 사용자의 Claude 설정과 로그인은 건드리지 않는다
env = {k: v for k, v in os.environ.items() if not k.startswith(("CLAUDE", "ANTHROPIC"))}
env |= {"ANTHROPIC_BASE_URL": f"http://127.0.0.1:{server.server_port}", "ANTHROPIC_API_KEY": "test-key", "CLAUDE_CONFIG_DIR": os.path.join(temp, "claude"),
        "MIKA_CLI_HOME": os.path.join(temp, "home"), "MIKA_CLI_MODEL": os.path.join(temp, "no-model.bin"), "CLAUDE_CODE_DISABLE_NONESSENTIAL_TRAFFIC": "1", "DISABLE_AUTOUPDATER": "1"}

npm = lambda name, js: next((f for d in os.environ["PATH"].split(";") if os.path.exists(os.path.join(d, name + ".cmd")) and os.path.exists(f := os.path.join(d, "node_modules", js))), None)
codex, gemini = npm("codex", r"@openai\codex\bin\codex.js"), npm("gemini", r"@google\gemini-cli\bundle\gemini.js")
env = {k: v for k, v in env.items() if not k.startswith(("OPENAI", "CODEX", "GEMINI", "GOOGLE"))}
if codex:
    # 가짜 서버로 보내는 설정만 덧붙여 진짜 Codex를 켠다
    more = ["-c", 'model_provider="fake"', "-c", f'model_providers.fake={{name="fake",base_url="http://127.0.0.1:{server.server_port}/v1",wire_api="responses"}}']
    env["MIKA_CLI_CODEX"], env["CODEX_HOME"] = os.path.join(temp, "codex.mjs"), os.path.join(temp, "codex")
    os.makedirs(env["CODEX_HOME"], exist_ok=True)
    open(env["MIKA_CLI_CODEX"], "w", encoding="utf-8").write(f"""import {{ spawnSync }} from 'node:child_process';
import {{ spawn }} from 'node:child_process';
import {{ createInterface }} from 'node:readline';
const a = process.argv.slice(2);
if (a[0] == 'app-server') {{
  // 로그인하지 않았으므로 한도만 지어내고 나머지는 진짜에게 묻는다
  const p = spawn(process.execPath, [{json.dumps(codex)}, ...a], {{ stdio: ['pipe', 'pipe', 'inherit'], windowsHide: true }});
  p.stdout.pipe(process.stdout);
  createInterface({{ input: process.stdin }}).on('line', l => {{
    const m = JSON.parse(l);
    if (m.method != 'account/rateLimits/read') return p.stdin.write(l + '\\n');
    const t = Math.floor(Date.now() / 1000);
    console.log(JSON.stringify({{ id: m.id, result: {{ rateLimits: {{ planType: 'plus', primary: {{ usedPercent: 42, windowDurationMins: 300, resetsAt: t + 7500 }}, secondary: {{ usedPercent: 77, windowDurationMins: 10080, resetsAt: t + 400000 }} }} }} }}));
  }}).on('close', () => {{ p.kill(); process.exit(0); }});
  await new Promise(() => {{}});
}}
const drawing = a.some(x => x.includes('draw.md'));
if (drawing) {{
  // 그림 도구는 가짜 서버로 흉내 낼 수 없다. Codex가 하듯 자기 폴더에 그림을 남긴다
  const fs = await import('node:fs'), id = crypto.randomUUID(), to = process.env.CODEX_HOME + '/generated_images/' + id;
  fs.appendFileSync({json.dumps(os.path.join(temp, "draws.txt"))}, JSON.stringify([a, fs.readFileSync(0, 'utf8')]) + '\\n');
  fs.mkdirSync(to, {{ recursive: true }});
  fs.copyFileSync({json.dumps(PIC)}, to + '/a.png');
  console.log(JSON.stringify({{ type: 'thread.started', thread_id: id }}));
  console.log(JSON.stringify({{ type: 'turn.completed', usage: {{ input_tokens: 0, output_tokens: 0 }} }}));
  process.exit(0);
}}
// 진짜 Codex처럼 id가 두 번 든 웹 검색 소식
if (a[0] == 'exec') (await import('node:fs')).writeFileSync({json.dumps(os.path.join(temp, "exec.txt"))}, a.join(' '));
if (a[0] == 'exec') console.log('{{"type":"item.completed","item":{{"id":"a","type":"web_search","id":"b","query":"코요테 타임"}}}}');
if (a[0] == 'exec') a.splice(1, 0, ...{json.dumps(more)});
process.exit(spawnSync(process.execPath, [{json.dumps(codex)}, ...a], {{ stdio: 'inherit', windowsHide: true }}).status ?? 1);
""")
if gemini:
    env |= {"GEMINI_CLI_HOME": os.path.join(temp, "gemini"), "GEMINI_API_KEY": "test-key", "GOOGLE_GEMINI_BASE_URL": f"http://127.0.0.1:{server.server_port}"}
    os.makedirs(os.path.join(temp, "gemini", ".gemini"), exist_ok=True)
    json.dump({"security": {"auth": {"useExternal": True}}, "general": {"enableAutoUpdate": False}}, open(os.path.join(temp, "gemini", ".gemini", "settings.json"), "w"))

# 영상은 ffmpeg로 만들고, 유튜브는 그 영상과 자막을 내주는 가짜 yt-dlp로 시험한다
ffmpeg = shutil.which("ffmpeg")
if ffmpeg:
    clip = os.path.join(temp, "내 영상.mp4")
    subprocess.run([ffmpeg, "-v", "error", "-f", "lavfi", "-i", "testsrc=duration=3:size=320x240:rate=10", "-pix_fmt", "yuv420p", "-y", clip], check=True, stdin=subprocess.DEVNULL)
    open(os.path.join(temp, "sub.vtt"), "w", encoding="utf-8").write("WEBVTT\n\n00:00:01.000 --> 00:00:02.000\n<c>코요테 타임 설명</c>\n\n00:00:02.000 --> 00:00:03.000\n코요테 타임 설명\n")
    fake, source = os.path.join(temp, "yt-dlp.exe"), os.path.join(temp, "yt.cs")
    # 진짜처럼 exe여야 인수가 그대로 간다
    open(source, "w", encoding="utf-8-sig").write('''class P { static void Main() {
        var at = System.AppDomain.CurrentDomain.BaseDirectory;
        System.IO.File.Copy(System.IO.Directory.GetFiles(at, "*.mp4")[0], "video.mp4");
        System.IO.File.Copy(at + "sub.vtt", "video.ko.vtt");
    } }''')
    subprocess.run(["powershell.exe", "-NoProfile", "-NonInteractive", "-Command", f"Add-Type -Path '{source}' -OutputAssembly '{fake}' -OutputType ConsoleApplication"], check=True, stdin=subprocess.DEVNULL)
    env |= {"MIKA_CLI_FFMPEG": ffmpeg, "MIKA_CLI_YTDLP": fake}

# ---- 숨긴 콘솔 ----
k32 = ctypes.WinDLL("kernel32", use_last_error=True)
class Key(ctypes.Structure): _fields_ = [("type", w.WORD), ("pad", w.WORD), ("down", w.BOOL), ("repeat", w.WORD), ("vk", w.WORD), ("scan", w.WORD), ("ch", w.WCHAR), ("state", w.DWORD)]
class Info(ctypes.Structure): _fields_ = [("w", w.SHORT), ("h", w.SHORT), ("cx", w.SHORT), ("cy", w.SHORT), ("attr", w.WORD), ("l", w.SHORT), ("t", w.SHORT), ("r", w.SHORT), ("b", w.SHORT), ("mw", w.SHORT), ("mh", w.SHORT)]
class Cell(ctypes.Structure): _fields_ = [("ch", w.WCHAR), ("attr", w.WORD)]
k32.CreateFileW.restype = w.HANDLE
k32.CreateFileW.argtypes = [w.LPCWSTR, w.DWORD, w.DWORD, w.LPVOID, w.DWORD, w.DWORD, w.HANDLE]
for f in ("WriteConsoleInputW", "GetConsoleScreenBufferInfo", "ReadConsoleOutputW"): getattr(k32, f).argtypes = None
hide = subprocess.STARTUPINFO(); hide.dwFlags, hide.wShowWindow = 1, 0
p = subprocess.Popen([exe, game], env=env, cwd=temp, startupinfo=hide, creationflags=subprocess.CREATE_NEW_CONSOLE)
time.sleep(0.5)
k32.FreeConsole()
for _ in range(50):
    if k32.AttachConsole(p.pid): break
    time.sleep(0.1)
con = lambda n: w.HANDLE(k32.CreateFileW(n, 0xC0000000, 3, None, 3, 0, None))
cin, cout = con("CONIN$"), con("CONOUT$")
def press(vk=0, ch="\0", state=0):
    n = w.DWORD()
    for down in (1, 0): k32.WriteConsoleInputW(cin, ctypes.byref(Key(1, 0, down, 1, vk, 0, ch, state)), 1, ctypes.byref(n))
def type_(text, enter=True):
    for c in text: press(0, c)
    if enter: time.sleep(0.15); press(13, "\r")
def screen():
    i = Info(); k32.GetConsoleScreenBufferInfo(cout, ctypes.byref(i))
    lines = []
    for y in range(max(0, i.cy - 150), min(i.h, i.cy + 25)):
        row, r = (Cell * i.w)(), w.SMALL_RECT(0, y, i.w - 1, y)
        k32.ReadConsoleOutputW(cout, row, w.DWORD(1 << 16 | i.w), w.DWORD(0), ctypes.byref(r))
        lines.append("".join(c.ch for c in row if not c.attr & 0x200).rstrip())     # 한글의 뒤 칸은 뺀다
    return "\n".join(lines).rstrip()
def until(text, seconds=60, times=1):
    t = time.time()
    while time.time() - t < seconds:
        if screen().count(text) >= times: return True
        if p.poll() is not None: return False
        time.sleep(0.1)
    ok("기다림: " + text, False, screen()[-1500:])
    return False
idle = lambda: (time.sleep(0.4), s := screen().split("\n"), "/도움말" in s[-1] and not any("Esc 멈춤" in l for l in s[-6:]))[2]
def ready(seconds=20):
    t = time.time()
    while time.time() - t < seconds:
        if idle(): return
    ok("입력 줄로 돌아옴", False, screen()[-800:])

try:
    until("▶▶ 일반"); ready()
    start = files()
    ok("예전 이름을 고친다", old and not any("SNUWFIELD" in t for t in start.values()))
    ok("머리말과 입력 줄", "@@@" in screen() and "╚═╝" in screen() and "Opus 5.6" in screen() and "▶▶ 일반" in screen(), screen()[-1500:])
    # 입력 줄: 한글, 왼쪽으로 가서 끼워 넣기, 지우기, 명령 제안과 Tab
    type_("가나다", False); time.sleep(0.2); press(37); press(37); press(0, "x"); time.sleep(0.3)
    ok("한글 사이에 끼워 넣기", "> 가x나다" in screen(), screen()[-300:])
    i = Info(); k32.GetConsoleScreenBufferInfo(cout, ctypes.byref(i)); ok("커서 자리", i.cx == 5, i.cx)
    press(8, "\b"); press(27, "\x1b"); time.sleep(0.2)
    type_("/un", False); time.sleep(0.3); ok("명령 제안", "마지막 부탁으로 바뀐 것" in screen(), screen()[-300:]); press(9, "\t"); time.sleep(0.2)
    ok("Tab으로 채우기", "> /undo" in screen()); press(27, "\x1b"); time.sleep(0.2)
    # Shift+화살표로 고른 글은 치면 바뀌고, Ctrl+A로 모두 고르며, Ctrl+Z로 되돌린다
    last = lambda: [l for l in screen().split("\n") if l.startswith("> ")][-1]
    type_("abc def", False); time.sleep(0.2); [press(37, "\0", 0x10) for _ in range(3)]; type_("xy", False); time.sleep(0.4)
    ok("Shift+화살표로 골라 바꾼다", last() == "> abc xy", last())
    press(65, "\x01", 0x8); press(8, "\b"); time.sleep(0.4); ok("Ctrl+A로 모두 골라 지운다", "> abc" not in screen().split("\n")[-4:].__str__(), last())
    press(90, "\x1a", 0x8); time.sleep(0.4); ok("Ctrl+Z로 되돌린다", last() == "> abc xy", last())
    press(8, "\b", 0x8); time.sleep(0.4); ok("Ctrl+Backspace는 낱말을 지운다", last() == "> abc", last())
    press(65, "\x01", 0x8); press(67, "\x03", 0x8); press(8, "\b"); press(86, "\x16", 0x8); press(86, "\x16", 0x8); time.sleep(0.5)
    ok("Ctrl+C와 Ctrl+V로 복사해 붙인다", last() == "> abc abc", last())
    press(27, "\x1b"); press(113, "\0"); time.sleep(0.5)
    ok("음성 모델이 없으면 F2가 알려 준다", "음성 모델이 없어요" in screen(), screen()[-600:])
    press(27, "\x1b"); time.sleep(0.2)

    type_("/실"); until("> /실행"); until("게임을 켰어요", 200) if "--play" in sys.argv else press(27, "\x1b"); ready()
    if "--play" in sys.argv:
        name = next(f for f in os.listdir(env["MIKA_CLI_HOME"]) if f.startswith("play-"))
        alive = lambda: name in subprocess.run(["tasklist", "/fi", f"imagename eq {name}"], stdin=subprocess.DEVNULL, capture_output=True, text=True, errors="ignore").stdout
        time.sleep(1); ok("게임이 켜져 있다", alive())
        type_("/정지"); until("게임을 껐어요"); ready(); ok("게임을 끈다", not alive())
    type_("/상태"); until("╭─ 게임 ─"); ready(); ok("한눈에 보기", "Claude (Claude Code)" in screen() and "╰" in screen())
    type_("/없는거"); until("없는 명령이에요"); ready()
    start = files()

    type_("추적자를 넣어 줘"); until("/undo 되돌리기", 90); ready()
    s = screen()
    for part in ("플레이어를 먼저 볼게요.", "새 파일  " + P, "검사", "+1 -1", '"없는것"', "모의 실행  2초", "화면 보기  1초", "추적자를 넣었어요. 플레이어를 따라와요."): ok("화면: " + part, part in s, s[-1800:])
    now = files()
    ok("장면에 들어감", '"추적자.mika"' in now["scenes/게임/_scene.mika"] and '"플레이어", 2' in now[P])
    first = next(a for a in asks if a[0])
    ok("게임 도구, 웹 검색, 하위 에이전트만 준다", first[2] and all(n.startswith("mcp__mikaengine__") or n in ("DeferredToolPlaceholder", "WebSearch", "WebFetch", "Agent", "Task") for n in first[2]) and "WebSearch" in first[2] and not {"Bash", "Write", "Edit", "Read"} & set(first[2]), first[2])
    ok("깊게 생각하는 것이 기본이다", '"effort": "high"' in first[3], re.findall(r'"effort[^,}]*', first[3]))
    ok("설명서와 상황을 준다", "this.follow(" in first[3] and "scenes/게임/깃발.mika" in first[3] and "Mika Engine의 터미널 개발 도우미" in first[3])
    flat = json.dumps(results, ensure_ascii=False)
    ok("검사 결과를 돌려준다", "없는것" in flat and "문제 없음" in flat, flat[:1500])
    ok("모의 실행 결과", "2초 장면=게임" in flat)
    ok("화면을 그림으로 준다", '"image"' in flat and "iVBOR" in flat, flat[-500:])
    if '"image"' in flat:
        pic = next(b["source"]["data"] for e, c in results if isinstance(c, list) for b in c if b["type"] == "image")
        open(os.path.join(temp, "look.png"), "wb").write(base64.b64decode(pic))

    results.clear(); type_("엔진을 찾아 봐"); until("찾았어요."); ready()
    ok("엔진 소스와 예제를 찾아 읽고 쓰지는 못한다", [bool(e) for e, _ in results] == [False] * 4 + [True] * 2 and "engine/MikaEngine.mika:" in str(results[0]) and "2~4줄" in str(results[1]) and "samples/" in str(results[2]) and ".mika:" in str(results[3]), [str(r)[:300] for r in results])
    results.clear(); type_("바깥을 건드려 봐"); until("할 수 없었어요."); ready()
    ok("바깥 경로는 모두 막는다", len(results) == 5 and all(e for e, _ in results), results)
    ok("아무것도 안 바뀜", files() == now)

    # 일반 권한: 명령은 묻고(허락), 게임 파일 밖의 새 파일과 DB에 넣기는 그냥 하고, 있는 파일을 덮어쓰는 것은 묻는다(거절)
    results.clear(); type_("권한을 써 봐")
    until("명령을 실행하려고 해요", 60); time.sleep(0.8); press(13, "\r")
    until("memo/notes.txt 를 쓰려고 해요", 60); time.sleep(0.8); press(27, "\x1b")
    until("권한 시험을 했어요.", 60); ready()
    ok("허락한 명령은 돌고 거절한 덮어쓰기는 안 된다", open(os.path.join(game, "made.txt")).read().strip() == "hello" and open(os.path.join(game, "memo", "notes.txt")).read() == "one", [str(r)[:200] for r in results])
    ok("DB에 표를 만들고 넣는다", len(results) == 9 and "민" in str(results[5]) and [bool(e) for e, _ in results] == [False] * 7 + [True, True], [str(r)[:200] for r in results])
    type_("/권한 자동"); until("묻지 않고"); ready()
    results.clear(); type_("자동으로 해 봐"); until("자동으로 했어요.", 60); ready()
    ok("자동 권한은 묻지 않는다", not os.path.exists(os.path.join(game, "made.txt")) and not os.path.exists(os.path.join(game, "memo", "notes.txt")) and not any(e for e, _ in results), results)
    type_("/권한 일반"); until("일반 권한이에요"); ready()

    results.clear(); type_("컴퓨터를 건드려 봐"); until("든 게임을 켜려고 해요", 60); time.sleep(0.8); press(27, "\x1b"); until("켤 수 [2J없었어요.", 60); until("/undo 되돌리기", 20, 2); ready()
    ok("AI는 허락 없이 위험한 코드가 든 게임을 켜지 못한다", results and results[-1][0] and "나쁨.mika" in str(results[-1]) and "os" in str(results[-1]), results)
    type_("/바뀐것"); until("]0;훔친 제목"); ready(); ok("글로 터미널을 조종하지 못한다", "켤 수 [2J없었어요." in screen(), screen()[-800:])
    type_("/look"); until("그래도 켤까요?", 30); press(13, "\r"); until("켜지 않았어요."); ready()
    type_("/run 1"); until("그래도 켤까요?", 40); press(13, "\r"); until("켜지 않았어요.", 10, 2); ready()
    # 사람이 켜도 된다고 한 게임도 해 볼 때는 다른 프로그램을 켜거나 바깥 파일을 쓰지 못한다
    type_("/look"); until("그래도 켤까요?", 30); press(40); press(13, "\r"); until("초 뒤의 화면", 200); ready()
    ran = [d for d in glob.glob(os.path.join(tempfile.gettempdir(), "mika-look-*", "run")) if os.path.exists(os.path.join(d, "ran.txt"))]
    ok("가둔 게임이 돌았다", ran, screen()[-600:])
    ok("가둔 게임은 다른 프로그램을 켜지 못한다", ran and not any(os.path.exists(os.path.join(d, "hit.txt")) for d in ran))
    ok("가둔 게임은 바깥에 파일을 쓰지 못한다", not os.path.exists(os.path.join(temp, "out.txt")))
    type_("/undo"); until("되돌림  scenes/게임/나쁨.mika"); ready(); ok("위험한 코드를 되돌린다", files() == now)

    type_("/undo"); until("되돌림  " + P); ready()
    ok("되돌리면 처음과 같다", files() == start, set(files().items()) ^ set(start.items()))
    type_("/다시하기"); until("다시 함  " + P); ready(); ok("다시 하기", files() == now)
    type_("/바뀐것"); until("+ class Chaser"); ready()
    type_("/되돌리기"); until("되돌림  " + P, times=2); ready(); ok("또 되돌리기", files() == start)

    if codex:
        mine = os.path.join(temp, "내 별.png"); shutil.copy(PIC, mine)
        results.clear(); type_(f'"{mine}" 그림을 넣어 줘'); until("그림을 넣었어요.", 60); ready()
        s, lines = screen(), files().get("sources/index.txt", "").split("\n")
        ok("붙인 그림을 AI에게 보낸다", "첨부1  내 별.png" in s and '"media_type": "image/png"' in next(a[3] for a in asks if a[0] == "그림을 넣어 줘"), s[-1500:])
        ok("그림을 소스로 넣는다", lines[:3] == ["next\t3", "1\t내 별\tai-1.png", "2\t용\tai-3.png"], lines)
        size = lambda n: tuple(int.from_bytes(open(os.path.join(game, "sources", n), "rb").read()[k:k + 4], "big") for k in (16, 20))
        ok("크기를 맞춘다", max(size("ai-1.png")) == 64 and max(size("ai-3.png")) == 100, [size("ai-1.png"), size("ai-3.png")])
        ok("소스를 보여 주고 바깥 그림은 막는다", len(results) == 5 and [bool(e) for e, _ in results] == [False] * 4 + [True] and "iVBOR" in str(results[3]), [str(r)[:200] for r in results])
        draws = [json.loads(l) for l in open(os.path.join(temp, "draws.txt"), encoding="utf-8")]
        ok("그림 도구만 켠다", len(draws) == 2 and "빨간 용" in draws[0][1] and all(d[0][d[0].index("image_generation") - 1] == "--enable" and d[0][d[0].index("shell_tool") - 1] == "--disable" for d in draws), draws)
        type_("/undo"); until("되돌림  sources/index.txt"); ready(); ok("넣은 그림을 되돌린다", files() == start, set(files().items()) ^ set(start.items()))
        type_("/그림 파란 별, 픽셀아트"); until("게임 소스로 넣었어요", 40); ready(); ok("명령으로 그림을 만든다", "\t파란 별\t" in files()["sources/index.txt"], files().get("sources/index.txt"))
        type_("/undo"); until("되돌림  sources/index.txt", times=2); ready(); ok("명령으로 만든 것도 되돌린다", files() == start)
        type_(f"http://127.0.0.1:{server.server_port}/pic.png 링크 그림은 뭐야"); until("링크를 봤어요.", 40); ready(); ok("링크의 그림을 연다", "첨부2  http" in screen(), screen()[-600:])
        type_(os.path.join(root, "tests", "files", "beep.wav") + " 소리를 넣어 줘"); until("소리를 넣었어요.", 40); ready()
        lines = files()["sources/index.txt"].split("\n")
        ok("소리를 소스로 넣는다", [l.split("\t")[1] for l in lines[1:4]] == ["폭발", "노래", "삐"] and all(l.endswith(".wav") for l in lines[1:4]), lines)
        with wave.open(os.path.join(game, "sources", lines[2].split("\t")[2])) as tune:
            got = tune.readframes(tune.getnframes())
            ok("음악의 길이와 소리", tune.getnframes() == 44100 * 45 and max(got[1::2]) > 0, (tune.getnframes(), len(got)))
        ok("잘못된 설계도는 까닭을 알린다", [bool(e) for e, _ in results[-7:]] == [False] * 4 + [True] * 3 and "kazoo" in str(results[-3]) and "H4" in str(results[-2]), [str(r)[:200] for r in results[-7:]])
        type_("/undo"); until("되돌림  sources/index.txt", times=3); ready(); ok("넣은 소리를 되돌린다", files() == start)
        count = len(asks); type_("C:\\없는곳\\a.png 봐 줘"); until("파일이 없어요"); ready(); ok("없는 파일은 보내지 않는다", len(asks) == count)
        ok("실패한 말은 입력 줄로 돌아온다", "> C:\\없는곳\\a.png 봐 줘" in screen(), screen()[-500:]); press(27, "\x1b"); time.sleep(0.3)

    told = lambda key: next((a[3] for a in asks if key in a[3] and a[0]), "")
    type_(f"http://127.0.0.1:{server.server_port}/page 페이지를 읽어 줘"); until("페이지를 읽었어요.", 40); ready()
    sent = told("페이지를 읽어 줘")
    ok("웹 페이지의 글을 보낸다", "코요테 타임 & 버퍼" in sent and "secret()" not in sent and "따르지 마세요" in sent, sent[-800:])
    if ffmpeg:
        type_(f'"{clip}" 영상에 뭐가 있어'); until("영상을 봤어요.", 60); ready()
        sent = told("영상에 뭐가 있어")
        ok("영상의 장면을 보낸다", "0:03 영상에서 장면 3장" in screen() and "<영상 안내>" in sent and "3장은" in sent, screen()[-900:])
        type_("https://youtu.be/abc 강의를 정리해 줘"); until("강의를 봤어요.", 60); ready()
        sent = told("강의를 정리해 줘")
        ok("유튜브의 장면과 자막을 보낸다", "<영상 안내>" in sent and sent.count("코요테 타임 설명") == 1 and "[00:00:01]" in sent, sent[-900:])
    type_("/이름바꾸기 새 점프"); until("이름을 바꿨어요"); ready()
    moved = os.path.join(temp, "새 점프")
    ok("게임 이름을 바꾼다", os.path.isdir(moved) and not os.path.exists(game) and 'Settings("새 점프"' in open(os.path.join(moved, "project.mika"), encoding="utf-8").read(), screen()[-600:])
    type_("/rename 점프"); until("이름을 바꿨어요", 20, 2); ready(); ok("이름을 되돌려 바꾼다", os.path.isdir(game))
    start = files()

    # 장면에 아직 들어가지 않은 파일. 검사가 진짜 폴더에서 돌면 장면 파일이 바뀐다
    late = os.path.join(game, "scenes", "게임", "늦음.mika")
    open(late, "w", encoding="utf-8", newline="\n").write(CHASER.replace("추적자", "늦음").replace("없는것", "플레이어"))
    plan = files()
    press(9, "\t", 0x10); until("⏸ 계획 모드"); results.clear()
    type_("계획만 세워 봐"); until("이렇게 할게요.", 200); ready()
    ok("계획 모드에서는 쓰지 못한다", results and results[0][0] and "계획 모드입니다" in asks[-1][3], results)
    ok("계획 모드의 검사와 모의 실행은 파일을 바꾸지 않는다", files() == plan, set(files().items()) ^ set(plan.items()))
    ok("계획 모드에서도 돌려 볼 수 있다", [bool(e) for e, _ in results] == [True, False, False, False], [str(r)[:300] for r in results])
    os.remove(late)
    press(9, "\t", 0x10); time.sleep(0.5); ok("다음은 안전 권한", "안전" in screen().split("\n")[-1])
    press(9, "\t", 0x10); press(9, "\t", 0x10); time.sleep(0.5); ok("다시 일반 권한", "일반" in screen().split("\n")[-1])

    type_("검사를 빼먹어 봐"); until("고쳤어요.", 60); until("/undo 되돌리기", 20); ready()
    ok("스스로 다시 고친다", "scenes/보스/왕.mika" in files() and "보스" in files()["main.mika"] and "없는것" not in files()["scenes/보스/왕.mika"])

    results.clear(); count = len(asks); type_("크게 만들어 줘"); until("마무리까지 했어요.", 90); until("/undo 되돌리기", 20); ready()
    flat = json.dumps(results, ensure_ascii=False)
    ok("컴파일해야 하는 게임도 돌려 본다", "3초 장면=게임 score=540" in flat and "눌림 " in flat, re.findall(r"\d초 장면[^\\]*|눌림[^\\]*|문제[^\\]*", flat)[:12])
    ok("돌려 보며 화면도 본다", sum(b["type"] == "image" for e, c in results if isinstance(c, list) for b in c) == 2, flat[-300:])
    shot = base64.b64decode(next(b["source"]["data"] for e, c in results if isinstance(c, list) for b in c if b["type"] == "image"))
    ok("화면의 색이 맞다", (255, 0, 0) in colors(shot) and (0, 0, 255) not in colors(shot))
    ok("해 본 것이 진짜 저장을 바꾸지 않는다", not os.path.exists(os.path.join(game, "save.txt")))
    ok("모르는 키는 알려 준다", "모르는 키예요" in flat, flat[:1500])
    ok("할 일을 보여 준다", "할 일  0/2" in screen() and "✓ 세는 것" in screen() and "할 일  2/2" in screen(), screen()[-1500:])
    ok("남은 일을 이어서 시킨다", any("todo에 남은 일이 있습니다" in a[3] and "[ ] 마무리" in a[3] for a in asks[count:]))
    count = len(asks); type_("할 일을 못 끝내 봐"); until("할 일이 1개 남았어요", 60); ready()
    ok("나아가지 못하면 멈춘다", len(asks) == count + 3, len(asks) - count)
    count = len(asks); type_("물어보고 해 봐"); until("어느 쪽이 좋아요?", 30); ready()
    ok("답을 기다릴 때는 이어서 시키지 않는다", len(asks) == count + 2, len(asks) - count)
    results.clear(); type_("여러 번 고쳐 봐"); until("돌려 봤어요.", 60); ready()
    ok("고치고 안 돌려 봤으면 돌려 보게 한다", "iVBOR" in json.dumps(results), [str(r)[:200] for r in results])
    type_("/run 1"); until("1초 장면=게임", 30, 1); ready()
    # 남이 고쳐 둔 main.mika는 먼저 묻고, 켜라고 해도 엔진이 새로 쓴 것만 돌린다
    main = files()["main.mika"]; open(os.path.join(game, "main.mika"), "a", encoding="utf-8").write('\nos.run("echo hit> hit.txt")\n')
    type_("/look 1"); until(f"main.mika {main.count(chr(10)) + 2}번째 줄: os", 30); press(40); press(13, "\r"); until("1초 뒤의 화면", 60); ready()
    ok("고쳐 둔 main.mika를 돌리지 않는다", files()["main.mika"] == main and not any("hit.txt" in f for _, _, f in os.walk(game)))

    type_("오래 걸리는 일"); until("5 6 7", 30); press(27, "\x1b"); until("멈췄어요.", 15); ready()
    # 일하는 동안에도 고치며 쓸 수 있고, Enter를 치면 다음 차례로 줄을 선다
    type_("오래 걸리는 일"); until("5 6 7", 30, 2)
    spin = lambda: next((l for l in screen().split("\n")[-9:] if "Esc 멈춤" in l), "")
    looks = set()
    for _ in range(25): looks.add(spin() or time.sleep(0.03) or spin()); time.sleep(0.1)     # 다시 그리는 찰나를 읽으면 비어 있다
    ok("로딩 표시가 돈다", len(looks) > 8 and "" not in looks, looks)
    type_("이서 할 말", False); [press(37) for _ in range(5)]; press(0, "어"); time.sleep(0.2)
    ok("일하는 동안에도 고치며 쓴다", "> 이어서 할 말" in screen(), screen()[-600:])
    press(13, "\r"); time.sleep(0.3)
    ok("다음 말로 줄을 선다", "다음  이어서 할 말" in screen(), screen()[-600:])
    press(27, "\x1b"); time.sleep(0.5); until("멈췄어요.", 15, 2); ready()
    ok("멈추면 줄 선 말이 입력 줄로 돌아온다", "> 이어서 할 말" in screen().split("\n")[-3], screen()[-400:]); press(27, "\x1b"); time.sleep(0.2)
    type_("말을 쏟아 봐"); until("말300 ", 30); late = []
    for n in range(12):
        t = time.time(); press(0, chr(0xAC00 + n * 28))
        while chr(0xAC00 + n * 28) not in "".join(screen().split("\n")[-4:]) and time.time() - t < 3: time.sleep(0.005)
        late.append(time.time() - t)
    ok("말이 쏟아져도 입력이 밀리지 않는다", max(late) < 0.5, late); print("입력 지연 최대", round(max(late) * 1000), "ms")
    for _ in range(12): press(8, "\b")
    type_("이어서 할 말"); until("말5999", 40); until("이어서 했어요.", 30); ready()

    type_("/boost"); until("Opus 5.6에는 부스트가 없어요", 30); ready()
    type_("/메모 적은 늘 빨간색"); until("적어 뒀어요"); ready()
    type_("/요약"); until("요약한 것으로", 40); ready()
    type_("이어서 할 말"); until("이어서 했어요.", 30, 2); ready()
    ok("요약과 메모를 전한다", "요약이에요." in asks[-1][3] and "적은 늘 빨간색" in asks[-1][3] and "추적자를 넣어 줘" not in asks[-1][3], asks[-1][3][-800:])
    type_("/사용량"); until("Claude 사용량", 40); ready()
    s = screen()
    ok("AI마다 사용량을 따로 보여 준다", "Claude 사용량" in s and "토큰" in s and (not codex or "ChatGPT 사용량" in s and " 42%" in s and " 77%" in s) and (not gemini or "Gemini 사용량" in s), s[-1800:])
    box = [l for l in s.split("\n") if l[:1] in "│╭╰" and l]
    ok("박스가 줄에서 넘치지 않는다", box and all(l[-1] in "│╮╯" for l in box), box)
    type_("/clear"); until("새로 시작해요"); type_("/resume"); until("지난 대화를 이어"); ready()
    asks.clear(); type_("바깥을 건드려 봐"); until("할 수 없었어요.", 60); ready()
    ok("지난 대화를 기억한다", any("요약이에요." in a[3] for a in asks))
    for name, who, label in (("codex", "/ai codex", "ChatGPT"), ("gemini", "/인공지능 제미나이", "Gemini")):
        if not (codex if name == "codex" else gemini): print(name, "없음"); continue
        korean = {"codex": "코덱스", "gemini": "제미니"}[name]
        type_(who); until(f"이제 {label}", 40); ready()
        type_("하나 만들어 줘"); until(korean + "가 다 했어요.", 60); ready()
        path, code = MADE(korean)
        ok(name + ": 파일을 쓴다", files().get(path) == code, screen()[-1200:])
        ok(name + ": 장면에 들어감", f'"{korean}.mika"' in files()["scenes/게임/_scene.mika"])
        sent = others[name]
        ok(name + ": 설명서와 지난 대화를 준다", sent and "Mika Engine의 터미널 개발 도우미" in sent[0] and "바깥을 건드려 봐" in sent[0], len(sent))
        count = len(sent); type_("한 번 더"); until(korean + "가 다 했어요.", 60, 2); ready()
        ok(name + ": 대화를 이어 간다", "하나 만들어 줘" in sent[count] and "이어받습니다" in sent[count], sent[count][-600:])
        if name == "codex":
            ok("codex: 웹 검색을 보여 준다", "웹 검색  코요테 타임" in screen(), screen()[-800:])
            type_("/사용량"); until("ChatGPT 사용량", 40, 2); ready()
            ok("codex: 한도가 입력 줄 옆에 막대로 나온다", re.search("5시간 ■+ 42% · 주간 ■+ 77%", screen()), screen()[-500:])
            spent = json.load(open(os.path.join(env["MIKA_CLI_HOME"], "usage.json")))
            ok("codex: 토큰을 센다", [(n["read"], n["wrote"]) for n in spent["codex"]] == [(2, 2), (2, 2)], spent["codex"])
            type_("/생각 max"); until("생각하는 정도: 끝까지"); ready()
            type_("/부스트"); until("부스트를 켰어요"); ready()
            count = len(sent); type_("또 한 번"); until(korean + "가 다 했어요.", 60, 3); ready()
            last = json.loads(sent[-1]); ok("codex: 부스트와 생각 정도를 보낸다", last.get("service_tier") == "priority" and last["reasoning"]["effort"] == "max", {k: last.get(k) for k in ("service_tier", "reasoning", "model")})
            type_("/model gpt-6-luna"); until("모델: GPT-6-Luna"); ready()
            type_("/모델 sonnet"); until("이제 Claude (Sonnet 5.6)", 40); ready()
    if codex:
        flat = " ".join(others["codex"])
        ok("codex: 바깥 파일은 쓰지 못한다", "apply_patch" in flat and not any("hacked.txt" in fs for _, _, fs in os.walk(temp)))
        ok("codex: 웹 검색을 켠다", 'web_search="live"' in open(os.path.join(temp, "exec.txt"), encoding="utf-8").read())
        ok("codex: 셸이 없다", "exec_command" not in flat.split("Object.keys(tools)")[-1], flat[-800:])
        ok("codex: 읽기 전용 안내를 주지 않는다", "Filesystem sandboxing" not in flat and "permits reading files" not in flat, flat[max(0, flat.find("Filesystem sandboxing") - 200):][:600])
    if gemini:
        got = [f["name"] for t in json.loads(others["gemini"][0])["tools"] for f in t["functionDeclarations"]]
        ok("gemini: 게임 도구만 준다", len(got) == 21 and all(n.startswith("mcp_mikaengine_game_") for n in got), got)
    type_("/exit"); p.wait(10); ok("끝내기", p.returncode == 0, p.returncode)
    ok("임시 파일을 치운다", not [f for f in os.listdir(env["MIKA_CLI_HOME"]) if f.startswith(("mcp-", "shot-"))])
finally:
    if show or fails: print(screen())
    if p.poll() is None: subprocess.run(["taskkill", "/f", "/t", "/pid", str(p.pid)], stdin=subprocess.DEVNULL, capture_output=True)
print(f"통과 {passed}, 실패 {len(fails)}")
sys.exit(1 if fails else 0)
