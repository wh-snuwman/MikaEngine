# 남이 만든 게임이 검사를 빠져나가거나 폴더 밖에 파일을 풀지 못하는지 본다.  python tests/security_test.py 임시폴더
# 게임을 컴파일하거나 켜지 않고, 임시 폴더에 만든 해롭지 않은 파일만 쓴다
import os, shutil, struct, subprocess, sys, zipfile

root, temp = os.path.dirname(os.path.dirname(os.path.abspath(__file__))), os.path.abspath(sys.argv[1])
sys.stdout.reconfigure(encoding="utf-8")
editor, bad = os.path.join(root, "bin", "editor.exe"), 0
def ok(name, cond, more=""):
    global bad
    bad += not cond
    print(("ok    " if cond else "FAIL  ") + name + ("" if cond else f"  {more}"))

def risks(name, files):
    at = os.path.join(temp, "risk", name)
    for path, text in files.items():
        os.makedirs(os.path.dirname(os.path.join(at, path)), exist_ok=True)
        open(os.path.join(at, path), "wb").write(text.encode() if isinstance(text, str) else text)
    p = subprocess.run([editor, "--risks", at], cwd=root, capture_output=True, encoding="utf-8", errors="replace", timeout=20)
    return p.returncode, p.stdout.strip()

# 검사가 놓치면 컴파일된 게임이 사람 모르게 컴퓨터를 건드린다
for name, text in {
    "엔진 안의 함수": 'import MikaEngine\nWinExec("cmd", 0)\n',
    "컴파일러 안의 함수": 'mikaOsRun("cmd")\n',
    "모듈을 붙인 이름": 'import MikaEngine\nsound__launch("cmd")\n',
    "NUL 뒤": b'// \x00\nos.run("cmd")\n',
    "json 저장": 'import json\njson.save("../x.bat", json.parse("{}")) else false\n',
    "기록 파일": 'import MikaEngine\ngame.logPath = "../x.bat"\n',
}.items():
    code, said = risks(name, {"project.mika": text})
    ok("위험한 코드를 찾는다: " + name, code == 1 and said, (code, said))
code, said = risks("깊은 폴더", {"/".join(["d"] * 12) + "/a.mika": "// x\n"})
ok("너무 깊으면 안전하다고 하지 않는다", code == 1 and said, (code, said))
code, said = risks("보통 게임", {"project.mika": 'import MikaEngine\nimport json\nany d = json.parse("{}")\n', "별.mika": "// 별\n"})
ok("보통 게임은 그냥 지나간다", code == 0 and not said, (code, said))
p = subprocess.run([editor, "--risks", os.path.join(temp, "없는 곳")], cwd=root, capture_output=True, timeout=20)
ok("없는 폴더는 안전하다고 하지 않는다", p.returncode == 1 and p.stdout.strip(), p)

# main.mika는 엔진이 쓴 줄만 믿는다. 풀어 놓고 저장하기 전에 build.bat을 켜면 그대로 컴파일된다
mine = 'import MikaEngine\nimport project\nimport "scenes/게임/_scene.mika" as scene1\n\nMikaEngine.run(Main())\n'
code, said = risks("보통 main", {"main.mika": mine})
ok("엔진이 쓴 main.mika는 지나간다", code == 0 and not said, (code, said))
for name, line in {"실행": 'os.run("cmd")', "바깥 장면": 'import "scenes/../../x/_scene.mika" as scene2', "덧붙인 줄": 'import "scenes/게임/_scene.mika" as scene2; os.run("cmd")'}.items():
    code, said = risks("나쁜 main " + name, {"main.mika": mine + line + "\n"})
    ok("고친 main.mika를 찾는다: " + name, code == 1 and "main.mika" in said, (code, said))

# 읽지 못하는 파일이 있어도 맞추기(--sync)가 그 파일을 비우거나 장면에서 오브젝트를 빼지 않는다
for name, path, data in (("오브젝트", "scenes/게임/별.mika", b"// \x00\nclass Star {}\n"), ("빈 장면", "scenes/게임/_scene.mika", b"")):
    at = os.path.join(temp, "sync " + name)
    shutil.copytree(os.path.join(root, "samples", "별 받기"), at)
    main = open(os.path.join(at, "main.mika"), "rb").read()
    open(os.path.join(at, path), "wb").write(data)
    p = subprocess.run([editor, "--sync", at], cwd=root, capture_output=True, encoding="utf-8", errors="replace", timeout=200)
    ok("읽지 못한 파일을 덮어쓰지 않는다: " + name, p.returncode == 1 and open(os.path.join(at, path), "rb").read() == data and open(os.path.join(at, "main.mika"), "rb").read().replace(b"\r", b"") == main.replace(b"\r", b""), p.stdout[-300:])

# 망가지거나 일부러 꼬아 둔 파일을 열어도 편집기가 꺼지거나 멈추지 않는다
start = 'import MikaEngine\nfrom project import Vars\n\nclass Star : MikaEngine.GameObject {\n    function init(Vars vars)'
rest = ' {\n        super.init("별", "star")\n        Vars this.vars = vars\n    }\n    function scripts() -> void {\n        this.onStart(function() -> void {\n'
deep = 20000
for name, text in {
    "겹친 만약": start + rest + "if (true) {\n" * deep + "}\n" * deep + "        })\n    }\n}\n",
    "겹친 글": start + rest + 'this.say("' + '${"' * deep + 'a' + '"}' * deep + '")\n        })\n    }\n}\n',
    "중괄호 없는 init": start + "\n}\n",
}.items():
    at = os.path.join(temp, "risk", "deep " + name)
    shutil.copytree(os.path.join(root, "samples", "별 받기"), at)
    path = os.path.join(at, "scenes", "게임", "별.mika")
    open(path, "w", encoding="utf-8", newline="").write(text)
    p = None
    try: p = subprocess.run([editor, "--sync", at], cwd=root, capture_output=True, encoding="utf-8", errors="replace", timeout=60)
    except subprocess.TimeoutExpired: pass
    ok("열다가 꺼지거나 멈추지 않는다: " + name, p and p.returncode == 1 and "번째 줄" in p.stdout, p and (hex(p.returncode & 0xffffffff), p.stdout[:200]))
    ok("원문을 지킨다: " + name, open(path, encoding="utf-8", newline="").read().replace("\r", "") == text)

# 장면 파일의 따옴표 하나가 안 닫혀도 다른 오브젝트를 잃지 않는다
at = os.path.join(temp, "risk", "quote")
shutil.copytree(os.path.join(root, "samples", "별 받기"), at)
path = os.path.join(at, "scenes", "게임", "_scene.mika")
text = open(path, encoding="utf-8", newline="").read()
names = [n for n in os.listdir(os.path.dirname(path)) if n != "_scene.mika"]
open(path, "w", encoding="utf-8", newline="").write(text.replace("o1.", "o1.`", 1))
subprocess.run([editor, "--sync", at], cwd=root, capture_output=True, timeout=60)
now = open(path, encoding="utf-8").read()
ok("망가진 장면 줄 뒤의 오브젝트를 지킨다", all(f'"{n}"' in now for n in names) and now.count(".add") == len(names) and "`" not in now, now[:600])

# 묶음 풀기
home = os.path.join(temp, "unpack")
os.makedirs(os.path.join(home, ".mika"), exist_ok=True)
def unpack(name, files, lie=0):
    pack = os.path.join(home, name + ".mikaproj")
    with zipfile.ZipFile(pack, "w", zipfile.ZIP_DEFLATED) as z:
        z.writestr("project.mika", "// x\n")
        for path, size in files.items():
            with z.open(path, "w", force_zip64=lie > 0) as f:
                for _ in range(size >> 20): f.write(bytes(1 << 20))
                f.write(bytes(size & 0xfffff))
    if lie:
        data = open(pack, "rb").read().replace(struct.pack("<Q", lie), struct.pack("<Q", 10)).replace(struct.pack("<I", lie), struct.pack("<I", 10))
        open(pack, "wb").write(data)
    open(os.path.join(home, ".mika", "t.txt"), "w", encoding="utf-8").write(f"{pack}\n{name}\n")
    was = set(os.listdir(home))
    p = subprocess.run(["powershell", "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", os.path.join(root, "src", "editor", "files.ps1"), "unpack", r".mika\t.txt", r".mika\t.out"], cwd=home, capture_output=True, timeout=100)
    return p.returncode, set(os.listdir(home)) - was
code, made = unpack("good", {"sources/a.png": 3_000_000, "scenes/게임/별.mika": 10, "run.exe": 10})
ok("보통 묶음을 푼다", code == 0 and os.path.getsize(os.path.join(home, "good", "sources", "a.png")) == 3_000_000 and os.path.exists(os.path.join(home, "good", "scenes", "게임", "별.mika")), (code, made))
ok("프로그램은 풀지 않는다", not os.path.exists(os.path.join(home, "good", "run.exe")))
for name, path in {"up": "../up.mika", "shy": "../shy\u00ad/evil.mika", "drive": "C:/mika-evil.mika"}.items():
    code, made = unpack(name, {path: 10})
    ok("폴더 밖에 풀지 않는다: " + name, code != 0 and not made and not os.path.exists("C:/mika-evil.mika"), (code, made))
size = 1100 << 20
code, made = unpack("bomb", {"sources/a.txt": size}, size)
ok("크기를 속인 묶음을 멈추고 치운다", code == 4 and not made, (code, made))

shutil.rmtree(os.path.join(temp, "risk"), ignore_errors=True)
shutil.rmtree(home, ignore_errors=True)
print("모두 통과" if not bad else f"실패 {bad}개")
sys.exit(1 if bad else 0)
