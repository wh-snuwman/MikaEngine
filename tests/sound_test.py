"""소리 재생기(src/mikasound.mika) 시험.  python tests/sound_test.py 새폴더
게임이 하는 일을 흉내 내어 연결하고, 소리 크기를 0으로 두고 상태만 본다."""
import array, math, os, socket, subprocess, sys, time, wave

sys.stdout.reconfigure(encoding="utf-8")
root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
temp = os.path.abspath(sys.argv[1])
home = os.path.join(temp, "한글 폴더")
os.makedirs(home, exist_ok=True)
failed = 0


def ok(what, good, got=""):
    global failed
    if not good:
        failed += 1
    print(("확인: " if good else "실패: ") + what, "" if good else repr(got))


def tone(name, seconds):
    with wave.open(os.path.join(home, name), "wb") as w:
        w.setparams((1, 2, 22050, 0, "NONE", ""))
        w.writeframes(array.array("h", [int(3000 * math.sin(i / 8)) for i in range(int(22050 * seconds))]).tobytes())
    return "한글 폴더/" + name


long, short, song = tone("긴 소리.wav", 3), tone("b.wav", 0.3), tone("song.wav", 0.6)
with open(os.path.join(home, "bad.wav"), "w") as f:
    f.write("소리가 아니다")
server = socket.create_server(("127.0.0.1", 0))
server.settimeout(10)
p = subprocess.Popen([os.path.join(root, "bin", "mikasound.exe"), str(server.getsockname()[1]), "secret"], cwd=temp, creationflags=0x08000000)
s, _ = server.accept()
s.settimeout(10)
read = s.makefile(encoding="utf-8")
ok("암호를 먼저 보낸다", read.readline() == "secret\n")


def say(*lines):
    s.sendall("".join(l + "\n" for l in lines).encode())


def state():
    say("state")
    return [int(n) for n in read.readline().split()]


def until(test, seconds=6):
    end = time.time() + seconds
    while time.time() < end:
        if test(now := state()):
            return True, now
        time.sleep(0.02)
    return False, now


say("mute\t1", "load\t" + long, "load\t" + short)
ok("처음에는 조용하다", state() == [0, -1, 100, 100, 1], state())
say("play\t" + long, "play\t" + long, "play\t" + short)
ok("같은 소리도 겹쳐 난다", *until(lambda n: n[0] == 3 or n[0] == 2))
ok("짧은 소리는 저절로 끝난다", *until(lambda n: n[0] == 2))
say("music\t" + song)
seen, turns, last = time.time(), 0, 0
while time.time() - seen < 6 and turns < 2:
    at = state()[1]
    turns += at < last
    last = at
    time.sleep(0.02)
ok("배경음악은 되풀이된다", turns == 2, (turns, last))
say("endmusic", "music\t" + long)
until(lambda n: n[1] > 300)
say("music\t" + long)
ok("틀고 있던 곡은 끊지 않는다", state()[1] > 300)
say("volume\t30", "musicvolume\t250")
ok("크기는 0~100이다", state()[2:4] == [30, 100], state())
say("play\t한글 폴더/bad.wav", "play\t없는 것.wav", "music\t없는 것.wav", 'load\ta" alias x wait', "헛말", "")
ok("틀 수 없는 파일에도 계속 돈다", *until(lambda n: n[1] == -1))
for _ in range(12):
    say("play\t" + long)
ok("한 소리는 여섯까지 겹친다", *until(lambda n: n[0] == 6))
say("hush")
ok("모두 멈춘다", *until(lambda n: n[:4] == [0, -1, 100, 100]))
s.shutdown(socket.SHUT_RDWR)
s.close()
try:
    ok("연결이 끊기면 끝난다", p.wait(8) == 0, p.returncode)
except subprocess.TimeoutExpired:
    p.kill()
    ok("연결이 끊기면 끝난다", False)
sys.exit(1 if failed else 0)
