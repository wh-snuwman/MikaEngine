using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;

namespace MikaEngine.Tester;

/// 여러 시험을 숨은 데스크톱에서 한꺼번에 돌린다
sealed class Runner(string root)
{
    public int Jobs = 64;              // 실제로는 메모리가 허락하는 만큼만 동시에 돈다
    public string Shots = "";               // 비어 있지 않으면 shot 명령의 화면을 이 폴더에 둔다
    public string Results => Path.Combine(root, @"bin\test-results");
    // 한꺼번에 켜면 서로 밀려 아무 화면도 안 나온다. 켜지는 중인 것은 이만큼만 두고, 첫 화면이 나오면 다음을 켠다
    readonly SemaphoreSlim starting = new(6);
    const int Full = 88;                    // 메모리가 이만큼(%) 차면 도는 것이 끝날 때까지 새로 켜지 않는다
    int live;
    public TimeSpan Limit = TimeSpan.FromSeconds(300);

    public async Task Go(IReadOnlyList<Run> runs, Action<Run> changed, CancellationToken stop)
    {
        using var desktop = new HiddenDesktop();
        string temp = Path.Combine(Path.GetTempPath(), "mikatest-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(temp);
        using var server = runs.Any(r => r.Test.Id == "ai") ? FakeAi() : null;
        // 진짜 Claude는 부르지 않는다
        var env = new Dictionary<string, string> { ["ANTHROPIC_BASE_URL"] = $"http://127.0.0.1:{port}", ["ANTHROPIC_API_KEY"] = "test-key", ["MIKA_AI_MODEL"] = "" };
        try
        {
            foreach (var run in runs.Where(r => r.Test.Alone)) await One(run, desktop, temp, env, changed, stop);
            using var seats = new SemaphoreSlim(Jobs);
            await Task.WhenAll(runs.Where(r => !r.Test.Alone).Select(async run =>
            {
                try { await seats.WaitAsync(stop); }
                catch (OperationCanceledException) { run.State = State.Stopped; changed(run); return; }
                try { await One(run, desktop, temp, env, changed, stop); }
                finally { seats.Release(); }
            }));
            // 컴퓨터가 한때 밀려서 시간을 넘긴 것일 수 있다. 그런 시험만 하나씩 혼자 한 번 더 돌린다
            foreach (var run in runs.Where(r => r.Late).ToList())
            {
                if (stop.IsCancellationRequested) break;
                run.Again();
                await One(run, desktop, temp + "-again", env, changed, stop);
            }
        }
        finally
        {
            if (server is { HasExited: false }) server.Kill();
            await Remove(temp);
            if (Directory.Exists(temp + "-again")) await Remove(temp + "-again");
        }
    }

    async Task One(Run run, HiddenDesktop desktop, string temp, Dictionary<string, string> shared, Action<Run> changed, CancellationToken stop)
    {
        bool held = false;
        try
        {
            await starting.WaitAsync(stop);
            held = true;
            while (live > 0 && Machine.Used() >= Full) await Task.Delay(500, stop);
        }
        catch (OperationCanceledException)
        {
            if (held) starting.Release();
            run.State = State.Stopped;
            changed(run);
            return;
        }
        void Started() { if (held) { held = false; starting.Release(); } }
        Interlocked.Increment(ref live);
        run.State = State.Running;
        run.Clock.Start();
        changed(run);
        try
        {
            string folder = Path.Combine(temp, run.FileName);
            string exe = run.Test.Exe, args = run.Test.Args.Replace("{temp}", folder), home = root;
            var env = new Dictionary<string, string>(shared);
            Directory.CreateDirectory(folder);
            if (run.Test.Script != null)
            {
                await Task.Run(() => Prepare(run.Test, folder), stop);
                (exe, args, home) = (Path.Combine(folder, @"bin\editor.exe"), $"projects/t --test \"{run.Test.Script}\"", folder);
                env["MIKA_VIEW"] = "1";
                env["CLAUDE_CONFIG_DIR"] = Path.Combine(folder, "claude");
            }
            string flag = Path.Combine(folder, @".mika\shot.txt");
            // 게임을 여러 번 빌드하는 시험은 오래 걸린다
            TimeSpan limit = run.Test.Id == "cli" ? Limit * 2 : Limit;
            bool late = false;
            int code = 0;
            // 이어 할 시험이 있으면 같은 폴더에서 편집기를 다시 켠다
            foreach (string command in new[] { args }.Concat(run.Test.Then.Select(t => $"projects/t --test \"{t}\"")))
            {
                using var child = desktop.Start(exe, command, home, env);
                var reading = Task.Run(() => { while (child.Output.ReadLine() is { } line) if (line != "") run.Add(line); }, CancellationToken.None);
                if (run.Test.Script == null) Started();
                long wait = 0;
                while (!child.Wait(0))
                {
                    if (stop.IsCancellationRequested || (late = run.Clock.Elapsed > limit)) { child.Kill(); break; }
                    if (File.Exists(flag)) Shoot(run, folder, flag);
                    if (Environment.TickCount64 > wait) { run.Pull(folder); wait = Environment.TickCount64 + 250; }
                    if (run.Stamp > 0) Started();
                    await Task.Delay(40, CancellationToken.None);
                }
                child.Wait(5000);
                // 물려받은 통로를 쥔 손자 프로그램이 남아 있어도 여기서 멈추지 않는다
                await Task.WhenAny(reading, Task.Delay(3000, CancellationToken.None));
                run.Pull(folder);
                code = child.ExitCode;
                if (late || code != 0 || stop.IsCancellationRequested) break;
            }
            if (late) run.Add($"시간 초과 ({limit.TotalSeconds:n0}초)");
            run.Late = late;
            run.State = stop.IsCancellationRequested ? State.Stopped : late || code != 0 ? State.Failed : State.Passed;
        }
        catch (OperationCanceledException) { run.State = State.Stopped; }
        catch (Exception e) { run.Add("시험을 돌리지 못했어요: " + e.Message); run.State = State.Failed; }
        run.Clock.Stop();
        Started();
        Interlocked.Decrement(ref live);
        if (run.State == State.Failed)
        {
            Directory.CreateDirectory(Results);
            File.WriteAllLines(Path.Combine(Results, run.FileName + ".txt"), run.Log);
            run.Save(Path.Combine(Results, run.FileName + ".png"));
        }
        changed(run);
    }

    // 편집기는 shot.txt가 지워질 때까지 멈춰서 기다린다
    void Shoot(Run run, string folder, string flag)
    {
        try
        {
            string name = File.ReadAllText(flag).Trim();
            run.Pull(folder);
            if (Shots != "") run.Save(Path.Combine(Shots, name + ".png"));
            File.Delete(flag);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }   // 아직 쓰는 중이면 다음 번에
    }
    // 시험용 프로젝트를 임시 폴더에 복사해서 쓰므로 만든 게임은 건드리지 않는다
    void Prepare(Case test, string folder)
    {
        Copy(Path.Combine(root, "samples"), Path.Combine(folder, "samples"));
        Copy(Path.Combine(root, "src"), Path.Combine(folder, "src"));
        Copy(Path.Combine(root, @"tests\files"), Path.Combine(folder, @"tests\files"));
        Copy(Path.Combine(root, test.Sample), Path.Combine(folder, @"projects\t"));
        Directory.CreateDirectory(Path.Combine(folder, "bin"));
        File.Copy(Path.Combine(root, @"bin\editor.exe"), Path.Combine(folder, @"bin\editor.exe"));
        // 엔진 안의 터미널이 쓴다
        string cli = Path.Combine(root, @"bin\cli\mikaengine.exe");
        if (File.Exists(cli)) File.Copy(cli, Path.Combine(folder, "Mika Engine CLI.exe"));
    }
    static void Copy(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (string f in Directory.GetFiles(from)) File.Copy(f, Path.Combine(to, Path.GetFileName(f)));
        foreach (string d in Directory.GetDirectories(from)) Copy(d, Path.Combine(to, Path.GetFileName(d)));
    }
    // 방금 끝난 프로그램의 파일은 잠깐 잠겨 있을 수 있다
    static async Task Remove(string folder)
    {
        for (int i = 0; i < 20; i++)
        {
            try { Directory.Delete(folder, true); return; }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { await Task.Delay(250); }
        }
    }

    int port = 1;
    Process? FakeAi()
    {
        var free = new TcpListener(IPAddress.Loopback, 0);
        free.Start();
        port = ((IPEndPoint)free.LocalEndpoint).Port;
        free.Stop();
        try { return Process.Start(new ProcessStartInfo("python", $"tests\\fake_ai.py {port}") { WorkingDirectory = root, CreateNoWindow = true, UseShellExecute = false }); }
        catch (System.ComponentModel.Win32Exception) { return null; }
    }
}
