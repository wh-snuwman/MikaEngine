"""엔진 안 터미널의 호스트(mikaengine --pane) 시험. 창 없이 돌고, 진짜 AI는 부르지 않는다.
   python tests/pane_test.py <새 임시 폴더>"""
import os, re, shutil, socket, subprocess, sys, time

root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
temp = os.path.abspath(sys.argv[1])
os.makedirs(temp, exist_ok=True)
sys.stdout.reconfigure(encoding="utf-8")
failed = 0


def ok(name, good, extra=""):
    global failed
    print(("확인: " if good else "실패: ") + name + ("" if good else f"  {extra!r}"), flush=True)
    failed += not good


class Pane:
    def __init__(self, kind, folder, wide=80, high=20):
        self.note = os.path.join(temp, kind + ".txt")
        env = dict(os.environ, MIKA_CLI_HOME=os.path.join(temp, "home"), ANTHROPIC_API_KEY="test-key", ANTHROPIC_BASE_URL="http://127.0.0.1:9")
        subprocess.run([os.path.join(root, r"bin\cli\mikaengine.exe"), "--pane", self.note, kind, folder, str(wide), str(high)], cwd=root, env=env, check=True)
        end = time.time() + 20
        said = []
        # 막 만들어진 파일은 백신이 잠깐 쥐고 있어 읽지 못할 때가 있다. 편집기처럼 읽힐 때까지 다시 해 본다
        while len(said) != 2 and time.time() < end:
            try:
                said = open(self.note).read().split()
            except OSError:
                time.sleep(0.05)
        self.port, self.word = said
        self.rows, self.cursor, self.span, self.got, self.code = {}, None, None, [], None
        self.high, self.rest = high, b""

    def join(self):
        self.s = socket.create_connection(("127.0.0.1", int(self.port)))
        self.send(self.word)

    def send(self, line):
        self.s.sendall((line + "\n").encode())

    def pump(self, seconds=0.3):
        self.s.settimeout(seconds)
        try:
            data = self.s.recv(1 << 20)
        except socket.timeout:
            return True
        except ConnectionError:
            return False
        if not data:
            return False
        *lines, self.rest = (self.rest + data).split(b"\n")
        for l in lines:
            l = l.decode()
            if l[0] == "L":
                y, runs = l[2:].split(" ", 1)
                self.rows[int(y)] = runs
            elif l[0] == "C":
                self.cursor = [int(v) for v in l[2:].split()]
            elif l[0] == "H":
                self.span = [int(v) for v in l[2:].split()]
            elif l[0] == "X":
                self.code = int(l[2:])
            elif l[0] in "VO":
                self.got.append(l)
        return True

    def text(self):
        out = []
        for y in range(self.high):
            line, parts = "", self.rows.get(y, "").split("\t")
            at = 0
            for i in range(0, len(parts) - 5, 6):
                line += " " * (int(parts[i]) - at) + parts[i + 5]
                at = int(parts[i]) + int(parts[i + 1])
            out.append(line)
        return "\n".join(out)

    def until(self, test, seconds=20):
        end = time.time() + seconds
        while time.time() < end:
            if test(self):
                return True
            if not self.pump():
                return bool(test(self))
        return False


game = os.path.join(temp, "game")
shutil.copytree(os.path.join(root, "samples", os.listdir(os.path.join(root, "samples"))[0]), game)

p = Pane("shell", game)
# 암호를 모르면 아무것도 받지 못한다
bad = socket.create_connection(("127.0.0.1", int(p.port)))
bad.sendall(b"GET / HTTP/1.1\r\n\r\n")
bad.settimeout(5)
try:
    answer = bad.recv(100)
except ConnectionError:
    answer = b""
ok("암호가 틀리면 말없이 끊는다", answer == b"", answer)
p.join()
ok("PowerShell이 게임 폴더에서 열린다", p.until(lambda p: "game>" in p.text()), p.text())
p.send("T (gcm mikaengine).CommandType")
p.send("K 257 0")
ok("터미널에서 mikaengine 명령을 쓸 수 있다", p.until(lambda p: "Function" in p.text()), p.text())
p.send("T echo ('한'+'글 칸 맞추기')")
p.send("K 257 0")
ok("한글을 주고받는다", p.until(lambda p: "\n한글 칸 맞추기" in p.text()), p.text())
row = next((r for r in p.rows.values() if r.startswith("0\t2\t") and "한" in r and "PS" not in r and "echo" not in r), "")
ok("한글은 두 칸이다", re.match(r"0\t2\t[^\t]*\t[^\t]*\t\d\t한\t2\t2\t[^\t]*\t[^\t]*\t\d\t글\t", row), row)
p.send("T [Console]::Write([char]27+'[31;1m빨강'+[char]27+'[0m ok')")
p.send("K 257 0")
ok("색과 굵게를 전한다", p.until(lambda p: any("#e05561\t\t1\t빨" in r for r in p.rows.values())), p.rows)
ok("프롬프트에 색이 있다", any("#5ac8dc\t" in r and "PS" in r for r in p.rows.values()), p.rows)
p.send("T echo 'abc' # 말")
ok("치는 글에 색이 있다", p.until(lambda p: any("#f0cd6e\t" in r and "echo" in r and "#8cc878\t" in r for r in p.rows.values())), p.rows)
p.send("K 257 0")
p.send("T cls; ls; ls > ../list.txt; ls | % { $_.Name.Length } | measure | % { \"n=$($_.Count)\" }")
p.send("K 257 0")
ok("파일 목록에 색이 있다", p.until(lambda p: "n=" in p.text() and any("#6eaaff\t" in r and "scenes" in r for r in p.rows.values()) and any("#c084fc\t" in r and "main.mika" in r for r in p.rows.values())), p.rows)
listed = open(os.path.join(temp, "list.txt"), "rb").read()
ok("파일로 보낸 목록에는 색이 섞이지 않는다", listed and b"\x1b" not in listed and "main.mika".encode("utf-16-le") in listed, listed[-300:])
p.send("T 1..60 | % { \"줄$_\" }")
p.send("K 257 0")
ok("긴 출력이 위로 올라간다", p.until(lambda p: "줄60" in p.text() and p.span and p.span[1] > 50), (p.span, p.text()))
p.send("W 30")
ok("위로 올려 볼 수 있다", p.until(lambda p: "줄60" not in p.text() and "줄30" in p.text()), (p.span, p.text()))
top = p.span[0]
first = p.text().split("\n")[0]
p.send(f"Y 0 {top} 4 {top + 1}")
ok("고른 글을 돌려준다", p.until(lambda p: p.got) and p.got[-1].startswith("V " + first + "\\n"), (p.got, first))
p.send("Z 60 12")
p.high = 12
p.send("T $Host.UI.RawUI.WindowSize.Width")
p.send("K 257 0")
ok("크기를 바꾼다", p.until(lambda p: re.search(r"^60\s*$", p.text(), re.M)), p.text())
p.send("T ping -n 60 127.0.0.1")
p.send("K 257 0")
p.until(lambda p: p.text().count("127.0.0.1") > 2)
p.send("K 67 2")
p.until(lambda p: "Control-C" in p.text() and p.text().rstrip().endswith("game>"), 10)
p.send("T echo ('멈'+'춤')")
p.send("K 257 0")
ok("Ctrl+C로 멈춘다", p.until(lambda p: "\n멈춤" in p.text(), 10), p.text())
p.send("T exit 3")
p.send("K 257 0")
ok("끝난 코드를 알려 준다", p.until(lambda p: p.code is not None) and p.code == 3, p.code)
p.s.close()

# 편집기가 사라지면 안에서 돌던 것도 끝난다
p = Pane("shell", game)
p.join()
p.until(lambda p: "game>" in p.text())
p.send("T echo \"pid=$PID.\"")
p.send("K 257 0")
p.until(lambda p: re.search(r"pid=\d+\.", p.text()))
pid = re.search(r"pid=(\d+)\.", p.text()).group(1)
p.s.close()
end = time.time() + 10
alive = True
while alive and time.time() < end:
    alive = pid in subprocess.run(["tasklist", "/fi", f"pid eq {pid}", "/nh"], capture_output=True, text=True, errors="replace").stdout
    time.sleep(0.2)
ok("연결이 끊기면 함께 끝난다", not alive)

p = Pane("ai", game, 100, 30)
p.join()
ok("엔진 CLI가 그 게임으로 열린다", p.until(lambda p: "game" in p.text() and "❯" in p.text() or ">" in p.text(), 30), p.text())
p.pump(1)
p.send("T /도움말")
p.pump(0.5)
p.send("K 257 0")
ok("CLI 명령이 된다", p.until(lambda p: "/끝" in p.text() and "/빌드" in p.text()), p.text())
p.s.close()
sys.exit(1 if failed else 0)
