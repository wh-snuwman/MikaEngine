using System.Diagnostics;
using System.IO.Compression;
using System.Text;
using MikaEngine.Tester;

namespace MikaEngine.Cli;

/// 엔진 프로그램을 불러 검사하고, 돌려 보고, 만든다
sealed class Engine
{
    public readonly string Root = FindRoot();
    readonly string exe;
    public string Work => Environment.GetEnvironmentVariable("MIKA_CLI_HOME") is { Length: > 0 } set ? set : Path.Combine(Root, @".mika\cli");

    public Engine()
    {
        // 개발 중에는 bin\editor.exe가 더 새것일 수 있다
        exe = new[] { "Mika Engine.exe", @"bin\editor.exe" }.Select(f => Path.Combine(Root, f)).Where(File.Exists).OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault()
            ?? throw new InvalidOperationException("Mika Engine.exe가 없어요. build.ps1로 먼저 만들어 주세요.");
        Directory.CreateDirectory(Work);
        foreach (string old in Directory.GetFiles(Work, "play-*.exe")) try { File.Delete(old); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
    static string FindRoot()
    {
        foreach (string from in new[] { AppContext.BaseDirectory, Environment.CurrentDirectory })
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
        var (a1, a2) = (p.StandardOutput.ReadToEndAsync(CancellationToken.None), p.StandardError.ReadToEndAsync(CancellationToken.None));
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

    /// 프로젝트 형식과 블록 설명서
    public async Task<string> Guide() => guide != "" ? guide : guide = (await Run(exe, Root, 20, default, null, "--guide")).Text;
    string guide = "";
    public async Task New(string folder, string name)
    {
        var (code, text) = await Run(exe, Root, 20, default, null, "--new", folder, name);
        if (code != 0) throw new InvalidOperationException("프로젝트를 만들지 못했어요. " + text);
        Directory.CreateDirectory(Path.Combine(folder, "sources"));
    }
    /// 새 파일을 장면에 넣고 검사한다. 문제가 없으면 빈 목록
    public async Task<List<string>> Check(Workspace w, CancellationToken stop)
    {
        var (code, text) = await Run(exe, Root, 200, stop, null, "--sync", w.Folder);
        w.Dirty = false;
        return code == 0 ? [] : [.. text.Split('\n').Where(l => l.Trim() != "")];
    }
    /// 컴퓨터의 파일이나 프로그램을 다룰 수 있는 코드가 있는 곳. 게임을 켜기 전에 사람에게 묻는 데 쓴다
    public async Task<List<string>> Risks(Workspace w, CancellationToken stop)
    {
        var (code, text) = await Run(exe, Root, 20, stop, null, "--risks", w.Folder);
        // 살펴보지 못했으면 안전하다고 하지 않는다
        return code == 0 ? [] : text == "" ? ["코드를 살펴보지 못했어요"] : [.. text.Split('\n')];
    }
    public async Task<string> Simulate(Workspace w, int seconds, string input, CancellationToken stop)
    {
        var (code, text) = await Run(exe, Root, 60, stop, null, "--run", w.Folder, seconds.ToString(), input);
        if (code != 0) throw new ToolError(text);
        return text.Length > 24000 ? text[..12000] + "\n... (가운데 생략) ...\n" + text[^12000..] : text;
    }

    /// 보이지 않는 데스크톱에서 게임을 돌리고 그때의 화면을 PNG로 가져온다
    public Task<byte[]> Look(Workspace w, double seconds, string[] keys, CancellationToken stop) => Task.Run(() =>
    {
        string temp = Path.Combine(Path.GetTempPath(), "mika-look-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            // 편집기가 저장하더라도 진짜 게임은 바뀌지 않게 사본으로 돌린다
            Copy(Path.Combine(Root, "src"), Path.Combine(temp, "src"));
            Copy(w.Folder, Path.Combine(temp, @"projects\t"));
            Directory.CreateDirectory(Path.Combine(temp, ".mika"));
            File.WriteAllLines(Path.Combine(temp, "look.txt"), ["wait 10", "play", "until playing yes", "big", .. keys.Select(k => "hold " + k), $"wait {(int)(seconds * 60)}", "shot look"]);
            using var desktop = new HiddenDesktop();
            using var child = desktop.Start(exe, "projects/t --test look.txt", temp, new Dictionary<string, string> { ["MIKA_VIEW"] = "1" });
            _ = Task.Run(() => { try { while (child.Output.ReadLine() != null) { } } catch (Exception e) when (e is IOException or ObjectDisposedException) { } }, CancellationToken.None);
            string flag = Path.Combine(temp, @".mika\shot.txt");
            var clock = Stopwatch.StartNew();
            while (!File.Exists(flag))
            {
                stop.ThrowIfCancellationRequested();
                if (child.Wait(50)) throw new ToolError("게임을 켜지 못했어요. check로 문제를 먼저 확인하세요");
                if (clock.Elapsed.TotalSeconds > seconds + 40) throw new ToolError("화면이 나오지 않았어요");
            }
            var size = File.ReadAllText(Path.Combine(temp, @".mika\view.txt")).Split(' ');
            int width = int.Parse(size[0]), height = int.Parse(size[1]);
            int left = Math.Clamp(int.Parse(size[3]), 0, width - 1), top = Math.Clamp(int.Parse(size[4]), 0, height - 1);
            byte[] raw;
            using (var f = new FileStream(Path.Combine(temp, @".mika\view.raw"), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) { raw = new byte[width * height * 4]; f.ReadExactly(raw); }
            // 메뉴와 상태 줄을 뺀 무대만
            return Png(raw, width, height, left, top, Math.Clamp(int.Parse(size[5]), 1, width - left), Math.Clamp(int.Parse(size[6]), 1, height - top));
        }
        finally
        {
            for (int i = 0; i < 20 && Directory.Exists(temp); i++)
                try { Directory.Delete(temp, true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Thread.Sleep(100); }
        }
    }, stop);
    static void Copy(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (string f in Directory.GetFiles(from)) File.Copy(f, Path.Combine(to, Path.GetFileName(f)));
        foreach (string d in Directory.GetDirectories(from)) Copy(d, Path.Combine(to, Path.GetFileName(d)));
    }
    // raw는 아래 줄부터 BGRA
    static byte[] Png(byte[] raw, int width, int height, int left, int top, int cols, int rows)
    {
        var lines = new byte[rows * (cols * 3 + 1)];
        int at = 0;
        for (int y = top; y < top + rows; y++)
        {
            lines[at++] = 0;
            int from = ((height - 1 - y) * width + left) * 4;
            for (int x = 0; x < cols; x++, from += 4) { lines[at++] = raw[from + 2]; lines[at++] = raw[from + 1]; lines[at++] = raw[from]; }
        }
        var packed = new MemoryStream();
        using (var z = new ZLibStream(packed, CompressionLevel.Optimal, true)) z.Write(lines);
        var png = new MemoryStream();
        png.Write([0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a]);
        Chunk("IHDR", [.. Big(cols), .. Big(rows), 8, 2, 0, 0, 0]);
        Chunk("IDAT", packed.ToArray());
        Chunk("IEND", []);
        return png.ToArray();
        void Chunk(string name, byte[] data)
        {
            byte[] body = [.. Encoding.ASCII.GetBytes(name), .. data];
            uint crc = 0xffffffff;
            foreach (byte b in body) { crc ^= b; for (int i = 0; i < 8; i++) crc = (crc >> 1) ^ ((crc & 1) != 0 ? 0xedb88320 : 0); }
            png.Write(Big(data.Length)); png.Write(body); png.Write(Big((int)~crc));
        }
        static byte[] Big(int n) => [(byte)(n >> 24), (byte)(n >> 16), (byte)(n >> 8), (byte)n];
    }

    // ---- 사람이 쓰는 명령 ----
    string Mika => OnPath("mika.exe") ?? Path.Combine(Root, @"..\mika\build\mika.exe");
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
        if (Directory.Exists(sources))
            foreach (string f in Directory.GetFiles(sources)) { Directory.CreateDirectory(Path.Combine(dir, "sources")); File.Copy(f, Path.Combine(dir, "sources", Path.GetFileName(f)), true); }
        // 소리 파일을 트는 프로그램. 소리를 쓰는 게임에만 넣는다
        if (w.Pictures().Any(p => p.Sound) && File.Exists(Path.Combine(Root, @"bin\mikasound.exe"))) File.Copy(Path.Combine(Root, @"bin\mikasound.exe"), Path.Combine(dir, "mikasound.exe"), true);
        return to;
    }
    public void OpenEditor(Workspace w)
    {
        var info = new ProcessStartInfo(exe) { WorkingDirectory = Root, UseShellExecute = false };
        info.ArgumentList.Add(Path.GetRelativePath(Root, w.Folder).Replace('\\', '/'));
        Process.Start(info)?.Dispose();
    }
}
