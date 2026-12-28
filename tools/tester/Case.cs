using System.IO;

namespace MikaEngine.Tester;

/// 시험 하나. Script가 있으면 편집기를 눌러 보는 화면 시험이고, 없으면 글로 결과를 내는 프로그램이다.
sealed record Case(string Id, string Name, string? Script, string Sample, string Exe, string Args, bool Alone)
{
    static readonly Dictionary<string, string> names = new()
    {
        ["basic"] = "편집기 기본", ["code"] = "블록과 코드", ["more"] = "고치기와 빌드", ["hangul"] = "한글 조합", ["tree"] = "그룹과 블록 끌기",
        ["embed"] = "무대에 끼워 실행", ["free"] = "블록 자유 배치", ["toss"] = "블록 마구 끌기", ["menu"] = "메뉴와 설정", ["import"] = "오브젝트 가져오기",
        ["keys"] = "단축키와 소스", ["sound"] = "소리 파일", ["value"] = "값 블록과 함수", ["mika"] = "Mika 문법 블록", ["ai"] = "AI", ["again"] = "다시 실행", ["zone"] = "영역 확대와 계층", ["workspace"] = "작업 공간",
        ["dock"] = "창 배치", ["blocks"] = "블록 목록의 폭", ["server"] = "서버 프로젝트", ["place"] = "프로젝트 폴더", ["float"] = "별도 창", ["light"] = "재질과 입자, 내보내기",
    };

    /// 편집기를 껐다가 같은 폴더에서 다시 켜서 이어 할 시험: tests\then_<이름>_2.txt, _3.txt ...
    public IEnumerable<string> Then =>
        Script == null ? [] : Enumerable.Range(2, 98).Select(n => Path.Combine(Path.GetDirectoryName(Script)!, $"then_{Id}_{n}.txt")).TakeWhile(File.Exists);

    /// 여러 번 돌릴 때 두 번째부터는 화면 시험만 한다. 컴파일 시험은 같은 중간 파일을 써서 겹치면 안 된다
    public static List<Run> Repeat(List<Case> cases, int times) =>
        [.. Enumerable.Range(1, times).SelectMany(n => cases.Where(c => n == 1 || c.Script != null).Select(c => new Run(c, n)))];

    /// 화면 시험은 tests\ui_*.txt 를 모두 찾아 쓴다. 파일을 더하면 시험도 는다.
    public static List<Case> All(string root)
    {
        var all = new List<Case>
        {
            // 속도를 재므로 다른 시험과 겹치지 않게 맨 먼저 혼자 돈다
            new("engine", "실행기", null, "", Path.Combine(root, @"bin\engine_test.exe"), "", true),
            new("physics", "물리", null, "", Path.Combine(root, @"bin\physics_test.exe"), "", true),
            new("net", "통신", null, "", Path.Combine(root, @"bin\net_test.exe"), "", true),
            new("math", "수학", null, "", Path.Combine(root, @"bin\math_test.exe"), "", true),
            new("terrain", "지형", null, "", Path.Combine(root, @"bin\terrain_test.exe"), "", true),
        };
        foreach (string file in Directory.GetFiles(Path.Combine(root, "tests"), "ui_*.txt").Order())
        {
            string id = Path.GetFileNameWithoutExtension(file)[3..];
            string sample = id == "mika" ? @"tests\language" : id == "light" ? @"samples\3D 빛과 입자" : @"samples\점프 게임";
            all.Add(new(id, names.GetValueOrDefault(id, id), file, sample, "", "", false));
        }
        string bash = @"C:\Program Files\Git\bin\bash.exe";
        if (File.Exists(bash)) all.Add(new("parity", "즉시 실행 = exe", null, "", bash, "tests/parity.sh bin/engine_test.exe \"{temp}\"", false));
        string? python = (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';').Where(d => d != "" && !d.Contains("WindowsApps")).Select(d => Path.Combine(d, "python.exe")).FirstOrDefault(File.Exists);
        if (python != null && File.Exists(Path.Combine(root, @"bin\cli\mikaengine.exe"))) all.Add(new("cli", "대화형 AI", null, "", python, "tests/cli_test.py \"{temp}\" --play", false));
        if (python != null && File.Exists(Path.Combine(root, @"bin\cli\mikaengine.exe"))) all.Add(new("pane", "엔진 안 터미널", null, "", python, "tests/pane_test.py \"{temp}\"", false));
        if (python != null && File.Exists(Path.Combine(root, @"bin\mikasound.exe"))) all.Add(new("player", "소리 재생기", null, "", python, "tests/sound_test.py \"{temp}\"", false));
        if (python != null) all.Add(new("security", "보안", null, "", python, "tests/security_test.py \"{temp}\"", false));
        return all;
    }

    /// exe가 있는 곳에서 위로 올라가며 엔진 폴더를 찾는다
    public static string FindRoot()
    {
        foreach (string from in new[] { AppContext.BaseDirectory, Environment.CurrentDirectory })
            for (var d = new DirectoryInfo(from); d != null; d = d.Parent)
                if (File.Exists(Path.Combine(d.FullName, @"src\main.mika")) && Directory.Exists(Path.Combine(d.FullName, "tests"))) return d.FullName;
        throw new InvalidOperationException("엔진 폴더를 찾을 수 없어요. Mika Engine 폴더 안에서 실행해 주세요.");
    }
}
