using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace MikaEngine.Cli;

/// 터미널에서 AI와 대화하며 게임을 만든다.
///   mikaengine [게임 이름이나 폴더] [-c]    대화. -c는 지난 대화 이어 가기
///   mikaengine [게임] -p "부탁"             한 번만 시키고 끝낸다
///   --ai claude|codex|gemini   --model 이름   --effort low|medium|high|xhigh
static class Program
{
    static readonly Order[] orders =
    [
        new("/play", "/실행", "게임 켜 보기", "/플레이"),
        new("/stop", "/정지", "켜 둔 게임 끄기"),
        new("/look", "/화면", "게임 화면을 여기서 보기. /look 3 은 3초 뒤"),
        new("/run", "/모의실행", "창 없이 돌려 보기. /run 5 는 5초"),
        new("/check", "/검사", "문제가 있는지 검사"),
        new("/fix", "/고치기", "검사에서 나온 문제를 AI에게 맡기기"),
        new("/undo", "/되돌리기", "마지막 부탁으로 바뀐 것 되돌리기", "/취소"),
        new("/redo", "/다시하기", "되돌린 것을 다시 하기"),
        new("/diff", "/바뀐것", "마지막 부탁으로 바뀐 줄 보기"),
        new("/ai", "/인공지능", "AI 바꾸기: Claude, ChatGPT(Codex), Gemini", "/에이아이"),
        new("/model", "/모델", "AI 모델 바꾸기"),
        new("/effort", "/생각", "생각하는 정도 바꾸기"),
        new("/plan", "/계획", "계획 모드 켜고 끄기. 파일을 고치지 않고 답만 듣기"),
        new("/login", "/로그인", "지금 AI에 로그인"),
        new("/idea", "/아이디어", "다음에 넣으면 좋을 것을 AI에게 묻기"),
        new("/explain", "/설명", "게임이 어떻게 돌아가는지 듣기. 뒤에 파일 이름을 써도 된다"),
        new("/clear", "/새대화", "대화를 새로 시작", "/지우기"),
        new("/resume", "/이어하기", "이 게임의 지난 대화 이어 가기"),
        new("/status", "/상태", "게임과 AI를 한눈에 보기"),
        new("/files", "/파일", "게임 파일 보기"),
        new("/show", "/보기", "파일 내용 보기. /show 플레이어"),
        new("/edit", "/편집기", "Mika Engine 편집기에서 열기", "/편집"),
        new("/folder", "/폴더", "게임 폴더 열기"),
        new("/build", "/빌드", "exe 파일로 만들기", "/내보내기"),
        new("/open", "/열기", "다른 게임 열기"),
        new("/new", "/새게임", "새 게임 만들기. /new 이름"),
        new("/help", "/도움말", "명령 보기", "/도움", "/명령"),
        new("/exit", "/끝", "끝내기", "/quit", "/종료", "/나가기"),
    ];
    static readonly (string Id, string Name)[] efforts = [("low", "가볍게"), ("medium", "보통"), ("high", "깊게"), ("xhigh", "아주 깊게")];
    static readonly string[] examples = ["플레이어가 두 번 뛸 수 있게 해 줘", "별을 다 모으면 다음 장면으로 가게 해 줘", "적이 플레이어를 따라오게 해 줘", "점수판을 크게 해 줘"];

    static Engine engine = null!;
    static Workspace work = null!;
    static Tools tools = null!;
    static Ai[] all = [];
    static Ai ai = null!;
    static List<(bool Me, string Text)> talk = [];     // 이번 대화. AI를 바꾸면 새 AI에게 전한다
    static bool handover;
    static SortedDictionary<string, string>? seen;      // AI가 마지막으로 본 파일들

    static async Task<int> Main(string[] args)
    {
        Screen.Start();
        try { return await Go(args); }
        catch (Exception e) when (e is InvalidOperationException or ToolError or IOException or JsonException or UnauthorizedAccessException)
        {
            Screen.Status("");
            Screen.Line(Screen.Red(e.Message));
            return 1;
        }
        finally
        {
            foreach (var a in all) a.Dispose();
            tools?.Dispose();
        }
    }
    static async Task<int> Go(string[] args)
    {
        string game = "", ask = "", model = "", effort = "", who = "";
        string art = "", style = "ascii";
        int size = 40;
        bool resume = false, once = false;
        for (int i = 0; i < args.Length; i++)
        {
            string Next() => ++i < args.Length ? args[i] : throw new InvalidOperationException(args[i - 1] + " 뒤에 값이 필요해요");
            if (args[i] is "-p" or "--print") (once, ask) = (true, Next());
            else if (args[i] is "-c" or "--continue") resume = true;
            else if (args[i] == "--ai") who = Next();
            else if (args[i] == "--model") model = Next();
            else if (args[i] == "--effort") effort = Next();
            else if (args[i] == "--art") art = Next();
            else if (args[i] == "--style") style = Next();
            else if (args[i] == "--size") size = int.TryParse(Next(), out int n) ? n : size;
            else if (args[i] is "-h" or "--help") { Usage(); return 0; }
            else if (args[i].StartsWith('-') || game != "") throw new InvalidOperationException("모르는 옵션이에요: " + args[i] + "  (mikaengine --help)");
            else game = args[i];
        }
        if (art != "") { foreach (string line in new Art(art).Draw(Math.Clamp(size, 4, 200), style)) Screen.Line(line); return 0; }
        engine = new Engine();
        Dress();
        if (game == "" && File.Exists("project.mika")) game = Environment.CurrentDirectory;
        if (game == "" && await Choose() is { } picked) game = picked;
        if (game == "") throw new InvalidOperationException("게임을 골라 주세요. 예: mikaengine \"내 게임\"");
        work = await Open(game);
        tools = new Tools(engine, work);
        all = [new Claude(engine, tools), new Codex(engine, tools), new Gemini(engine, tools)];
        var saved = Load("settings.json");
        ai = Find(who != "" ? who : (string?)saved["ai"] ?? "") ?? (who != "" ? throw new InvalidOperationException("모르는 AI예요: " + who + "  (claude, codex, gemini)") : all[0]);
        string deep = Named(efforts, effort != "" ? effort : (string?)saved["effort"] ?? "") ?? (effort != "" ? throw new InvalidOperationException("low, medium, high, xhigh 중 하나를 써 주세요") : "medium");
        foreach (var a in all)
        {
            a.Effort = deep;
            a.Model = (string?)saved[ModelKey(a)] ?? "";
            a.ModelName = (string?)saved[ModelKey(a) + " 이름"] ?? a.Model;
        }
        if (model != "")
        {
            var models = await ai.Models();
            Use(ai, models.FirstOrDefault(m => m.Id == Named(models, model)) is { Id: not null } hit ? hit : throw new InvalidOperationException("모르는 모델이에요: " + model + "  (" + string.Join(", ", models.Select(m => m.Id)) + ")"));
        }
        if (resume) Resume();
        if (once) return await Turn(ask) ? 0 : 1;

        if (ai.Find() != null) await Ready(ai);
        Head();
        if (ai.Find() == null) Screen.Line(Screen.Red($"{ai.Program}가 없어요. {ai.Page} 에서 설치하거나 /ai 로 다른 AI를 고르세요."));
        var prompt = new Prompt(orders)
        {
            Side = () => Screen.Dim(ai.HasEffort ? $"{"○◔◑◕"[Math.Max(Array.FindIndex(efforts, e => e.Id == ai.Effort), 0)]} {Label(efforts, ai.Effort)} · /effort" : $"{ai.Name} · /ai"),
            Turn = Plan, Example = "예: " + examples[Random.Shared.Next(examples.Length)],
        };
        while (true)
        {
            Screen.Foot = Foot();
            string start = Screen.Ahead;
            Screen.Ahead = "";
            string? line = prompt.Read(start);
            if (line == null) break;
            if (line.Trim() == "") continue;
            try
            {
                if (!line.StartsWith('/')) await Turn(line);
                else if (!await Command(line)) break;
            }
            catch (Exception e) when (e is InvalidOperationException or ToolError or IOException or JsonException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
            {
                Screen.Status("");
                Screen.Under(Screen.Red(e.Message));
            }
        }
        return 0;
    }
    static string ModelKey(Ai a) => a.Id == "claude" ? "model" : "model-" + a.Id;
    static Ai? Find(string text) => text == "" ? null : all.FirstOrDefault(a => new[] { a.Id, a.Name, a.Program, a.Id switch { "claude" => "클로드", "codex" => "챗지피티 gpt 코덱스", _ => "제미나이 제미니" } }.Any(n => n.Split(' ').Append(n).Contains(text, StringComparer.OrdinalIgnoreCase)));
    static void Use(Ai a, (string Id, string Name) model) => (a.Model, a.ModelName) = model;
    /// 아직 모델을 고르지 않았으면 그 AI의 첫 모델로 한다
    static async Task Ready(Ai a)
    {
        if (a.Model != "" && a.ModelName != a.Model) return;
        var models = await a.Models();
        int at = models.FindIndex(m => m.Id == a.Model);
        Use(a, models[Math.Max(at, 0)]);
    }
    static string Foot() => (tools.ReadOnly ? Screen.Paint("38;2;90;200;220", "  ⏸ 계획 모드") : Screen.Accent("  ▶▶ 바로 고치기")) + Screen.Dim(" (shift+tab 으로 바꾸기) · / 명령");
    static void Plan()
    {
        tools.ReadOnly = !tools.ReadOnly;
        Screen.Foot = Foot();
    }
    static void Usage()
    {
        Screen.Line("mikaengine [게임 이름이나 폴더]   대화하며 게임 만들기\nmikaengine [게임] -c             지난 대화 이어 가기\nmikaengine [게임] -p \"부탁\"      한 번만 시키기\nmikaengine --art 그림             이미지를 글자 그림으로 바꾸기");
        Screen.Line("  --ai claude|codex|gemini\n  --model 이름   (예: sonnet, sol, flash)\n  --effort low|medium|high|xhigh\n  --size 칸수   --style ascii|braille|block   (--art와 함께)");
    }
    static string Where => work.Folder.StartsWith(engine.Root) ? Path.GetRelativePath(engine.Root, work.Folder) : work.Folder;
    static readonly string[] full =
    [
        "███╗   ███╗██╗██╗  ██╗ █████╗    ███████╗███╗   ██╗ ██████╗ ██╗███╗   ██╗███████╗",
        "████╗ ████║██║██║ ██╔╝██╔══██╗   ██╔════╝████╗  ██║██╔════╝ ██║████╗  ██║██╔════╝",
        "██╔████╔██║██║█████╔╝ ███████║   █████╗  ██╔██╗ ██║██║  ███╗██║██╔██╗ ██║█████╗  ",
        "██║╚██╔╝██║██║██╔═██╗ ██╔══██║   ██╔══╝  ██║╚██╗██║██║   ██║██║██║╚██╗██║██╔══╝  ",
        "██║ ╚═╝ ██║██║██║  ██╗██║  ██║   ███████╗██║ ╚████║╚██████╔╝██║██║ ╚████║███████╗",
        "╚═╝     ╚═╝╚═╝╚═╝  ╚═╝╚═╝  ╚═╝   ╚══════╝╚═╝  ╚═══╝ ╚═════╝ ╚═╝╚═╝  ╚═══╝╚══════╝",
    ];
    static readonly string[] small =
    [
        "███╗   ███╗██╗██╗  ██╗ █████╗ ",
        "████╗ ████║██║██║ ██╔╝██╔══██╗",
        "██╔████╔██║██║█████╔╝ ███████║",
        "██║╚██╔╝██║██║██╔═██╗ ██╔══██║",
        "██║ ╚═╝ ██║██║██║  ██╗██║  ██║",
        "╚═╝     ╚═╝╚═╝╚═╝  ╚═╝╚═╝  ╚═╝",
    ];
    /// 처음 화면: 글자로 그린 아이콘 옆에 큰 이름, 그 아래 AI와 게임. 창이 좁으면 이름을 줄이고, 더 좁으면 글로만 쓴다
    static void Head()
    {
        Screen.Clear();
        int wide = Screen.Wide, left = icons.Count == 0 ? 0 : icons.Max(l => Screen.Width(l)) + 4;
        string version = " v" + typeof(Program).Assembly.GetName().Version!.ToString(3);
        bool big = wide >= left + full[0].Length + 2;
        string[] name = big ? full : small;
        Screen.Line();
        if (Screen.Keys && wide >= left + small[0].Length + 2)
        {
            string[] side = [.. name.Select(Screen.Fade), Screen.Dim(big ? "C  L  I  " : "E N G I N E   C L I  ") + Screen.Bold(version)];
            int above = Math.Max((icons.Count - side.Length) / 2, 0);
            for (int i = 0; i < Math.Max(icons.Count, side.Length); i++)
                Screen.Line("  " + (left > 0 ? Screen.Pad(i < icons.Count ? icons[i] : "", left) : "") + (i >= above && i - above < side.Length ? side[i - above] : ""));
        }
        else Screen.Line("  " + Screen.Bold(Screen.Fade("Mika Engine CLI")) + Screen.Dim(version));
        Screen.Line();
        Screen.Line("  " + Screen.Dim(new string('─', Math.Min(wide - 4, 60))));
        Screen.Line(Screen.Fit("  " + $"{(ai.ModelName == "" ? ai.Program : ai.ModelName)} · {ai.Name}   " + Screen.Bold(work.Name) + Screen.Dim("  " + Where), wide));
        Screen.Line(Screen.Dim("  /help 나 /도움말 로 모든 명령을 볼 수 있어요"));
        Screen.Line();
    }
    /// 게임과 AI를 박스로 한눈에
    static void Status()
    {
        int wide = Screen.Wide, half = wide / 2;
        var files = work.Files();
        var scenes = files.Keys.Where(f => f.StartsWith("scenes/")).GroupBy(f => f.Split('/')[1]).Select(g => (Name: g.Key, Count: g.Count(f => !f.EndsWith("/_scene.mika")))).ToList();
        int most = Math.Max(scenes.Count == 0 ? 1 : scenes.Max(s => s.Count), 1), rows = Math.Clamp(scenes.Count, 4, 10), meter = Math.Clamp(half - 22, 4, 16);
        var list = scenes.Take(rows).Select(s => Screen.Pad(s.Name, half - 4 - meter - 5) + Screen.Meter((double)s.Count / most, meter) + $" {s.Count,3}").ToList();
        if (scenes.Count > rows) list[^1] = Screen.Dim($"... 모두 {scenes.Count}개");
        int step = Array.FindIndex(efforts, e => e.Id == ai.Effort) + 1;
        string[] mind = [Screen.Pad("AI", 8) + $"{ai.Name} ({ai.Program})", Screen.Pad("모델", 8) + ai.ModelName,
            Screen.Pad("생각", 8) + (ai.HasEffort ? Screen.Meter(step / 4.0, 8) + " " + Label(efforts, ai.Effort) : "AI가 알아서"), Screen.Pad("대화", 8) + (ai.Session == "" ? "아직 없음" : "이어 가는 중")];
        var all = Screen.Panel("게임", [Screen.Bold(work.Name) + "  " + Screen.Dim(Where), Screen.Dim($"장면 {scenes.Count}   오브젝트 {scenes.Sum(s => s.Count)}   코드 {files.Where(f => f.Key != "main.mika").Sum(f => f.Value.Count(c => c == '\n')):n0}줄")], wide);
        all.AddRange(Screen.Beside(Screen.Panel("장면", list, half, 0, wide, rows), Screen.Panel("AI", mind, wide - half, half, wide, rows)));
        foreach (string l in all) Screen.Line(l);
    }
    static List<string> icons = [];
    /// 아이콘을 글자로 바꾸고 주요 색도 거기서 가져온다. src\assets\cli.png 를 바꾸면 둘 다 따라 바뀐다
    static void Dress()
    {
        string file = Path.Combine(engine.Root, @"src\assets\cli.png");
        if (!Screen.Keys || !File.Exists(file)) return;
        try
        {
            var art = new Art(file);
            (Screen.Left, Screen.Right) = (art.Left, art.Right);
            icons = art.Draw(20, "ascii");
        }
        catch (InvalidOperationException) { }       // 읽을 수 없는 그림이면 아이콘 없이 연다
    }
    static string Label((string Id, string Name)[] all, string id) => all.First(m => m.Id == id).Name;
    static string? Named(IReadOnlyList<(string Id, string Name)> all, string text) => text == "" ? null
        : all.FirstOrDefault(m => m.Id == text || m.Name.Equals(text, StringComparison.OrdinalIgnoreCase)).Id ?? all.FirstOrDefault(m => m.Id.Split('-').Contains(text.ToLowerInvariant()) || text.Length > 2 && m.Id.Contains(text, StringComparison.OrdinalIgnoreCase)).Id;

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
    static async Task<Workspace> Open(string game)
    {
        foreach (string at in new[] { game, Path.Combine(Projects, game) })
        {
            if (!File.Exists(Path.Combine(at, "project.mika"))) continue;
            var found = new Workspace(at);
            // 엔진의 예전 이름으로 쓴 파일은 컴파일되지 않으므로 열 때 지금 이름으로 맞춘다
            if (found.Files().Values.Any(t => t.Contains("import SNUWFIELD"))) await engine.Check(found, default);
            return found;
        }
        throw new InvalidOperationException($"'{game}' 게임이 없어요. 새로 만들려면 mikaengine 을 켜고 '+ 새 게임'이나 /new 이름 을 쓰세요.");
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
        foreach (var a in all) { a.Restart(); a.Session = ""; }
        (seen, handover) = (null, false);
        talk.Clear();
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
    static string SessionKey => ai.Id == "claude" ? work.Folder : work.Folder + "|" + ai.Id;
    static void Remember() { if (ai.Session != "") Save("sessions.json", SessionKey, ai.Session); }
    static void Resume()
    {
        string id = (string?)Load("sessions.json")[SessionKey] ?? "";
        if (id == "") { Screen.Under("이 게임의 지난 대화가 없어요."); return; }
        ai.Restart();
        (ai.Session, seen, handover) = (id, null, false);
        Screen.Under("지난 대화를 이어 갑니다.");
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
                else if (k.Key == ConsoleKey.Backspace) { if (Screen.Ahead != "") Screen.Ahead = Screen.Ahead[..^1]; }
                else if (!char.IsControl(k.KeyChar)) Screen.Ahead += k.KeyChar;
            }
            await Task.WhenAny(task, Task.Delay(40));
        }
        Screen.Status("");
        return await task;
    }
    static bool planned;        // 지난번에 계획 모드로 말했다
    static async Task<bool> Turn(string text)
    {
        var before = work.Files();
        await Ready(ai);
        string about = "";
        if (seen == null) about = $"게임: {work.Name}\n파일:\n{work.List()}\n";
        else if (Workspace.Diff(seen, before) is { Count: > 0 } moved)
            about = "지난번 뒤로 사용자가 직접 바꾼 파일 (필요하면 다시 읽으세요):\n" + string.Join("\n", moved.Select(m => $"{m.Kind} {m.Path}")) + "\n\n";
        var bad = engine.PlayProblems();
        if (bad.Count > 0) about += "사용자가 게임을 해 보는 동안 난 문제:\n" + string.Join("\n", bad) + "\n\n";
        if (handover) about += "사용자가 다른 AI와 나누던 대화를 이어받습니다. 지금까지의 대화:\n" + string.Join("\n", talk.TakeLast(12).Select(t => (t.Me ? "사용자: " : "AI: ") + (t.Text.Length > 1500 ? t.Text[..1500] + "..." : t.Text))) + "\n\n";
        if (tools.ReadOnly) about += "계획 모드입니다. 파일을 고치지 말고, 무엇을 어떻게 할지 짧게 정리해서 답하세요.\n\n";
        else if (planned) about += "계획 모드가 끝났습니다. 이제 파일을 고칠 수 있습니다.\n\n";
        planned = tools.ReadOnly;
        bool ok = false, stopped = false;
        string problem = "";
        try
        {
            ok = await Busy("생각하는 중", async stop =>
            {
                string say = about == "" ? text : $"<상황>\n{about.Trim()}\n</상황>\n\n{text}";
                for (int tries = 1; ; tries++)
                {
                    problem = await ai.Ask(say, stop);
                    if (stop.IsCancellationRequested) { stopped = true; return false; }
                    if (problem != "") return false;
                    if (!work.Dirty) return true;
                    // AI가 검사를 빼먹었으면 대신 해 보고, 남은 문제는 다시 맡긴다
                    Screen.Status("검사하는 중");
                    var left = await engine.Check(work, stop);
                    if (left.Count == 0) return true;
                    foreach (string l in left.Take(5)) Screen.Under(Screen.Red(l));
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
        if (ai.Said.Trim() != "")
        {
            talk.Add((true, text));
            talk.Add((false, ai.Said.Trim()));
            handover = false;
        }
        if (stopped) Screen.Under("멈췄어요.");
        if (problem != "") Screen.Under(Screen.Red(problem));
        string foot = (changed.Count > 0 ? $"파일 {changed.Count}개 바뀜   /play 해 보기   /undo 되돌리기   " : "") + (Screen.Keys ? $"{Screen.Elapsed:n0}초" : "");
        if (foot != "") Screen.Head(Screen.Dim((Screen.Keys ? "✻ " : "") + foot.TrimEnd()));
        return ok;
    }

    // ---- 명령 ----
    static async Task<bool> Command(string line)
    {
        string first = line.Split(' ')[0], rest = line[first.Length..].Trim();
        switch (orders.FirstOrDefault(o => o.Is(first))?.Name)
        {
            case "/exit": return false;
            case "/help":
                foreach (var o in orders) Screen.Line("  " + Screen.Accent(Screen.Pad(o.Name, 11) + Screen.Pad(o.Hangul, 13)) + Screen.Dim(o.Help));
                Screen.Line();
                Screen.Line(Screen.Dim("  줄바꿈은 줄 끝에 \\ 를 쓰고 Enter, 지난 입력은 위아래 화살표, 멈추기는 Esc, 끝내기는 Ctrl+C 두 번"));
                break;
            case "/play":
                await Try("게임을 만드는 중", async stop => { await engine.Play(work, stop); return "게임을 켰어요. 해 보면서 난 문제는 다음 말에 함께 전해요."; });
                break;
            case "/stop": Screen.Under(engine.Stop() ? "게임을 껐어요." : "켜 둔 게임이 없어요."); break;
            case "/look":
                double at = double.TryParse(rest, System.Globalization.CultureInfo.InvariantCulture, out double s) ? Math.Clamp(s, 0.5, 10) : 1;
                byte[]? png = null;
                await Try("화면을 가져오는 중", async stop => { png = await engine.Look(work, at, [], stop); return $"{at:0.#}초 뒤의 화면"; });
                if (png == null) break;
                string file = Path.Combine(engine.Work, "look.png");
                File.WriteAllBytes(file, png);
                foreach (string l in new Art(file, true).Draw(Math.Min(Screen.Wide - 6, 96), "photo")) Screen.Line("     " + l);
                break;
            case "/run":
                int seconds = int.TryParse(rest, out int n) ? Math.Clamp(n, 1, 30) : 3;
                await Try("돌려 보는 중", async stop =>
                {
                    if (await engine.Check(work, stop) is { Count: > 0 } bad) return Screen.Red(string.Join("\n", bad));
                    var lines = (await engine.Simulate(work, seconds, "", stop)).Split('\n');
                    return string.Join("\n", lines.Take(40)) + (lines.Length > 40 ? "\n" + Screen.Dim($"... {lines.Length - 40}줄 더") : "");
                });
                break;
            case "/build":
                await Try("exe를 만드는 중", async stop => "만들었어요: " + await engine.Export(work, stop));
                break;
            case "/check":
                await Try("검사하는 중", async stop => await engine.Check(work, stop) is { Count: > 0 } bad ? Screen.Red(string.Join("\n", bad)) : "문제 없음");
                break;
            case "/fix":
                List<string> wrong = [];
                await Try("검사하는 중", async stop => (wrong = await engine.Check(work, stop)).Count > 0 ? Screen.Red(string.Join("\n", wrong)) : "문제 없음");
                if (wrong.Count > 0) await Turn("엔진 검사에서 나온 문제를 고쳐 줘.\n" + string.Join("\n", wrong.Take(40)));
                break;
            case "/idea": await Turn("지금 게임을 살펴보고, 다음에 넣으면 더 재미있어질 것을 세 가지만 골라 짧게 말해 줘. 파일은 고치지 마." + (rest == "" ? "" : " 특히 이런 쪽으로: " + rest)); break;
            case "/explain": await Turn((rest == "" ? "이 게임" : $"'{rest}'") + "이(가) 어떻게 돌아가는지 처음 보는 사람도 알 수 있게 짧게 설명해 줘. 파일은 고치지 마."); break;
            case "/files": Screen.Under(work.List().TrimEnd()); break;
            case "/show": Show(rest); break;
            case "/status": Status(); break;
            case "/edit":
                engine.OpenEditor(work);
                Screen.Under("편집기를 열었어요. 여기서 바꾼 것은 편집기에 바로 나타나요.");
                break;
            case "/folder":
                Process.Start(new ProcessStartInfo("explorer.exe") { ArgumentList = { work.Folder } })?.Dispose();
                Screen.Under("폴더를 열었어요: " + work.Folder);
                break;
            case "/undo": await Moved(work.Undo(), "되돌릴 것이 없어요.", "되돌림"); break;
            case "/redo": await Moved(work.Redo(), "다시 할 것이 없어요.", "다시 함"); break;
            case "/diff":
                if (work.Last is not { } last) { Screen.Under("이번에 켠 뒤로 AI가 바꾼 것이 없어요."); break; }
                foreach (var (kind, path) in Workspace.Diff(last.Before, last.After).Where(d => d.Path != "main.mika"))
                {
                    Screen.Head($"{Screen.Accent(kind.ToString())} {path}");
                    Screen.Changes(last.Before.GetValueOrDefault(path, ""), last.After.GetValueOrDefault(path, ""), 40);
                }
                break;
            case "/clear":
                Remember();
                Fresh();
                Head();
                Screen.Under("대화를 새로 시작해요.");
                break;
            case "/resume": Resume(); break;
            case "/new": Switch(await Open(await Create(rest))); break;
            case "/open":
                string? game = rest != "" ? rest : await Choose();
                if (game != null) Switch(await Open(game));
                break;
            case "/ai": await ChangeAi(rest); break;
            case "/model": await ChangeModel(rest); break;
            case "/effort":
                if (!ai.HasEffort) { Screen.Under($"{ai.Name}는 생각하는 정도를 스스로 정해요."); break; }
                if (Choice("얼마나 깊게 생각할까요?", efforts, ai.Effort, rest) is not { } deep) break;
                foreach (var a in all) { a.Effort = deep.Id; a.Restart(); }
                Save("settings.json", "effort", deep.Id);
                Screen.Under("생각하는 정도: " + deep.Name);
                break;
            case "/plan":
                Plan();
                Screen.Under(tools.ReadOnly ? "계획 모드예요. AI가 파일을 고치지 않고 답만 해요." : "이제 AI가 파일을 바로 고쳐요.");
                break;
            case "/login": await Login(); break;
            default: Screen.Under($"{first} 은(는) 없는 명령이에요. /도움말 로 볼 수 있어요."); break;
        }
        return true;
    }
    static async Task Moved((List<(char Kind, string Path)> Done, List<string> Kept)? result, string none, string what)
    {
        if (result is not { } r) { Screen.Under(none); return; }
        foreach (var (_, path) in r.Done) if (path != "main.mika") Screen.Under($"{what}  {Screen.Dim(path)}");
        foreach (string path in r.Kept) Screen.Under($"그대로 둠  {path}  {Screen.Dim("(그 뒤에 직접 고친 파일)")}");
        await engine.Check(work, default);
    }
    static void Show(string name)
    {
        var files = work.Files();
        var hit = files.Keys.Where(f => f.Contains(name.Replace('\\', '/'), StringComparison.OrdinalIgnoreCase)).ToList();
        if (hit.Count == 0) { Screen.Under($"'{name}' 파일이 없어요. /파일 로 볼 수 있어요."); return; }
        int at = hit.Count == 1 ? 0 : Prompt.Pick("어떤 파일을 볼까요?", hit);
        if (at < 0) return;
        Screen.Under(hit[at]);
        var lines = files[hit[at]].TrimEnd().Split('\n');
        for (int i = 0; i < lines.Length; i++) Screen.Line(Screen.Dim($"{i + 1,6}  ") + Screen.Fit(lines[i].TrimEnd().Replace("\t", "    "), Screen.Wide - 8));
    }
    static async Task Try(string what, Func<CancellationToken, Task<string>> job)
    {
        try { Screen.Under(await Busy(what, job)); }
        catch (OperationCanceledException) { Screen.Status(""); Screen.Under("멈췄어요."); }
        catch (ToolError e) { Screen.Status(""); Screen.Under(Screen.Red(e.Message)); }
    }
    static (string Id, string Name)? Choice(string title, IReadOnlyList<(string Id, string Name)> list, string now, string to)
    {
        if (Named(list, to) is { } id) return list.First(m => m.Id == id);
        if (to == "" && Prompt.Pick(title, [.. list.Select(m => m.Name + (m.Id == now ? "  (지금)" : ""))], Math.Max(list.ToList().FindIndex(m => m.Id == now), 0)) is >= 0 and var at) return list[at];
        if (to != "" || !Screen.Keys) Screen.Under("쓸 수 있는 값: " + string.Join(", ", list.Select(m => m.Name)));
        return null;
    }
    static async Task ChangeModel(string to)
    {
        List<(string Id, string Name)> models = [];
        await Busy("모델 목록을 받는 중", async _ => { models = await ai.Models(); return 0; });
        if (Choice($"{ai.Name} 모델을 고르세요", models, ai.Model, to) is not { } model) return;
        Use(ai, model);
        SaveModel();
        ai.Restart();       // 대화는 이어진다
        Screen.Under("모델: " + model.Name);
    }
    static void SaveModel()
    {
        Save("settings.json", ModelKey(ai), ai.Model);
        Save("settings.json", ModelKey(ai) + " 이름", ai.ModelName);
    }
    static async Task ChangeAi(string to)
    {
        var next = Find(to);
        if (next == null && to != "") { Screen.Under("쓸 수 있는 AI: " + string.Join(", ", all.Select(a => a.Name))); return; }
        if (next == null)
        {
            int at = Prompt.Pick("어떤 AI와 만들까요?", [.. all.Select(a => Screen.Pad(a.Name, 10) + a.Program + (a.Find() == null ? "  (설치 안 됨)" : a == ai ? "  (지금)" : ""))], Array.IndexOf(all, ai));
            if (at < 0) return;
            next = all[at];
        }
        next.Need();
        await Busy($"{next.Program}에 연결하는 중", async _ => { await Ready(next); return 0; });
        if (next != ai)
        {
            Remember();
            ai.Restart();
            // 새 AI는 대화를 처음 보므로 지금까지 나눈 말을 첫 마디에 붙여 준다
            next.Session = "";
            (ai, seen, handover) = (next, null, talk.Count > 0);
        }
        Save("settings.json", "ai", ai.Id);
        SaveModel();
        Screen.Under($"이제 {ai.Name} ({ai.ModelName})와 이야기해요." + (handover ? " 지금까지 나눈 말도 전해요." : ""));
    }
    static async Task Login()
    {
        if (ai.LoginArgs.Length == 0) { Screen.Under(ai.LoginHelp); return; }
        var (exe, first) = ai.Need();
        ai.Restart();
        // 로그인은 그 프로그램이 직접 한다. 이 프로그램은 비밀번호나 키를 받지 않는다
        if (Screen.Keys) Console.TreatControlCAsInput = false;
        try
        {
            using var p = Process.Start(new ProcessStartInfo(exe, [.. first, .. ai.LoginArgs]) { UseShellExecute = false })!;
            await p.WaitForExitAsync();
            Screen.Under(p.ExitCode == 0 ? "로그인했어요." : "로그인하지 못했어요.");
        }
        finally { if (Screen.Keys) Console.TreatControlCAsInput = true; }
    }
}
