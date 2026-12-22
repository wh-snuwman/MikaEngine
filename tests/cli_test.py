"""대화형 AI(tools/cli) 시험. 진짜 Claude Code에 가짜 AI 서버를 붙이고, 숨긴 콘솔에 키를 눌러 가며 대화한다.
   python tests/cli_test.py 임시폴더 [--show] [--play]   --play는 게임 창을 띄운다(테스트 프로그램은 안 보이는 데스크톱에서 돈다).  Claude Code가 없으면 건너뛴다"""
import ctypes, ctypes.wintypes as w, http.server, json, os, shutil, subprocess, sys, threading, time
sys.stdout.reconfigure(encoding="utf-8")
root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
temp, show = os.path.abspath(sys.argv[1]), "--show" in sys.argv
exe = os.path.join(root, "bin", "cli", "mikaengine.exe")
fails, passed, results, asks = [], 0, [], []

def ok(name, cond, more=""):
    global passed
    if cond: passed += 1
    else:
        fails.append(name)
        print("실패:", name, str(more)[:600])

CHASER = '''import SNUWFIELD
from project import Vars

class Chaser : SNUWFIELD.GameObject {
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
use = lambda name, **a: {"type": "tool_use", "name": "mcp__snuwfield__" + name, "input": a}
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
    "검사를 빼먹어 봐": [
        [use("write_file", path="scenes/보스/왕.mika", content=CHASER.replace("추적자", "왕"))],
        [say("다 했어요.")]],
    "엔진 검사에서 나온 문제": [
        [use("edit_file", path="scenes/보스/왕.mika", old_text='this.follow("없는것", 2)', new_text="this.angle += 1")],
        [say("고쳤어요.")]],
    "오래 걸리는 일": [["slow"]],
}

class Ai(http.server.BaseHTTPRequestHandler):
    protocol_version = "HTTP/1.1"
    def do_POST(self):
        body = json.loads(self.rfile.read(int(self.headers["Content-Length"])))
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
        blocks = SCRIPT[text][min(step, len(SCRIPT[text]) - 1)] if text and any("snuwfield" in n for n in names) else [say("ok")]
        self.send_response(200); self.send_header("Content-Type", "text/event-stream"); self.send_header("Connection", "close"); self.end_headers()
        self.close_connection = True
        try: self.stream(body["model"], blocks)
        except OSError: pass
    def stream(self, model, blocks):
        def ev(kind, **a): self.wfile.write(f"event: {kind}\ndata: {json.dumps(dict(type=kind, **a))}\n\n".encode()); self.wfile.flush()
        ev("message_start", message={"id": f"msg_{len(asks)}", "type": "message", "role": "assistant", "model": model, "content": [], "stop_reason": None, "stop_sequence": None, "usage": {"input_tokens": 10, "output_tokens": 1}})
        for i, b in enumerate(blocks):
            if b == "slow":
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
        ev("message_delta", delta={"stop_reason": "tool_use" if any(b != "slow" and b["type"] == "tool_use" for b in blocks) else "end_turn", "stop_sequence": None}, usage={"output_tokens": 20})
        ev("message_stop")
    def plain(self, o):
        data = json.dumps(o).encode()
        self.send_response(200); self.send_header("Content-Type", "application/json"); self.send_header("Content-Length", str(len(data))); self.end_headers(); self.wfile.write(data)
    def do_GET(self): self.plain({})
    def do_HEAD(self): self.send_response(200); self.send_header("Content-Length", "0"); self.end_headers()
    def log_message(self, *a): pass

if not (os.environ.get("SNUW_CLAUDE") or shutil.which("claude")):
    print("Claude Code가 없어서 건너뜀"); sys.exit(0)
server = http.server.ThreadingHTTPServer(("127.0.0.1", 0), Ai)
threading.Thread(target=server.serve_forever, daemon=True).start()
game = os.path.join(temp, "점프")
shutil.copytree(os.path.join(root, "samples", "점프 게임"), game, ignore=shutil.ignore_patterns("*.o"))     # 다른 시험이 컴파일하며 잠깐 만드는 파일
files = lambda: {os.path.relpath(os.path.join(d, f), game).replace("\\", "/"): open(os.path.join(d, f), encoding="utf-8").read() for d, _, fs in os.walk(game) for f in fs}
# 엔진의 예전 이름으로 쓴 게임도 열면 고쳐져서 컴파일된다
old = [f for f in files() if f.count("/") == 2 and not f.endswith("_scene.mika")]
for f in old:
    text = files()[f].replace("SNUWFIELD", "MikaEngine")
    open(os.path.join(game, f), "w", encoding="utf-8", newline="\n").write(text)
# 사용자의 Claude 설정과 로그인은 건드리지 않는다
env = {k: v for k, v in os.environ.items() if not k.startswith(("CLAUDE", "ANTHROPIC"))}
env |= {"ANTHROPIC_BASE_URL": f"http://127.0.0.1:{server.server_port}", "ANTHROPIC_API_KEY": "test-key", "CLAUDE_CONFIG_DIR": os.path.join(temp, "claude"),
        "SNUW_HOME": os.path.join(temp, "home"), "CLAUDE_CODE_DISABLE_NONESSENTIAL_TRAFFIC": "1", "DISABLE_AUTOUPDATER": "1"}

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
idle = lambda: (time.sleep(0.4), "/ 명령" in screen().split("\n")[-1])[1]
def ready(seconds=20):
    t = time.time()
    while time.time() - t < seconds:
        if idle(): return
    ok("입력 줄로 돌아옴", False, screen()[-800:])

try:
    until("MikaEngine CLI"); ready()
    start = files()
    ok("예전 이름을 고친다", old and not any("MikaEngine" in t for t in start.values()))
    ok("아이콘과 박스", "@@@@" in screen() and "╭─ 게임 ─" in screen() and "╰" in screen(), screen()[-1500:])
    # 입력 줄: 한글, 왼쪽으로 가서 끼워 넣기, 지우기, 명령 제안과 Tab
    type_("가나다", False); time.sleep(0.2); press(37); press(37); press(0, "x"); time.sleep(0.3)
    ok("한글 사이에 끼워 넣기", "> 가x나다" in screen(), screen()[-300:])
    i = Info(); k32.GetConsoleScreenBufferInfo(cout, ctypes.byref(i)); ok("커서 자리", i.cx == 7, i.cx)
    press(8, "\b"); press(27, "\x1b"); time.sleep(0.2)
    type_("/un", False); time.sleep(0.3); ok("명령 제안", "마지막 부탁으로 바뀐 것" in screen(), screen()[-300:]); press(9, "\t"); time.sleep(0.2)
    ok("Tab으로 채우기", "> /undo" in screen()); press(27, "\x1b"); time.sleep(0.2)

    type_("추적자를 넣어 줘"); until("/undo 되돌리기", 90); ready()
    s = screen()
    for part in ("플레이어를 먼저 볼게요.", "새 파일  " + P, "검사", "+1 -1", '"없는것"', "모의 실행  2초", "화면 보기  1초", "추적자를 넣었어요. 플레이어를 따라와요."): ok("화면: " + part, part in s, s[-1800:])
    now = files()
    ok("장면에 들어감", '"추적자.mika"' in now["scenes/게임/_scene.mika"] and '"플레이어", 2' in now[P])
    first = next(a for a in asks if a[0])
    ok("게임 도구만 준다", first[2] and all(n.startswith("mcp__snuwfield__") or n == "DeferredToolPlaceholder" for n in first[2]), first[2])
    ok("설명서와 상황을 준다", "this.follow(" in first[3] and "scenes/게임/깃발.mika" in first[3] and "SNUWFIELD의 터미널 개발 도우미" in first[3])
    flat = json.dumps(results, ensure_ascii=False)
    ok("검사 결과를 돌려준다", "없는것" in flat and "문제 없음" in flat, flat[:1500])
    ok("모의 실행 결과", "2초 장면=게임" in flat)
    ok("화면을 그림으로 준다", '"image"' in flat and "iVBOR" in flat, flat[-500:])
    if '"image"' in flat:
        import base64
        pic = next(b["source"]["data"] for e, c in results if isinstance(c, list) for b in c if b["type"] == "image")
        open(os.path.join(temp, "look.png"), "wb").write(base64.b64decode(pic))

    results.clear(); type_("바깥을 건드려 봐"); until("할 수 없었어요."); ready()
    ok("바깥 경로는 모두 막는다", len(results) == 5 and all(e for e, _ in results), results)
    ok("아무것도 안 바뀜", files() == now)

    type_("/undo"); until("되돌림  " + P); ready()
    ok("되돌리면 처음과 같다", files() == start, set(files().items()) ^ set(start.items()))

    type_("검사를 빼먹어 봐"); until("고쳤어요.", 60); until("/undo 되돌리기", 20, 2); ready()
    ok("스스로 다시 고친다", "scenes/보스/왕.mika" in files() and "보스" in files()["main.mika"] and "없는것" not in files()["scenes/보스/왕.mika"])

    type_("오래 걸리는 일"); until("5 6 7", 30); press(27, "\x1b"); until("멈췄어요.", 15); ready()
    type_("/clear"); until("새로 시작해요"); type_("/resume"); until("지난 대화를 이어"); ready()
    asks.clear(); type_("바깥을 건드려 봐"); until("할 수 없었어요.", 60, 2); ready()
    ok("지난 대화를 기억한다", any("추적자를 넣어 줘" in a[3] for a in asks))
    if "--play" in sys.argv:
        type_("/play"); until("게임을 켰어요", 90); time.sleep(1.5)
        name = next(f for f in os.listdir(env["SNUW_HOME"]) if f.startswith("play-"))
        ok("게임이 켜져 있다", name in subprocess.run(["tasklist", "/fi", f"imagename eq {name}"], stdin=subprocess.DEVNULL, capture_output=True, text=True, errors="ignore").stdout)
        subprocess.run(["taskkill", "/f", "/im", name], stdin=subprocess.DEVNULL, capture_output=True); ready()
    type_("/exit"); p.wait(10); ok("끝내기", p.returncode == 0, p.returncode)
    ok("임시 파일을 치운다", not [f for f in os.listdir(env["SNUW_HOME"]) if f.startswith("mcp-")])
finally:
    if show or fails: print(screen())
    if p.poll() is None: subprocess.run(["taskkill", "/f", "/t", "/pid", str(p.pid)], stdin=subprocess.DEVNULL, capture_output=True)
print(f"통과 {passed}, 실패 {len(fails)}")
sys.exit(1 if fails else 0)
