using System.Diagnostics;
using System.Text;
using MikaEngine.Tester;

namespace MikaEngine.Cli;

/// 엔진 프로그램을 불러 검사하고, 돌려 보고, 만든다
sealed class Engine
{
    public static readonly string Home = FindRoot();
    public readonly string Root = Home;
    readonly string exe;
    public string Work => Environment.GetEnvironmentVariable("MIKA_CLI_HOME") is { Length: > 0 } set ? set : Path.Combine(Root, @".mika\cli");

    public Engine()
    {
        // 개발 중에는 bin\editor.exe가 더 새것일 수 있다
        exe = new[] { "Mika Engine.exe", @"bin\editor.exe" }.Select(f => Path.Combine(Root, f)).Where(File.Exists).OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault()
            ?? throw new InvalidOperationException("Mika Engine.exe가 없어요. tools\\build.ps1로 먼저 만들어 주세요.");
        Directory.CreateDirectory(Work);
        foreach (string old in Directory.GetFiles(Work, "play-*.exe")) try { File.Delete(old); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
    static string FindRoot()
    {
        foreach (string from in new[] { Path.GetDirectoryName(Environment.ProcessPath)!, AppContext.BaseDirectory, Environment.CurrentDirectory })
            for (var d = new DirectoryInfo(from); d != null; d = d.Parent)
                if (File.Exists(Path.Combine(d.FullName, @"src\MikaEngine.mika"))) return d.FullName;
        throw new InvalidOperationException("엔진 폴더를 찾을 수 없어요. Mika Engine 폴더 안에 두고 실행해 주세요.");
    }

    public static async Task<(int Code, string Text)> Run(string file, string folder, int seconds, CancellationToken stop, Dictionary<string, string>? env, params string[] args)
    {
        var info = new ProcessStartInfo(file) { WorkingDirectory = folder, UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8 };
        foreach (string a in args) info.ArgumentList.Add(a);
        if (env != null) foreach (var (k, v) in env) info.Environment[k] = v;
        using var p = Process.Start(info)!;
        p.StandardInput.Close();
        var (a1, a2) = (Take(p.StandardOutput), Take(p.StandardError));
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(stop);
        limit.CancelAfter(TimeSpan.FromSeconds(seconds));
        try { await p.WaitForExitAsync(limit.Token); }
        catch (OperationCanceledException)
        {
            try { p.Kill(true); } catch (InvalidOperationException) { }
            stop.ThrowIfCancellationRequested();
            return (-1, $"{seconds}초 안에 끝나지 않아서 멈췄어요. 끝나지 않는 반복이 있는지 보세요");
        }
        return (p.ExitCode, ((await a1) + (await a2)).Replace("\r", "").Trim());
    }

    const int mostText = 8_000_000;
    /// 프로그램이 낸 글. 끝없이 쏟아 내도 메모리를 다 쓰지 않게 앞부분만 간직하고 나머지는 흘려보낸다
    static async Task<string> Take(StreamReader from)
    {
        var all = new StringBuilder();
        var part = new char[16384];
        for (int n; (n = await from.ReadAsync(part)) > 0;)
            if (all.Length < mostText) all.Append(part, 0, n);
        return all.ToString();
    }

    /// 프로젝트 형식과 블록 설명서
    public async Task<string> Guide() => guide != "" ? guide : guide = (await Run(exe, Root, 20, default, null, "--guide")).Text;
    string guide = "";
    public async Task New(string folder, string name, bool space)
    {
        var (code, text) = await Run(exe, Root, 20, default, null, space ? ["--new", folder, name, "3d"] : ["--new", folder, name]);
        if (code != 0) throw new InvalidOperationException("프로젝트를 만들지 못했어요. " + text);
        Directory.CreateDirectory(Path.Combine(folder, "sources"));
    }
    string passed = "";      // 마지막으로 검사를 통과한 게임의 내용
    /// 새 파일을 장면에 넣고 검사한다. 문제가 없으면 빈 목록
    public async Task<List<string>> Check(Workspace w, CancellationToken stop)
    {
        // 문제없이 검사한 뒤 아무것도 바뀌지 않았으면 다시 컴파일하지 않는다
        if (passed != "" && passed == w.Stamp()) { w.Dirty = false; return []; }
        var (code, text) = await Run(exe, Root, 200, stop, null, "--sync", w.Folder);
        w.Dirty = false;
        passed = code == 0 ? w.Stamp() : "";
        return code == 0 ? [] : [.. text.Split('\n').Where(l => l.Trim() != "")];
    }
    /// 컴퓨터의 파일이나 프로그램을 다룰 수 있는 코드가 있는 곳. 게임을 켜기 전에 사람에게 묻는 데 쓴다
    public async Task<List<string>> Risks(Workspace w, CancellationToken stop)
    {
        var (code, text) = await Run(exe, Root, 20, stop, null, "--risks", w.Folder);
        // 살펴보지 못했으면 안전하다고 하지 않는다
        return code == 0 ? [] : text == "" ? ["코드를 살펴보지 못했어요"] : [.. text.Split('\n')];
    }
    /// 창 없이 돌려 본 상태. 블록만 쓴 게임은 바로 돌리고, 코드가 있는 게임은 컴파일해서 돌려야 하므로 null
    public async Task<string?> Simulate(Workspace w, int seconds, string input, CancellationToken stop)
    {
        var (code, text) = await Run(exe, Root, 120, stop, null, "--run", w.Folder, seconds.ToString(), input);
        if (code != 0) return text.StartsWith("컴파일해야 하는 게임") ? null : throw new ToolError(text);
        return Short(text);
    }
    /// DB 표를 보거나 고친다. request는 db 도구가 받은 것 그대로다
    public async Task<string> Database(Workspace w, string request, CancellationToken stop)
    {
        Directory.CreateDirectory(Work);
        string file = Path.Combine(Work, $"db-{Environment.ProcessId}.json");
        File.WriteAllText(file, request, new System.Text.UTF8Encoding(false));
        try
        {
            var (code, text) = await Run(exe, Root, 60, stop, null, "--db", w.Folder, file);
            return code == 0 ? Short(text) : throw new ToolError(text.Trim() == "" ? "DB를 다루지 못했어요" : text);
        }
        finally { File.Delete(file); }
    }
    static string Short(string text) => text.Length > 24000 ? text[..12000] + "\n... (가운데 생략) ...\n" + text[^12000..] : text;

    string probed = "", probe = "";     // 돌려 보려고 컴파일해 둔 게임의 내용과 그 폴더
    /// 게임을 컴파일해 보이지 않는 데스크톱에서 정해진 입력으로 빠르게 돌린다. 1초마다의 상태와, shots(초)마다의 화면을 PNG로 돌려준다.
    /// 진짜 게임과 저장 파일은 바뀌지 않게 사본으로 한다
    public Task<(string Text, List<byte[]> Shots)> Probe(Workspace w, int seconds, string input, double[] shots, CancellationToken stop) => Task.Run(async () =>
    {
        // 명령줄에 그대로 들어가므로 입력에 쓰는 글자만 받는다
        if (input.Any(c => !char.IsLetterOrDigit(c) && !" ,:@.-".Contains(c))) throw new ToolError("입력은 right@0-2,space@1,click:0:-50@1.5 처럼 써 주세요");
        string now = w.Stamp();
        // 게임 폴더에 든 DLL이 불려 오지 않게 실행 파일은 게임 사본 바깥의 빈 폴더에 두고 거기서 켠다
        string game = Path.Combine(probe, "run", "game.exe");
        if (now != probed || !File.Exists(game))
        {
            // 남이 고쳐 둔 main.mika가 아니라 엔진이 새로 쓴 것만 컴파일한다
            if (await Check(w, stop) is { Count: > 0 } bad) throw new ToolError("먼저 고칠 문제가 있어요:\n" + string.Join("\n", bad.Take(10)));
            var files = w.Files();
            now = w.Stamp();
            Forget();
            probe = Path.Combine(Path.GetTempPath(), "mika-look-" + Guid.NewGuid().ToString("N")[..8]);
            string to = Path.Combine(probe, "game");
            game = Path.Combine(probe, "run", "game.exe");
            Directory.CreateDirectory(Path.GetDirectoryName(game)!);
            HiddenDesktop.Open(probe);
            Copy(w.Folder, to);
            File.WriteAllText(Path.Combine(to, "main.mika"), Peek(files.GetValueOrDefault("main.mika", ""), files.GetValueOrDefault("project.mika", "")));
            var (code, said) = await Run(Mika, to, 200, stop, new() { ["MIKA_PATH"] = Path.Combine(Root, "src"), ["CCC_OVERRIDE_OPTIONS"] = "", ["NoDefaultCurrentDirectoryInExePath"] = "1" }, "build", "main.mika", "-o", @"..\run\game.exe");
            if (code != 0) throw new ToolError("게임을 컴파일하지 못했어요. check로 문제를 먼저 확인하세요\n" + said);
            probed = now;
        }
        string run = Path.Combine(probe, "run");
        foreach (string old in Directory.GetFiles(run, "shot*.*")) File.Delete(old);
        File.Delete(Path.Combine(probe, "game", "save.txt"));       // 늘 처음 하는 사람처럼 시작한다
        string when = string.Join(",", shots.Select(s => s.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)));
        using var desktop = new HiddenDesktop(true);
        using var child = desktop.Start(game, $"--folder ../game --probe {seconds} --keys \"{input} \" --shots \"{when} \" --at shot", run);
        using var kill = stop.Register(child.Kill);
        var read = Take(child.Output);
        int limit = 60 + seconds * 3;
        if (await Task.WhenAny(read, Task.Delay(limit * 1000, stop)) != read)
        {
            child.Kill();
            stop.ThrowIfCancellationRequested();
            throw new ToolError($"{limit}초 안에 끝나지 않아서 멈췄어요. 끝나지 않는 반복이 있거나 한 틱에 하는 일이 너무 많아요");
        }
        stop.ThrowIfCancellationRequested();
        child.Wait(3000);
        string text = (await read).Replace("\r", "").Trim();
        if (child.ExitCode != 0) text += $"\n문제: 게임이 오류로 꺼졌어요 (코드 {child.ExitCode})";
        var all = new List<byte[]>();
        for (int i = 1; i <= shots.Length; i++)
        {
            string at = Path.Combine(run, $"shot{i}");
            if (!File.Exists(at + ".txt")) continue;
            // 게임이 쓴 파일이라 적힌 크기를 그대로 믿지 않는다
            var raw = new FileInfo(at + ".raw");
            if (File.ReadLines(at + ".txt").FirstOrDefault()?.Split(' ') is not [var a, var b] || !int.TryParse(a, out int wide) || !int.TryParse(b, out int high)
                || wide is < 1 or > 16384 || high is < 1 or > 16384 || !raw.Exists || raw.Length != (long)wide * high * 4 || raw.Length > 600_000_000) throw new ToolError("화면을 읽지 못했어요");
            all.Add(Png(File.ReadAllBytes(raw.FullName), wide, high));
        }
        return (Short(text), all);
    }, stop);
    /// 돌려 보려고 만든 사본을 치운다
    public void Forget()
    {
        if (probe != "") Clear(probe);
        (probed, probe) = ("", "");
    }
    readonly string aside = Path.Combine(Path.GetTempPath(), "mika-plan-" + Guid.NewGuid().ToString("N")[..8]);
    /// 진짜 게임은 그대로 두고 검사하고 돌려 볼 사본
    public Workspace Aside(Workspace w)
    {
        string to = Path.Combine(aside, w.Name);
        Clear(aside);
        Copy(w.Folder, to);
        return new Workspace(to) { Dirty = w.Dirty };
    }
    static void Clear(string folder)
    {
        for (int i = 0; i < 20 && Directory.Exists(folder); i++)
            try { Directory.Delete(folder, true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Thread.Sleep(100); }
    }
    /// 이 프로그램이 끝날 때 사본을 모두 치운다
    public void Sweep() { Forget(); Clear(aside); }
    /// 상태에 게임 변수도 찍히도록 사본의 main.mika에 함수를 하나 더한다
    static string Peek(string main, string project)
    {
        var say = new StringBuilder("\"\"");
        foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(project, @"^        (float|string|bool|list<\w+>|dict<\w+:\w+>) this\.(\w+) = ", System.Text.RegularExpressions.RegexOptions.Multiline).Take(60))
        {
            string name = m.Groups[2].Value, kind = m.Groups[1].Value, value = "this.vars." + name;
            say.Append($" + \" {name}=\" + " + (kind == "float" ? $"MikaEngine.shortNumber({value})" : kind == "string" ? $"MikaEngine.shortText({value})" : kind == "bool" ? $"({value} ? \"true\" : \"false\")" : $"\"[\" + {value}.len() + \"개]\""));
        }
        return main.Replace("\r", "").Replace("    function first() -> string", $"    function peek() -> string {{ return {say} }}\n    function first() -> string");
    }
    /// 게임을 몇 초 돌린 뒤의 화면
    public async Task<byte[]> Look(Workspace w, double seconds, string input, CancellationToken stop)
    {
        var (text, shots) = await Probe(w, (int)Math.Ceiling(seconds), input, [seconds], stop);
        return shots.Count > 0 ? shots[0] : throw new ToolError("화면이 나오지 않았어요\n" + text);
    }
    /// 게임 폴더의 db는 서버의 진짜 저장소라서 사본에 넣지 않는다. 켜져 있으면 잠겨 있기도 하다
    static void Copy(string from, string to, bool top = true)
    {
        Directory.CreateDirectory(to);
        // 바깥으로 이어진 바로 가기는 따라가지 않는다. 제 폴더를 가리키면 끝나지도 않는다
        foreach (string f in Directory.GetFiles(from)) if (!Workspace.Linked(f)) File.Copy(f, Path.Combine(to, Path.GetFileName(f)));
        foreach (string d in Directory.GetDirectories(from)) if (!Workspace.Linked(d) && !(top && Path.GetFileName(d).Equals("db", StringComparison.OrdinalIgnoreCase))) Copy(d, Path.Combine(to, Path.GetFileName(d)), false);
    }
    /// 아래 줄부터 BGRA로 온 화면을 PNG로. 큰 모니터의 배율로 커진 것은 줄인다
    byte[] Png(byte[] raw, int width, int height)
    {
        // Art도 BGRA로 다룬다. 줄 순서만 뒤집고 불투명하게 한다
        var all = new byte[width * height * 4];
        for (int y = 0; y < height; y++) Array.Copy(raw, (height - 1 - y) * width * 4, all, y * width * 4, width * 4);
        for (int i = 3; i < all.Length; i += 4) all[i] = 255;
        (all, width, height) = Art.Shrink(all, width, height, 1024, false);
        string file = Path.Combine(Work, $"shot-{Environment.ProcessId}.png");
        try { Art.Save(file, all, width, height); return File.ReadAllBytes(file); }
        finally { File.Delete(file); }
    }

    // ---- 사람이 쓰는 명령 ----
    string Mika => new[] { Path.Combine(Root, @"compiler\bin\mika.exe") }.FirstOrDefault(File.Exists) ?? OnPath("mika.exe") ?? Path.Combine(Root, @"..\mika\build\mika.exe");
    public static string? OnPath(string name) => (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';').Where(d => d.Trim() != "").Select(d => Path.Combine(d.Trim(), name)).FirstOrDefault(File.Exists);

    async Task Compile(Workspace w, string to, CancellationToken stop)
    {
        var bad = await Check(w, stop);
        if (bad.Count > 0) throw new ToolError(string.Join("\n", bad));
        var (code, text) = await Run(Mika, w.Folder, 200, stop, new() { ["MIKA_PATH"] = Path.Combine(Root, "src"), ["CCC_OVERRIDE_OPTIONS"] = "", ["NoDefaultCurrentDirectoryInExePath"] = "1" }, "build", "main.mika", "-o", to);
        File.Delete(Path.Combine(w.Folder, "main.o"));
        if (code != 0) throw new ToolError(text);
        // 콘솔 창 없이 열리는 프로그램으로 바꾼다
        var b = File.ReadAllBytes(to);
        b[BitConverter.ToInt32(b, 0x3c) + 92] = 2;
        File.WriteAllBytes(to, b);
    }
    string playLog = "";
    public async Task Play(Workspace w, CancellationToken stop)
    {
        string id = Guid.NewGuid().ToString("N")[..8], game = Path.Combine(Work, $"play-{id}.exe");
        await Compile(w, game, stop);
        playLog = Path.Combine(Work, "play.log");
        File.WriteAllText(playLog, "");
        var info = new ProcessStartInfo(game) { WorkingDirectory = Root, UseShellExecute = false };
        foreach (string a in new[] { "--folder", w.Folder, "--log", playLog }) info.ArgumentList.Add(a);
        Stop();
        playing = Process.Start(info);
    }
    Process? playing;
    /// 켜 둔 게임을 끈다. 켜 둔 것이 없으면 false
    public bool Stop()
    {
        bool on = playing is { HasExited: false };
        if (on) { playing!.Kill(true); playing.WaitForExit(3000); }
        playing?.Dispose();
        playing = null;
        return on;
    }
    /// 사람이 게임을 해 보는 동안 난 문제. 한 번 읽으면 비운다
    public List<string> PlayProblems()
    {
        if (playLog == "" || !File.Exists(playLog)) return [];
        try
        {
            var bad = File.ReadAllLines(playLog).Where(l => l.StartsWith("[문제] ")).Distinct().Take(10).ToList();
            if (bad.Count > 0) playLog = "";
            return bad;
        }
        catch (IOException) { return []; }
    }
    public async Task<string> Export(Workspace w, CancellationToken stop)
    {
        string dir = Path.Combine(Root, "export", w.Name);
        Directory.CreateDirectory(dir);
        string to = Path.Combine(dir, w.Name + ".exe");
        await Compile(w, to, stop);
        string sources = Path.Combine(w.Folder, "sources");
        if (Directory.Exists(sources) && !Workspace.Linked(sources))
            foreach (string f in Directory.GetFiles(sources).Where(f => !Workspace.Linked(f))) { Directory.CreateDirectory(Path.Combine(dir, "sources")); File.Copy(f, Path.Combine(dir, "sources", Path.GetFileName(f)), true); }
        // 소리 파일을 트는 프로그램. 소리를 쓰는 게임에만 넣는다
        if (w.Pictures().Any(p => p.Sound) && File.Exists(Path.Combine(Root, @"bin\mikasound.exe"))) File.Copy(Path.Combine(Root, @"bin\mikasound.exe"), Path.Combine(dir, "mikasound.exe"), true);
        return to;
    }
    public void OpenEditor(Workspace w)
    {
        var info = new ProcessStartInfo(exe) { WorkingDirectory = Root, UseShellExecute = false };
        string near = Path.GetRelativePath(Root, w.Folder);
        info.ArgumentList.Add((near.StartsWith("..") || Path.IsPathRooted(near) ? w.Folder : near).Replace('\\', '/'));
        Process.Start(info)?.Dispose();
    }
}
