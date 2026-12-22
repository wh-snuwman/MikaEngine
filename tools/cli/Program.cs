using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Snuwfield.Cli;

/// 터미널에서 AI와 대화하며 게임을 만든다.
///   snuw [게임 이름이나 폴더] [-c]          대화. -c는 지난 대화 이어 가기
///   snuw [게임] -p "부탁"                   한 번만 시키고 끝낸다
///   --model opus|sonnet|haiku|fable   --effort low|medium|high
static class Program
{
    static readonly (string Name, string Help)[] commands =
    [
        ("/play", "게임 켜 보기"), ("/undo", "마지막 부탁으로 바뀐 것 되돌리기"), ("/check", "문제가 있는지 검사"), ("/files", "게임 파일 보기"),
        ("/edit", "SNUWFIELD 편집기에서 열기"), ("/build", "exe 파일로 만들기"), ("/open", "다른 게임 열기"), ("/new", "새 게임 만들기. /new 이름"),
        ("/clear", "대화를 새로 시작"), ("/resume", "이 게임의 지난 대화 이어 가기"), ("/model", "AI 모델 바꾸기"), ("/effort", "생각하는 정도 바꾸기"),
        ("/login", "Claude에 로그인"), ("/help", "명령 보기"), ("/exit", "끝내기"),
    ];
    static readonly (string Id, string Name)[] models =
        [("claude-opus-5-6", "Opus 5.6"), ("claude-sonnet-5-6", "Sonnet 5.6"), ("claude-haiku-5-5", "Haiku 5.5"), ("claude-fable-5-2", "Fable 5.2")];
    static readonly (string Id, string Name)[] efforts = [("low", "가볍게"), ("medium", "보통"), ("high", "깊게")];

    static Engine engine = null!;
    static Workspace work = null!;
    static Tools tools = null!;
    static Claude claude = null!;
    static SortedDictionary<string, string>? seen;      // AI가 마지막으로 본 파일들
    static string ahead = "";                           // 일하는 동안 미리 친 글

    static async Task<int> Main(string[] args)
    {
        Screen.Start();
        try { return await Go(args); }
        catch (Exception e) when (e is InvalidOperationException or ToolError or IOException or UnauthorizedAccessException)
        {
            Screen.Status("");
            Screen.Line(Screen.Red(e.Message));
            return 1;
        }
        finally
        {
            claude?.Dispose();
            tools?.Dispose();
        }
    }
    static async Task<int> Go(string[] args)
    {
        string game = "", ask = "", model = "", effort = "";
        bool resume = false, once = false;
        for (int i = 0; i < args.Length; i++)
        {
            string Next() => ++i < args.Length ? args[i] : throw new InvalidOperationException(args[i - 1] + " 뒤에 값이 필요해요");
            if (args[i] is "-p" or "--print") (once, ask) = (true, Next());
            else if (args[i] is "-c" or "--continue") resume = true;
            else if (args[i] == "--model") model = Next();
            else if (args[i] == "--effort") effort = Next();
            else if (args[i] is "-h" or "--help") { Usage(); return 0; }
            else if (args[i].StartsWith('-') || game != "") throw new InvalidOperationException("모르는 옵션이에요: " + args[i] + "  (snuw --help)");
            else game = args[i];
        }
        engine = new Engine();
        if (game == "" && File.Exists("project.mika")) game = Environment.CurrentDirectory;
        if (game == "" && await Choose() is { } picked) game = picked;
        if (game == "") throw new InvalidOperationException("게임을 골라 주세요. 예: snuw \"내 게임\"");
        work = await Open(game);
        tools = new Tools(engine, work);
        claude = new Claude(engine, tools);
        var saved = Load("settings.json");
        claude.Model = Named(models, model != "" ? model : (string?)saved["model"] ?? "") ?? (model != "" ? throw new InvalidOperationException("모르는 모델이에요: " + model) : claude.Model);
        claude.Effort = Named(efforts, effort != "" ? effort : (string?)saved["effort"] ?? "") ?? (effort != "" ? throw new InvalidOperationException("low, medium, high 중 하나를 써 주세요") : claude.Effort);
        if (resume) Resume();
        if (once) return await Turn(ask) ? 0 : 1;

        Head();
        if (Claude.Find() == null) Screen.Line(Screen.Red("Claude Code가 없어요. https://claude.com/claude-code 에서 설치해 주세요."));
        var prompt = new Prompt(commands);
        while (true)
        {
            Screen.Line();
            string? line = prompt.Read(ahead);
            ahead = "";
            if (line == null) break;
            if (line.Trim() == "") continue;
            if (!line.StartsWith('/')) { await Turn(line); continue; }
            try { if (!await Command(line)) break; }
            catch (Exception e) when (e is InvalidOperationException or ToolError or IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
            {
                Screen.Status("");
                Screen.Line(Screen.Red(e.Message));
            }
        }
        return 0;
    }
    static void Usage()
    {
        Screen.Line("snuw [게임 이름이나 폴더]      대화하며 게임 만들기\nsnuw [게임] -c                지난 대화 이어 가기\nsnuw [게임] -p \"부탁\"         한 번만 시키기");
        Screen.Line("  --model opus|sonnet|haiku|fable\n  --effort low|medium|high");
    }
    static void Head()
    {
        Screen.Line();
        Screen.Line(Screen.Blue(Screen.Bold("SNUWFIELD")) + "  " + Screen.Bold(work.Name));
        Screen.Line(Screen.Dim($"{Label(models, claude.Model)}, {Label(efforts, claude.Effort)}  |  / 명령, Esc 멈춤, Ctrl+C 두 번 끝내기"));
    }
    static string Label((string Id, string Name)[] all, string id) => all.First(m => m.Id == id).Name;
    static string? Named((string Id, string Name)[] all, string text) => text == "" ? null : all.FirstOrDefault(m => m.Id == text || m.Name == text || m.Id.Split('-').Contains(text.ToLowerInvariant())).Id;

    // ---- 게임 고르기 ----
    static string Projects => Path.Combine(engine.Root, "projects");
    static async Task<string?> Choose()
    {
        var all = Directory.Exists(Projects) ? Directory.GetDirectories(Projects).Where(d => File.Exists(Path.Combine(d, "project.mika"))).OrderByDescending(Directory.GetLastWriteTimeUtc).ToList() : [];
        int at = Prompt.Pick("어떤 게임을 만들까요?", [.. all.Select(d => Path.GetFileName(d)!), "+ 새 게임"]);
        return at < 0 ? null : at < all.Count ? all[at] : await Create("");
    }
    static async Task<string> Create(string name)
    {
        name = string.Concat((name.Trim() == "" ? "새 게임" : name.Trim()).Select(c => Path.GetInvalidFileNameChars().Contains(c) || c is '%' or '.' ? '_' : c));
        string folder = Path.Combine(Projects, name);
        for (int n = 2; Path.Exists(folder); n++) folder = Path.Combine(Projects, $"{name} {n}");
        Directory.CreateDirectory(folder);
        await engine.New(folder, name);
        return folder;
    }
    static Task<Workspace> Open(string game)
    {
        foreach (string at in new[] { game, Path.Combine(Projects, game) })
            if (File.Exists(Path.Combine(at, "project.mika"))) return Task.FromResult(new Workspace(at));
        throw new InvalidOperationException($"'{game}' 게임이 없어요. 새로 만들려면 snuw 를 켜고 '+ 새 게임'이나 /new 이름 을 쓰세요.");
    }
    static void Switch(Workspace to)
    {
        Remember();
        work = tools.Work = to;
        Fresh();
        Head();
    }
    static void Fresh()
    {
        claude.Restart();
        claude.Session = "";
        seen = null;
    }

    // ---- 기억 (.mika\cli) ----
    static JsonObject Load(string file)
    {
        try { return JsonNode.Parse(File.ReadAllText(Path.Combine(engine.Work, file))) as JsonObject ?? []; }
        catch (Exception e) when (e is IOException or JsonException) { return []; }
    }
    static void Save(string file, string key, string value)
    {
        var o = Load(file);
        o[key] = value;
        File.WriteAllText(Path.Combine(engine.Work, file), o.ToJsonString(new() { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
    }
    static void Remember() { if (claude.Session != "") Save("sessions.json", work.Folder, claude.Session); }
    static void Resume()
    {
        string id = (string?)Load("sessions.json")[work.Folder] ?? "";
        if (id == "") { Screen.Line("이 게임의 지난 대화가 없어요."); return; }
        claude.Restart();
        (claude.Session, seen) = (id, null);
        Screen.Line(Screen.Dim("지난 대화를 이어 갑니다."));
    }

    // ---- 부탁 하나 ----
    /// Esc로 멈출 수 있는 일
    static async Task<T> Busy<T>(string what, Func<CancellationToken, Task<T>> job)
    {
        using var stop = new CancellationTokenSource();
        tools.Stop = stop.Token;
        Screen.Status(what);
        var task = job(stop.Token);
        while (!task.IsCompleted)
        {
            while (Screen.Keys && Console.KeyAvailable)
            {
                var k = Console.ReadKey(true);
                if (k.Key == ConsoleKey.Escape || k.Key == ConsoleKey.C && k.Modifiers == ConsoleModifiers.Control) { stop.Cancel(); Screen.Status("멈추는 중"); }
                else if (k.Key == ConsoleKey.Backspace) { if (ahead != "") ahead = ahead[..^1]; }
                else if (!char.IsControl(k.KeyChar)) ahead += k.KeyChar;
            }
            await Task.WhenAny(task, Task.Delay(40));
        }
        Screen.Status("");
        return await task;
    }
    static async Task<bool> Turn(string text)
    {
        var before = work.Files();
        string about = "";
        if (seen == null) about = $"게임: {work.Name}\n파일:\n{work.List()}\n";
        else if (Workspace.Diff(seen, before) is { Count: > 0 } moved)
            about = "지난번 뒤로 사용자가 직접 바꾼 파일 (필요하면 다시 읽으세요):\n" + string.Join("\n", moved.Select(m => $"{m.Kind} {m.Path}")) + "\n\n";
        var bad = engine.PlayProblems();
        if (bad.Count > 0) about += "사용자가 게임을 해 보는 동안 난 문제:\n" + string.Join("\n", bad) + "\n\n";
        bool ok = false, stopped = false;
        string problem = "";
        try
        {
            ok = await Busy("생각하는 중", async stop =>
            {
                string say = about == "" ? text : $"<상황>\n{about.Trim()}\n</상황>\n\n{text}";
                for (int tries = 1; ; tries++)
                {
                    problem = await claude.Ask(say, stop);
                    if (stop.IsCancellationRequested) { stopped = true; return false; }
                    if (problem != "") return false;
                    if (!work.Dirty) return true;
                    // AI가 검사를 빼먹었으면 대신 해 보고, 남은 문제는 다시 맡긴다
                    Screen.Status("검사하는 중");
                    var left = await engine.Check(work, stop);
                    if (left.Count == 0) return true;
                    foreach (string l in left.Take(5)) Screen.Line("      " + Screen.Red(Screen.Fit(l, 150)));
                    if (tries == 3) { problem = "검사에서 나온 문제가 아직 남아 있어요. /undo 로 되돌리거나 다시 부탁해 주세요."; return false; }
                    Screen.Status("남은 문제를 고치는 중");
                    say = "엔진 검사에서 나온 문제입니다. 고쳐 주세요.\n" + string.Join("\n", left.Take(40));
                }
            });
        }
        catch (OperationCanceledException) { stopped = true; }
        // 멈춘 때에도 새 파일과 장면 목록은 맞춰 둔다
        if (work.Dirty) await engine.Check(work, default);
        var after = work.Files();
        work.Remember(before, after);
        seen = after;
        Remember();
        var changed = Workspace.Diff(before, after).Where(d => d.Path != "main.mika").ToList();
        if (stopped || problem != "" || changed.Count > 0) Screen.Line();
        if (stopped) Screen.Line(Screen.Dim("멈췄어요."));
        if (problem != "") Screen.Line(Screen.Red(problem));
        if (changed.Count > 0) Screen.Line(Screen.Dim($"파일 {changed.Count}개 바뀜.  /play 해 보기, /undo 되돌리기"));
        return ok;
    }

    // ---- 명령 ----
    static async Task<bool> Command(string line)
    {
        string name = line.Split(' ')[0].ToLowerInvariant(), rest = line[name.Length..].Trim();
        switch (name)
        {
            case "/exit" or "/quit": return false;
            case "/help":
                foreach (var c in commands) Screen.Line($"  {Screen.Blue($"{c.Name,-9}")} {c.Help}");
                Screen.Line(Screen.Dim("  줄바꿈은 줄 끝에 \\ 를 쓰고 Enter, 지난 입력은 위아래 화살표"));
                break;
            case "/play":
                await Try("게임을 만드는 중", async stop => { await engine.Play(work, stop); return "게임을 켰어요. 해 보면서 난 문제는 다음 말에 함께 전해요."; });
                break;
            case "/build":
                await Try("exe를 만드는 중", async stop => "만들었어요: " + await engine.Export(work, stop));
                break;
            case "/check":
                await Try("검사하는 중", async stop => await engine.Check(work, stop) is { Count: > 0 } bad ? Screen.Red(string.Join("\n", bad)) : "문제 없음");
                break;
            case "/files": Screen.Line(work.List().TrimEnd()); break;
            case "/edit":
                engine.OpenEditor(work);
                Screen.Line("편집기를 열었어요. 여기서 바꾼 것은 편집기에 바로 나타나요.");
                break;
            case "/undo":
                if (work.Undo() is not { } u) { Screen.Line("되돌릴 것이 없어요."); break; }
                foreach (var (kind, path) in u.Undone) if (path != "main.mika") Screen.Line($"  되돌림  {Screen.Dim(path)}");
                foreach (string path in u.Kept) Screen.Line($"  그대로 둠  {path}  {Screen.Dim("(그 뒤에 직접 고친 파일)")}");
                await engine.Check(work, default);
                break;
            case "/clear":
                Remember();
                Fresh();
                Screen.Line("대화를 새로 시작해요.");
                break;
            case "/resume": Resume(); break;
            case "/new": Switch(await Open(await Create(rest))); break;
            case "/open":
                string? game = rest != "" ? rest : await Choose();
                if (game != null) Switch(await Open(game));
                break;
            case "/model": Change("model", models, ref claude.Model, rest); break;
            case "/effort": Change("effort", efforts, ref claude.Effort, rest); break;
            case "/login": await Login(); break;
            default: Screen.Line("없는 명령이에요. /help 로 볼 수 있어요."); break;
        }
        return true;
    }
    static async Task Try(string what, Func<CancellationToken, Task<string>> job)
    {
        try { Screen.Line(await Busy(what, job)); }
        catch (OperationCanceledException) { Screen.Status(""); Screen.Line(Screen.Dim("멈췄어요.")); }
    }
    static void Change(string key, (string Id, string Name)[] all, ref string value, string to)
    {
        string now = value;
        string? id = Named(all, to);
        if (id == null && to == "" && Prompt.Pick("고르세요", [.. all.Select(m => m.Name)], Array.FindIndex(all, m => m.Id == now)) is >= 0 and var at) id = all[at].Id;
        if (id == null) { Screen.Line("쓸 수 있는 값: " + string.Join(", ", all.Select(m => m.Name))); return; }
        value = id;
        Save("settings.json", key, id);
        claude.Restart();       // 대화는 이어진다
        Screen.Line((key == "model" ? "모델: " : "생각하는 정도: ") + Label(all, id));
    }
    static async Task Login()
    {
        string exe = Claude.Find() ?? throw new InvalidOperationException("Claude Code가 없어요. https://claude.com/claude-code 에서 설치해 주세요.");
        claude.Restart();
        // 로그인은 Claude Code가 직접 한다. 이 프로그램은 비밀번호나 키를 받지 않는다
        if (Screen.Keys) Console.TreatControlCAsInput = false;
        try
        {
            using var p = Process.Start(new ProcessStartInfo(exe, "auth login") { UseShellExecute = false })!;
            await p.WaitForExitAsync();
            Screen.Line(p.ExitCode == 0 ? "로그인했어요." : "로그인하지 못했어요.");
        }
        finally { if (Screen.Keys) Console.TreatControlCAsInput = true; }
    }
}
