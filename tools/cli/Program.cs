using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace MikaEngine.Cli;

/// 터미널에서 AI와 대화하며 게임을 만든다.
///   \"Mika Engine CLI\" [게임 이름이나 폴더] [-c]    대화. -c는 지난 대화 이어 가기
///   \"Mika Engine CLI\" [게임] -p "부탁"             한 번만 시키고 끝낸다
///   --ai claude|codex|gemini   --model 이름   --effort low|medium|high|xhigh|max   --boost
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
        new("/image", "/그림", "그림을 만들어 게임 소스로 넣기. /그림 불 뿜는 빨간 용", "/이미지"),
        new("/sound", "/소리", "효과음이나 배경음악을 만들어 게임 소스로 넣기. /소리 동전 줍는 소리", "/음악"),
        new("/listen", "/듣기", "게임 소스의 소리 들어 보기. /듣기 동전. 이름 없이 쓰면 멈춤"),
        new("/search", "/검색", "웹에서 찾아 보고 답하기 (Claude, ChatGPT)", "/웹"),
        new("/undo", "/되돌리기", "마지막 부탁으로 바뀐 것 되돌리기", "/취소"),
        new("/redo", "/다시하기", "되돌린 것을 다시 하기"),
        new("/diff", "/바뀐것", "마지막 부탁으로 바뀐 줄 보기"),
        new("/ai", "/인공지능", "AI 바꾸기: Claude, ChatGPT(Codex), Gemini", "/에이아이"),
        new("/model", "/모델", "AI 모델 바꾸기. 다른 AI의 모델 이름을 써도 된다"),
        new("/effort", "/생각", "생각하는 정도 바꾸기"),
        new("/boost", "/부스트", "더 빨리 답하기 켜고 끄기. 사용량을 더 쓴다", "/fast", "/빠르게"),
        new("/usage", "/사용량", "AI마다 5시간·주간 한도와 쓴 토큰 보기", "/한도"),
        new("/mic", "/마이크", "말로 입력하기. F2도 된다"),
        new("/permission", "/권한", "AI에게 맡기는 정도: 안전, 일반, 자동"),
        new("/plan", "/계획", "계획 모드 켜고 끄기. 파일을 고치지 않고 답만 듣기"),
        new("/login", "/로그인", "지금 AI에 로그인"),
        new("/idea", "/아이디어", "다음에 넣으면 좋을 것을 AI에게 묻기"),
        new("/explain", "/설명", "게임이 어떻게 돌아가는지 듣기. 뒤에 파일 이름을 써도 된다"),
        new("/review", "/점검", "게임 코드에서 고칠 곳을 AI에게 찾게 하기"),
        new("/memo", "/메모", "이 게임에서 AI가 늘 지킬 것 적기. /memo 지우기"),
        new("/compact", "/요약", "길어진 대화를 요약해서 가볍게 이어 가기"),
        new("/copy", "/복사", "AI의 마지막 답을 클립보드에 복사"),
        new("/clear", "/새대화", "대화를 새로 시작", "/지우기"),
        new("/resume", "/이어하기", "이 게임의 지난 대화 이어 가기"),
        new("/status", "/상태", "게임과 AI를 한눈에 보기"),
        new("/files", "/파일", "게임 파일 보기"),
        new("/show", "/보기", "파일 내용 보기. /show 플레이어"),
        new("/edit", "/편집기", "Mika Engine 편집기에서 열기", "/편집"),
        new("/folder", "/폴더", "게임 폴더를 파일 탐색기로 열기", "/탐색기", "/explorer"),
        new("/rename", "/이름바꾸기", "게임 이름 바꾸기. /rename 새 이름", "/이름"),
        new("/build", "/빌드", "exe 파일로 만들기", "/내보내기"),
        new("/open", "/열기", "다른 게임 열기"),
        new("/new", "/새게임", "새 게임 만들기. /new 이름"),
        new("/help", "/도움말", "명령 보기", "/도움", "/명령"),
        new("/exit", "/끝", "끝내기", "/quit", "/종료", "/나가기"),
    ];
    static readonly (string Id, string Name)[] efforts = [("low", "가볍게"), ("medium", "보통"), ("high", "깊게"), ("xhigh", "아주 깊게"), ("max", "끝까지")];
    static readonly string[] examples = ["플레이어가 두 번 뛸 수 있게 해 줘", "별을 다 모으면 다음 장면으로 가게 해 줘", "적이 플레이어를 따라오게 해 줘", "점수판을 크게 해 줘"];

    static Engine engine = null!;
    static Workspace work = null!;
    static Tools tools = null!;
    static Ai[] all = [];
    static Ai ai = null!;
    static Prompt prompt = null!;
    static List<(bool Me, string Text)> talk = [];     // 이번 대화. AI를 바꾸면 새 AI에게 전한다
    static bool handover;
    static SortedDictionary<string, string>? seen;      // AI가 마지막으로 본 파일들

    /// 엔진 창 안에서 돌고 있으면, 다른 게임을 열었을 때 그 폴더를 적어 줄 파일
    static readonly string pane = Environment.GetEnvironmentVariable("MIKA_PANE") ?? "";

    static async Task<int> Main(string[] args)
    {
        if (args.Length > 0 && args[0] == "--pane") return await Pane.Run(args);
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
            engine?.Sweep();
            tools?.Dispose();
        }
    }
    static async Task<int> Go(string[] args)
    {
        // code . 처럼 터미널에서 게임 폴더를 편집기로 연다
        if (args.Length is 1 or 2 && args[0] == "open")
        {
            engine = new Engine();
            string at = Path.GetFullPath(args.Length == 2 ? args[1] : ".");
            if (!File.Exists(Path.Combine(at, "project.mika"))) throw new InvalidOperationException($"이 폴더에는 프로젝트가 없어요: {at}");
            engine.OpenEditor(new Workspace(at));
            return 0;
        }
        string game = "", ask = "", model = "", effort = "", who = "", permission = "";
        bool resume = false, once = false, boost = false;
        for (int i = 0; i < args.Length; i++)
        {
            string Next() => ++i < args.Length ? args[i] : throw new InvalidOperationException(args[i - 1] + " 뒤에 값이 필요해요");
            if (args[i] is "-p" or "--print") (once, ask) = (true, Next());
            else if (args[i] is "-c" or "--continue") resume = true;
            else if (args[i] is "--boost" or "--fast") boost = true;
            else if (args[i] == "--ai") who = Next();
            else if (args[i] == "--model") model = Next();
            else if (args[i] == "--effort") effort = Next();
            else if (args[i] == "--permission") permission = Next();
            else if (args[i] is "-h" or "--help") { Usage(); return 0; }
            else if (args[i].StartsWith('-') || game != "") throw new InvalidOperationException("모르는 옵션이에요: " + args[i] + "  (mikaengine --help)");
            else game = args[i];
        }
        engine = new Engine();
        Dress();
        if (game == "" && File.Exists("project.mika")) game = Environment.CurrentDirectory;
        if (game == "" && await Choose() is { } picked) game = picked;
        if (game == "" && Screen.Keys) return 0;     // 고르다가 Esc로 그만뒀다
        if (game == "") throw new InvalidOperationException("게임을 골라 주세요. 예: mikaengine \"내 게임\"");
        work = await Open(game);
        tools = new Tools(engine, work);
        all = [new Claude(engine, tools), new Codex(engine, tools), new Gemini(engine, tools)];
        tools.Draw = all.OfType<Codex>().First().Draw;
        tools.Memo = line => { Save("memos.json", work.Folder, (((string?)Load("memos.json")[work.Folder] ?? "") + "\n" + line).Trim()); };
        var saved = Load("settings.json");
        tools.Level = LevelOf(permission != "" ? permission : (string?)saved["permission"] ?? "") ?? (permission != "" ? throw new InvalidOperationException("--permission은 safe, normal, auto 중 하나예요") : Level.Normal);
        ai = Find(who != "" ? who : (string?)saved["ai"] ?? "") ?? (who != "" ? throw new InvalidOperationException("모르는 AI예요: " + who + "  (claude, codex, gemini)") : all[0]);
        string deep = Named(efforts, effort != "" ? effort : (string?)saved["effort"] ?? "") ?? (effort != "" ? throw new InvalidOperationException("low, medium, high, xhigh, max 중 하나를 써 주세요") : "high");
        foreach (var a in all)
        {
            // 생각 정도와 부스트는 AI마다 따로 기억한다
            a.Effort = effort == "" && Named(efforts, (string?)saved["effort-" + a.Id] ?? "") is { } own ? own : deep;
            a.Fast = boost || (string?)saved["boost-" + a.Id] == "on";
            a.Model = (string?)saved[ModelKey(a)] ?? "";
            a.ModelName = (string?)saved[ModelKey(a) + " 이름"] ?? a.Model;
        }
        if (model != "")
        {
            var models = await ai.Models();
            Use(ai, Named(models, model) ?? throw new InvalidOperationException("모르는 모델이에요: " + model + "  (" + string.Join(", ", models.Select(m => m.Id)) + ")"));
        }
        prompt = new Prompt(orders) { Side = Side, Turn = Cycle, Example = "예: " + examples[Random.Shared.Next(examples.Length)] };
        Screen.Turned += () => prompt.Stale = true;      // 창 크기가 바뀌면 입력 줄도 다시 그린다
        if (resume) Resume();
        if (once) return await Say(ask) ? 0 : 1;

        if (ai.Find() != null && ai.Model == "") await Busy($"{ai.Program}에 연결하는 중", async _ => { await Ready(ai); return 0; });
        Head();
        if (tools.Level == Level.Auto) Screen.Line(Screen.Red(AutoWarning));
        if (ai.Find() == null) Screen.Line(Screen.Red($"{ai.Program}가 없어요. /ai 를 입력하면 설치하거나 다른 AI를 고를 수 있어요."));
        else Look(ai);
        while (true)
        {
            Screen.Foot = Foot();
            string? line = prompt.Read();
            if (line == null) break;
            if (line.Trim() == "") continue;
            try
            {
                if (!line.StartsWith('/')) { if (!await Say(line)) prompt.Return(untouched ? line : ""); }
                else if (!await Command(line)) break;
            }
            catch (Exception e) when (e is InvalidOperationException or ToolError or IOException or JsonException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
            {
                Screen.Status("");
                Screen.Under(Screen.Red(e.Message));
                prompt.Return(line.StartsWith('/') ? "" : line);
            }
        }
        return 0;
    }
    static string ModelKey(Ai a) => a.Id == "claude" ? "model" : "model-" + a.Id;
    static Ai? Find(string text) => text == "" ? null : all.FirstOrDefault(a => new[] { a.Id, a.Name, a.Program, a.Id switch { "claude" => "클로드", "codex" => "챗지피티 gpt 코덱스", _ => "제미나이 제미니" } }.Any(n => n.Split(' ').Append(n).Contains(text, StringComparer.OrdinalIgnoreCase)));
    static void Use(Ai a, Brain b) => (a.Model, a.ModelName) = (b.Id, b.Name);
    /// 모델 목록과 한도를 뒤에서 받아 온다. 그동안에도 입력할 수 있다
    static void Look(Ai a) => _ = Task.Run(async () =>
    {
        try { await a.Models(); } catch (Exception e) when (e is InvalidOperationException or IOException or System.ComponentModel.Win32Exception) { }
        try { if (a.Find() != null) a.LoggedOut = await a.LoggedIn() == false; }
        catch (Exception e) when (e is InvalidOperationException or IOException or System.ComponentModel.Win32Exception) { }
        prompt.Stale = true;
        await Measure(a);
    });
    static async Task Measure(Ai a)
    {
        try { if (a.Find() != null) await a.Measure(); }
        catch (Exception e) when (e is InvalidOperationException or IOException or JsonException or System.ComponentModel.Win32Exception) { }
        prompt.Stale = true;
    }
    /// 입력 줄 오른쪽 위: 모델, 생각하는 정도, 부스트, 한도
    static string Side() => string.Join(Screen.Dim(" · "), new[]
    {
        ai.LoggedOut ? Screen.Red("로그인 필요 /login") : "",
        Screen.Dim(ai.ModelName == "" ? ai.Name : ai.ModelName), ai.HasEffort ? Screen.Dim(Label(efforts, ai.Depth)) : "",
        ai.Boost ? Screen.Dim("부스트") : "", ai.Usage.Short,
    }.Where(t => t != ""));
    /// 아직 모델을 고르지 않았으면 그 AI의 첫 모델로 한다
    static async Task Ready(Ai a)
    {
        if (a.Model != "" && a.ModelName != a.Model) return;
        if (a.Model == "" && a is Claude) { Use(a, Claude.First); return; }
        var models = await a.Models();
        Use(a, models.Find(m => m.Id == a.Model) ?? models[0]);
    }
    const string AutoWarning = "자동 권한: AI가 묻지 않고 명령 실행, 파일 삭제까지 합니다. 게임이나 웹에 숨은 지시를 따르면 컴퓨터가 상할 수 있어요.";
    static string Foot() => (tools.ReadOnly ? Screen.Paint("38;2;90;200;220", "  ⏸ 계획 모드") : tools.Level switch
    {
        Level.Safe => Screen.Paint("38;2;140;200;120", "  ■ 안전"),
        Level.Auto => Screen.Red("  ▶▶▶ 자동"),
        _ => Screen.Accent("  ▶▶ 일반"),
    }) + Screen.Dim(" (shift+tab) · /도움말");
    static void Plan()
    {
        tools.ReadOnly = !tools.ReadOnly;
        Screen.Foot = Foot();
    }
    /// Shift+Tab: 일반 → 계획 → 안전 → 자동 → 일반. 한 번 눌러 바로 자동이 되지 않게 한다
    static void Cycle()
    {
        if (tools.ReadOnly) { tools.ReadOnly = false; tools.Level = Level.Safe; }
        else if (tools.Level == Level.Normal) tools.ReadOnly = true;
        else tools.Level = tools.Level == Level.Safe ? Level.Auto : Level.Normal;
        Screen.Foot = Foot();
    }
    static Level? LevelOf(string text) => text.ToLowerInvariant() switch { "safe" or "안전" => Level.Safe, "normal" or "일반" => Level.Normal, "auto" or "자동" => Level.Auto, _ => null };
    static void Usage()
    {
        Screen.Line("\"Mika Engine CLI\" [게임 이름이나 폴더]   대화하며 게임 만들기\n\"Mika Engine CLI\" [게임] -c             지난 대화 이어 가기\n\"Mika Engine CLI\" [게임] -p \"부탁\"      한 번만 시키기\n\"Mika Engine CLI\" open [폴더]          편집기로 열기");
        Screen.Line("  --ai claude|codex|gemini\n  --model 이름   (예: sonnet, sol, flash)\n  --effort low|medium|high|xhigh|max   --boost\n  --permission safe|normal|auto   (-p에서는 물을 수 없어 허락이 필요한 일은 하지 않아요)");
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
        Screen.Block(Title);
    }
    static void Title()
    {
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
        Screen.Line(Screen.Fit("  " + Screen.Bold(work.Name) + Screen.Dim("  " + Where), wide));
        Screen.Line();
    }
    /// 게임과 AI를 박스로 한눈에
    static void Status()
    {
        var files = work.Files();
        var scenes = files.Keys.Where(f => f.StartsWith("scenes/")).GroupBy(f => f.Split('/')[1]).Select(g => (Name: g.Key, Count: g.Count(f => !f.EndsWith("/_scene.mika")))).ToList();
        int step = Array.FindIndex(efforts, e => e.Id == ai.Depth) + 1;
        string[] mind = [Screen.Pad("AI", 8) + $"{ai.Name} ({ai.Program})", Screen.Pad("모델", 8) + ai.ModelName,
            Screen.Pad("생각", 8) + (ai.HasEffort ? Screen.Meter(step / 5.0, 8) + " " + Label(efforts, ai.Depth) : "AI가 알아서") + (ai.Boost ? " · 부스트" : ""), Screen.Pad("대화", 8) + (ai.Session == "" ? "아직 없음" : "이어 가는 중")];
        Screen.Block(() =>
        {
            int wide = Screen.Wide;
            var all = Screen.Panel("게임", [Screen.Bold(work.Name) + "  " + Screen.Dim(Where), Screen.Dim($"장면 {scenes.Count}   오브젝트 {scenes.Sum(s => s.Count)}   코드 {files.Where(f => f.Key.EndsWith(".mika") && f.Key != "main.mika").Sum(f => f.Value.Count(c => c == '\n')):n0}줄")], wide);
            all.AddRange(Screen.Panel("AI", mind, wide));
            foreach (string l in all) Screen.Line(l);
        });
        Usages([ai]);
    }
    static void Usages(IEnumerable<Ai> some)
    {
        var all = some.ToList();
        Screen.Block(() =>
        {
            int wide = Screen.Wide;
            foreach (var a in all) foreach (string l in Screen.Panel(a.Name + " 사용량", a.Usage.Rows(wide - 4), wide, 0, 0, 0, a.Usage.Plan)) Screen.Line(l);
        });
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
            icons = art.Draw(20);
        }
        catch (InvalidOperationException) { }       // 읽을 수 없는 그림이면 아이콘 없이 연다
    }
    static string Label((string Id, string Name)[] all, string id) => all.First(m => m.Id == id).Name;
    static string? Named(IReadOnlyList<(string Id, string Name)> all, string text) => text == "" ? null
        : all.FirstOrDefault(m => m.Id == text || m.Name.Equals(text, StringComparison.OrdinalIgnoreCase)).Id ?? all.FirstOrDefault(m => m.Id.Split('-').Contains(text.ToLowerInvariant()) || text.Length > 2 && m.Id.Contains(text, StringComparison.OrdinalIgnoreCase)).Id;

    static Brain? Named(List<Brain> all, string text) => Named([.. all.Select(b => (b.Id, b.Name))], text) is { } id ? all.Find(b => b.Id == id) : null;

    // ---- 게임 고르기 ----
    static string Projects => Path.Combine(engine.Root, "projects");
    // 편집기와 같은 목록을 쓴다. 적는 법은 src/editor/recent.mika에 있다
    static string Book => Path.Combine(engine.Root, @"data\projects.txt");
    static string[] Lines() { try { return File.ReadAllLines(Book); } catch (IOException) { return []; } }
    static List<string> Known()
    {
        var all = Lines().Where(l => l.Trim() != "").Select(l => Path.GetFullPath(l.Trim(), engine.Root)).ToList();
        if (Directory.Exists(Projects)) all.AddRange(Directory.GetDirectories(Projects).OrderByDescending(Directory.GetLastWriteTimeUtc));
        return [.. all.Distinct(StringComparer.OrdinalIgnoreCase).Where(d => File.Exists(Path.Combine(d, "project.mika")))];
    }
    /// 게임을 목록의 맨 위에 적는다. was는 이름을 바꾸기 전의 폴더
    static void Note(string folder, string was = "")
    {
        string near = Path.GetRelativePath(engine.Root, folder);
        string line = (near.StartsWith("..") || Path.IsPathRooted(near) ? folder : near).Replace('\\', '/');
        bool Same(string l, string f) => f != "" && l.Trim() != "" && Path.GetFullPath(l.Trim(), engine.Root).Equals(f, StringComparison.OrdinalIgnoreCase);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Book)!);
            File.WriteAllLines(Book, Lines().Where(l => !Same(l, folder) && !Same(l, was)).Prepend(line).Take(50));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
    /// 새 게임을 만들 폴더. 편집기에서 고른 곳
    static string Base()
    {
        string kept = Path.Combine(engine.Root, @"data\place.txt");
        try { if (File.Exists(kept) && File.ReadAllText(kept).Trim() is { Length: > 0 } at && Directory.Exists(Path.GetFullPath(at, engine.Root))) return Path.GetFullPath(at, engine.Root); } catch (IOException) { }
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Mika Projects");
    }
    static async Task<string?> Choose()
    {
        var all = Known();
        // 다른 폴더에 이름이 같은 게임이 있으면 폴더까지 보인다
        while (true)
        {
            int at = Prompt.Pick("어떤 게임을 만들까요?", [.. all.Select(d => all.Count(o => Path.GetFileName(o) == Path.GetFileName(d)) > 1 ? d : Path.GetFileName(d)), "+ 새 게임"]);
            if (at < 0) return null;
            if (at < all.Count) return all[at];
            if (await Create("") is { } made) return made;     // 새 게임의 공간을 고르다 Esc면 목록으로 돌아온다
        }
    }
    static async Task<string?> Create(string name)
    {
        name = Clean(name.Trim() == "" ? "새 게임" : name);
        // 나중에 바꿀 수 없으므로 먼저 묻는다
        int kind = Prompt.Pick("어떤 공간에서 움직이나요?", ["2D  평면", "3D  공간"]);
        if (kind < 0 && Screen.Keys) return null;
        string at = Base(), folder = Path.Combine(at, name);
        for (int n = 2; Path.Exists(folder); n++) folder = Path.Combine(at, $"{name} {n}");
        Directory.CreateDirectory(folder);
        await engine.New(folder, name, kind == 1);
        Note(folder);
        return folder;
    }
    static string Clean(string name) => string.Concat(name.Trim().Select(c => Path.GetInvalidFileNameChars().Contains(c) || c is '%' or '.' ? '_' : c));
    /// 게임 폴더와 게임 창의 제목을 새 이름으로 바꾸고, 폴더를 따라 저장한 대화와 메모도 옮긴다
    static void Rename(string to)
    {
        string name = Clean(to), from = work.Folder, old = work.Name;
        if (name == "") { Screen.Under($"새 이름을 써 주세요. 예: /이름바꾸기 별 모으기  (지금: {old})"); return; }
        if (name == old) { Screen.Under("이미 그 이름이에요."); return; }
        string parent = Path.GetDirectoryName(from)!, next = Path.Combine(parent, name);
        if (Path.Exists(next) && !next.Equals(from, StringComparison.OrdinalIgnoreCase)) { Screen.Under($"'{name}' 은(는) 이미 있어요. 다른 이름을 써 주세요."); return; }
        Remember();
        engine.Stop();
        ai.Restart();
        // 지금 폴더 안에서 켰으면 그 폴더는 옮길 수 없다
        if ((Environment.CurrentDirectory + @"\").StartsWith(from + @"\", StringComparison.OrdinalIgnoreCase)) Environment.CurrentDirectory = parent;
        try { work.Move(next); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Screen.Under(Screen.Red("이름을 바꾸지 못했어요. 터미널(엔진의 터미널 탭은 exit)이나 탐색기가 이 폴더를 쓰고 있으면 닫고 다시 해 주세요."));
            return;
        }
        Note(next, from);
        foreach (string file in new[] { "sessions.json", "memos.json" })
        {
            var all = Load(file);
            foreach (string key in all.Select(p => p.Key).Where(k => k == from || k.StartsWith(from + "|")).ToList())
                Save(file, next + key[from.Length..], (string?)all[key] ?? "");
        }
        // 편집기와 게임 창에 보이는 이름은 project.mika에 따로 적혀 있다
        string project = Path.Combine(next, "project.mika");
        if (File.Exists(project) && !name.Contains("${"))
            File.WriteAllText(project, new System.Text.RegularExpressions.Regex("""(MikaEngine\.Settings\()"(?:[^"\\]|\\.)*"(?=\s*,)""").Replace(File.ReadAllText(project), m => m.Groups[1].Value + "\"" + name + "\"", 1));
        Screen.Under($"이름을 바꿨어요: {old} → {name}  {Screen.Dim(next)}");
        if (pane != "") Tell(); else Screen.Under(Screen.Dim("편집기에서 이 게임을 열어 두었다면 닫고 다시 여세요."));
    }
    static async Task<Workspace> Open(string game)
    {
        foreach (string at in new[] { game, Path.Combine(Projects, game) }.Concat(Known().Where(d => Path.GetFileName(d).Equals(game, StringComparison.OrdinalIgnoreCase))))
        {
            if (!File.Exists(Path.Combine(at, "project.mika"))) continue;
            var found = new Workspace(at);
            // 엔진의 예전 이름으로 쓴 파일은 컴파일되지 않으므로 열 때 지금 이름으로 맞춘다
            if (found.Files().Values.Any(t => t.Contains("import SNUWFIELD"))) await engine.Check(found, default);
            return found;
        }
        throw new InvalidOperationException($"'{game}' 게임이 없어요. 새로 만들려면 mikaengine 을 켜고 '+ 새 게임'이나 /new 이름 을 쓰세요.");
    }
    /// 엔진 창에 지금 게임의 폴더를 알린다
    static void Tell()
    {
        if (pane != "") { File.WriteAllText(pane + ".new", work.Folder); File.Move(pane + ".new", pane, true); }
    }
    static void Switch(Workspace to)
    {
        Remember();
        work = tools.Work = to;
        Tell();
        Fresh();
        Head();
    }
    static void Fresh()
    {
        foreach (var a in all) { a.Restart(); a.Session = ""; }
        (seen, handover) = (null, false);
        tools.Todo = [];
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
        if (Screen.Keys && prompt != null) { Screen.Later = prompt.Later; prompt.Draw(); }
        var task = Task.Run(() => job(stop.Token));
        while (!task.IsCompleted)
        {
            bool typed = false;
            if (tools.Pending is { } question) { Answer(question, stop); Screen.Status(what); typed = true; }
            while (Screen.Keys && Console.KeyAvailable)
            {
                var k = Console.ReadKey(true);
                if (k.Key == ConsoleKey.Escape || k.Key == ConsoleKey.C && k.Modifiers == ConsoleModifiers.Control && (prompt == null || prompt.Empty)) { stop.Cancel(); Screen.Status("멈추는 중"); }
                else prompt?.Typed(k);
                typed = true;
            }
            if (Screen.Keys && prompt != null && (typed || prompt.Stale)) prompt.Draw();
            await Task.WhenAny(task, Task.Delay(15));
        }
        Screen.Status("");
        return await task;
    }
    /// AI가 허락을 구한다. 답할 사람이 없으면 거절한다
    static void Answer(Question q, CancellationTokenSource stop)
    {
        Screen.Status("");
        if (!Screen.Keys) { q.Reply(Allow.No); return; }
        // 치던 글의 Enter가 허락이 되지 않게, 먼저 온 키는 입력 줄로 보낸다
        Thread.Sleep(300);
        while (Console.KeyAvailable) prompt?.Typed(Console.ReadKey(true));
        Screen.Bare();
        Screen.Under(Screen.Bold("허락 필요: " + q.Title));
        foreach (string line in q.Detail.Split('\n')) Screen.Line("     " + Screen.Dim(line));
        int at = Prompt.Pick(q.Title, ["허락", "이번에 켠 동안 이런 일은 계속 허락", "거절"]);
        q.Reply(at == 0 ? Allow.Once : at == 1 ? Allow.Always : Allow.No);
        Screen.Under(Screen.Dim(at is 0 or 1 ? "허락했어요" : "거절했어요"));
        if (at < 0) Screen.Under(Screen.Dim("모두 멈추려면 Esc를 한 번 더 누르세요"));
    }
    /// 사용자가 입력 줄에 쓴 말. 적힌 경로와 링크의 그림을 함께 보낸다
    static async Task<bool> Say(string text)
    {
        var (shown, words) = await Seek(text);
        return await Turn(words + text, shown);
    }
    static async Task<(List<Shown> Pictures, string Words)> Seek(string text)
    {
        (List<Shown> Pictures, string Words, List<string> Notes) got;
        try { got = await Busy("붙인 것을 여는 중", stop => tools.Shown.Look(text, [work.Folder, Environment.CurrentDirectory], stop)); }
        catch (OperationCanceledException) { throw new InvalidOperationException("멈췄어요."); }
        foreach (string n in got.Notes) Screen.Under(Screen.Dim(n));
        return (got.Pictures, got.Words);
    }
    static bool planned;        // 지난번에 계획 모드로 말했다
    static bool untouched;      // 마지막 말은 AI가 답하지도 고치지도 못하고 실패했다
    /// AI가 말을 끝냈지만 일이 덜 끝났으면 이어서 할 말. 다 했거나 더 나아가지 못하면 null
    static string? Next(ref bool tried, ref int more, ref string mark)
    {
        if (tools.ReadOnly || tools.Waiting) return null;
        var rest = tools.Planned ? tools.Todo.Where(t => !t.Done).Select(t => t.Text).ToList() : [];
        if (rest.Count > 0)
        {
            // 이어서 하라고 했는데 할 일도 파일도 그대로면 멈춘다
            string now = string.Join("\n", rest) + "\n" + string.Join("\n", work.Files().Select(f => f.Key + "\n" + f.Value));
            if (now == mark || more++ == 20) { Screen.Under($"할 일이 {rest.Count}개 남았어요. \"계속\"이라고 하면 이어서 해요."); return null; }
            mark = now;
            return "todo에 남은 일이 있습니다. 이어서 하세요. 필요 없어진 일은 까닭을 말하고 todo에서 빼세요. 사용자의 답이 꼭 있어야 하면 todo에 waiting을 true로 적고 물어보세요.\n" + string.Join("\n", rest.Select(t => "[ ] " + t));
        }
        if (tried || tools.Untried < 4) return null;
        tried = true;
        return "여러 곳을 고쳤지만 마지막으로 고친 뒤에 돌려 보지 않았습니다. simulate로 고친 부분까지 가 보고 화면도 shots로 확인하세요. 이상한 것은 고치세요. 앞에서 한 설명은 되풀이하지 말고 새로 알게 된 것만 말하세요.";
    }
    static async Task<bool> Turn(string text, IReadOnlyList<Shown>? pictures = null)
    {
        pictures ??= [];
        untouched = false;
        var before = work.Files();
        await Ready(ai);
        string about = "";
        if (seen == null && (string?)Load("memos.json")[work.Folder] is { Length: > 0 } memo) about = $"사용자가 이 게임에서 늘 지켜 달라고 한 것:\n{memo}\n\n";
        if (seen == null) about += $"게임: {work.Name}\n파일:\n{work.List()}\n";
        else if (Workspace.Diff(seen, before) is { Count: > 0 } moved)
            about = "지난번 뒤로 사용자가 직접 바꾼 파일 (필요하면 다시 읽으세요):\n" + string.Join("\n", moved.Select(m => $"{m.Kind} {m.Path}")) + (moved.Any(m => m.Path.StartsWith("sources/")) ? "\n지금 있는 소스: " + string.Join(", ", work.Pictures().Select(p => p.Name)) : "") + "\n\n";
        var bad = engine.PlayProblems();
        if (bad.Count > 0) about += "사용자가 게임을 해 보는 동안 난 문제:\n" + string.Join("\n", bad) + "\n\n";
        if (handover) about += "사용자가 다른 AI와 나누던 대화를 이어받습니다. 지금까지의 대화:\n" + string.Join("\n", talk.TakeLast(12).Select(t => (t.Me ? "사용자: " : "AI: ") + (t.Text.Length > 1500 ? t.Text[..1500] + "..." : t.Text))) + "\n\n";
        if (pictures.Count > 0) about += "사용자가 이 말에 붙인 그림 (순서대로. see_image로도 볼 수 있습니다):\n" + string.Join("\n", pictures.Select(p => $"{p.Name}: {p.From} ({p.Width}x{p.Height})")) + "\n\n";
        if (tools.ReadOnly) about += "계획 모드입니다. 파일을 고치지 말고, 무엇을 어떤 순서로 어떻게 할지 부탁의 크기에 맞게 정리해서 답하세요.\n\n";
        else if (planned) about += "계획 모드가 끝났습니다. 이제 파일을 고칠 수 있습니다.\n\n";
        if (tools.Todo.Any(t => !t.Done)) about += "지난번 할 일에서 남은 것 (사용자가 이어 가기를 바라면 마저 하고, 다른 부탁이면 todo를 새로 적으세요):\n" + string.Join("\n", tools.Todo.Where(t => !t.Done).Select(t => "[ ] " + t.Text)) + "\n\n";
        planned = tools.ReadOnly;
        (tools.Planned, tools.Waiting, tools.Untried) = (false, false, 0);
        bool ok = false, stopped = false;
        string said = "";       // 이어서 시킨 것까지 모두
        string problem = "";
        try
        {
            ok = await Busy("생각하는 중", async stop =>
            {
                string say = about == "" ? text : $"<상황>\n{about.Trim()}\n</상황>\n\n{text}";
                bool first = true, tried = false;
                int tries = 1, more = 0;
                string mark = "";
                while (true)
                {
                    problem = await ai.Ask(say, first ? pictures : [], stop);
                    said += ai.Said.Trim() + "\n";
                    first = false;
                    if (stop.IsCancellationRequested) { stopped = true; return false; }
                    if (problem != "") return false;
                    // AI가 검사를 빼먹었으면 대신 해 보고, 남은 문제는 다시 맡긴다
                    if (work.Dirty) Screen.Status("검사하는 중");
                    var left = work.Dirty ? await engine.Check(work, stop) : [];
                    if (left.Count == 0)
                    {
                        if (Next(ref tried, ref more, ref mark) is not { } next) return true;
                        (say, tries) = (next, 1);
                        Screen.Status("이어서 하는 중");
                        continue;
                    }
                    foreach (string l in left.Take(5)) Screen.Under(Screen.Red(l));
                    if (tries++ == 3) { problem = "검사에서 나온 문제가 아직 남아 있어요. /undo 로 되돌리거나 다시 부탁해 주세요."; return false; }
                    Screen.Status("남은 문제를 고치는 중");
                    say = "엔진 검사에서 나온 문제입니다. 고쳐 주세요.\n" + string.Join("\n", left.Take(40));
                }
            });
        }
        catch (OperationCanceledException) { stopped = true; }
        // 멈춘 때에도 새 파일과 장면 목록은 맞춰 둔다
        if (work.Dirty) await Busy("정리하는 중", _ => engine.Check(work, default));
        var after = work.Files();
        work.Remember(before, after);
        var changed = Workspace.Diff(before, after).Where(d => d.Path != "main.mika").ToList();
        untouched = problem != "" && !stopped && said.Trim() == "" && changed.Count == 0;
        // 실패한 말을 다시 보낼 때 파일 목록과 메모가 빠지지 않게, AI가 손댄 때만 본 것으로 친다
        if (!untouched) seen = after;
        if (ok) ai.LoggedOut = false;
        Remember();
        if (said.Trim() != "")
        {
            talk.Add((true, text));
            talk.Add((false, said.Trim()));
            handover = false;
        }
        if (stopped) Screen.Under("멈췄어요.");
        if (problem != "") Screen.Under(Screen.Red(problem));
        string foot = (changed.Count > 0 ? $"파일 {changed.Count}개 바뀜   /play 해 보기   /undo 되돌리기   " : "") + (Screen.Keys ? $"{Screen.Elapsed:n0}초" : "");
        if (foot != "") Screen.Head(Screen.Dim((Screen.Keys ? "✻ " : "") + foot.TrimEnd()));
        _ = Measure(ai);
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
                Screen.Line(Screen.Dim("  줄바꿈 \\+Enter · 멈추기 Esc · 끝내기 Ctrl+C 두 번 · 말로 입력 F2\n  고르기 Shift+화살표, 모두 Ctrl+A · 복사 Ctrl+C · 잘라내기 Ctrl+X · 붙여넣기 Ctrl+V · 되돌리기 Ctrl+Z"));
                Screen.Line(Screen.Dim("  그림, 영상, 링크는 말에 함께 쓰거나 끌어다 놓기"));
                break;
            case "/play":
                if (!await Trust()) break;
                await Try("게임을 만드는 중", async stop => { await engine.Play(work, stop); return "게임을 켰어요. 해 보면서 난 문제는 다음 말에 함께 전해요."; });
                break;
            case "/stop": Screen.Under(engine.Stop() ? "게임을 껐어요." : "켜 둔 게임이 없어요."); break;
            case "/look":
                double at = double.TryParse(rest, System.Globalization.CultureInfo.InvariantCulture, out double s) ? Math.Clamp(s, 0.5, 10) : 1;
                byte[]? png = null;
                if (!await Trust()) break;
                await Try("화면을 가져오는 중", async stop => { png = await engine.Look(work, at, "", stop); return $"{at:0.#}초 뒤의 화면"; });
                if (png == null) break;
                string file = Path.Combine(engine.Work, "look.png");
                File.WriteAllBytes(file, png);
                var seen = new Art(file, true);
                Screen.Block(() => { foreach (string l in seen.Draw(Math.Min(Screen.Wide - 6, 96), true)) Screen.Line("     " + l); });
                break;
            case "/run":
                int seconds = int.TryParse(rest, out int n) ? Math.Clamp(n, 1, 30) : 3;
                bool compile = false;
                static string First(string text) => text.Split('\n') is { Length: > 40 } all ? string.Join("\n", all.Take(40)) + "\n" + Screen.Dim($"... {all.Length - 40}줄 더") : text;
                await Try("돌려 보는 중", async stop =>
                {
                    if (await engine.Check(work, stop) is { Count: > 0 } bad) return Screen.Red(string.Join("\n", bad));
                    if (await engine.Simulate(work, seconds, "", stop) is { } text) return First(text);
                    compile = true;
                    return Screen.Dim("코드가 있는 게임이라 컴파일해서 돌려요.");
                });
                if (compile && await Trust()) await Try("컴파일해서 돌려 보는 중", async stop => First((await engine.Probe(work, seconds, "", [], stop)).Text));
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
            case "/image":
                if (rest == "") { Screen.Under("무엇을 그릴지 써 주세요. 예: /그림 불 뿜는 빨간 용, 픽셀아트. 배경은 /그림 배경 노을 진 바다"); break; }
                var (given, _) = await Seek(rest);
                bool scene = rest.StartsWith("배경 ");
                var was = work.Files();
                await Try("ChatGPT가 그림을 그리는 중", async stop =>
                {
                    string name = rest.Split(',', '.', '\n')[0].Trim();
                    var made = await tools.Make(given.Count > 0 || name == "" ? "그림" : name.Length > 20 ? name[..20] : name, rest, scene, given.Count > 0 ? given[0].Name : "", 0, false, stop);
                    return $"게임 소스로 넣었어요. '{made.Name} 그림을 플레이어에 써 줘'처럼 말하면 AI가 써요. /undo 되돌리기";
                });
                work.Remember(was, work.Files());
                _ = Measure(all.OfType<Codex>().First());
                break;
            case "/sound":
                if (rest == "") { Screen.Under("어떤 소리인지 써 주세요. 예: /소리 묵직한 폭발. 배경음악은 /소리 신나는 8비트 배경음악"); break; }
                await Turn("make_sound나 make_music으로 소리를 만들어 소스에 넣기만 해 줘. 오브젝트 파일은 고치지 마. 만들 소리: " + rest);
                break;
            case "/listen":
                Listen(rest);
                break;
            case "/search":
                if (rest == "") { Screen.Under("무엇을 찾을지 써 주세요. 예: /검색 플랫폼 게임에서 점프를 기분 좋게 만드는 법"); break; }
                if (ai is Gemini) { Screen.Under("웹 검색은 Claude나 ChatGPT로 이야기할 때 돼요. /ai 로 바꿔 보세요."); break; }
                await Turn("웹에서 찾아보고, 본 곳과 함께 짧게 알려 줘. 파일은 고치지 마: " + rest);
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
                Process.Start(new ProcessStartInfo(Path.TrimEndingDirectorySeparator(work.Folder) + Path.DirectorySeparatorChar) { UseShellExecute = true })?.Dispose();
                Screen.Under("폴더를 열었어요: " + work.Folder);
                break;
            case "/rename": Rename(rest); break;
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
            case "/new":
                if (await Create(rest) is { } made) Switch(await Open(made));
                break;
            case "/open":
                string? game = rest != "" ? rest : await Choose();
                if (game != null) Switch(await Open(game));
                break;
            case "/ai": await ChangeAi(rest); break;
            case "/model": await ChangeModel(rest); break;
            case "/effort":
                if (!ai.HasEffort) { Screen.Under($"{(ai.ModelName == "" ? ai.Name : ai.ModelName)}는 생각하는 정도를 스스로 정해요."); break; }
                if (Choice("얼마나 깊게 생각할까요?", [.. efforts.Where(e => ai.Efforts.Contains(e.Id))], ai.Depth, rest) is not { } deep) break;
                ai.Effort = deep.Id;
                ai.Restart();
                Save("settings.json", "effort-" + ai.Id, deep.Id);
                Screen.Under("생각하는 정도: " + deep.Name);
                break;
            case "/boost": await Boost(rest); break;
            case "/usage":
                var there = all.Where(a => a.Find() != null).ToList();
                await Busy("사용량을 묻는 중", async _ => { await Task.WhenAll(there.Select(Measure)); return 0; });
                Usages(there);
                break;
            case "/review": await Turn("게임 코드를 살펴보고 버그, 빠진 처리, 느려질 곳을 중요한 것부터 다섯 가지 안에서 짧게 알려 줘. 파일은 고치지 마." + (rest == "" ? "" : " 특히 이것을: " + rest)); break;
            case "/mic":
                if (!Screen.Keys || prompt == null) { Screen.Under("말로 입력하기는 대화 화면에서만 돼요."); break; }
                if (!File.Exists(Voice.Model) && !await GetVoiceModel()) break;
                prompt.Listen();
                break;
            case "/permission":
                Level? chosen = LevelOf(rest);
                if (chosen == null && rest != "") { Screen.Under("안전, 일반, 자동 중 하나를 써 주세요"); break; }
                if (chosen == null)
                {
                    int picked = Prompt.Pick("AI에게 얼마나 맡길까요?", ["안전   고치거나 켜는 일은 모두 먼저 허락받기", "일반   알아서 하고, 위험한 일만 허락받기", "자동   묻지 않고 모두 하기 (위험)"], (int)tools.Level);
                    if (picked < 0) break;
                    chosen = (Level)picked;
                }
                (tools.Level, tools.ReadOnly) = (chosen.Value, false);
                Screen.Foot = Foot();
                Save("settings.json", "permission", chosen.Value.ToString().ToLowerInvariant());
                Screen.Under(chosen switch { Level.Safe => "안전 권한이에요. 고치거나 켜는 일은 모두 먼저 물어요.", Level.Auto => Screen.Red(AutoWarning), _ => "일반 권한이에요. 위험한 일만 먼저 물어요." });
                break;
            case "/memo":
                string old = (string?)Load("memos.json")[work.Folder] ?? "";
                if (rest == "") { Screen.Under(old == "" ? "적어 둔 것이 없어요. 예: /메모 적은 항상 빨간색으로" : old); break; }
                Save("memos.json", work.Folder, rest is "지우기" or "clear" ? "" : (old + "\n" + rest).Trim());
                Screen.Under(rest is "지우기" or "clear" ? "메모를 지웠어요." : "적어 뒀어요. 다음 말부터 AI가 지켜요.");
                seen = null;
                break;
            case "/compact": await Compact(); break;
            case "/copy":
                if (talk.LastOrDefault(t => !t.Me).Text is not { } said) { Screen.Under("아직 복사할 답이 없어요."); break; }
                Copy(said);
                Screen.Under("마지막 답을 복사했어요.");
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
        await Busy("검사하는 중", stop => engine.Check(work, stop));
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
        Screen.Block(() => { for (int i = 0; i < lines.Length; i++) Screen.Line(Screen.Dim($"{i + 1,6}  ") + Screen.Fit(lines[i].TrimEnd().Replace("\t", "    "), Screen.Wide - 8)); });
    }
    static string trusted = "";      // 사람이 켜도 된다고 한 게임과 그 코드
    /// 컴퓨터를 건드릴 수 있는 코드가 있으면 켜기 전에 묻는다
    static async Task<bool> Trust()
    {
        var risky = await engine.Risks(work, default);
        string now = work.Code();
        if (risky.Count == 0 || now == trusted) return true;
        Screen.Under(Screen.Red("이 게임에는 컴퓨터의 파일이나 프로그램을 다룰 수 있는 코드가 있어요.\n" + string.Join("\n", risky.Take(8))));
        if (Prompt.Pick("그래도 켤까요?", ["켜지 않기", "켜기"]) != 1) { Screen.Under("켜지 않았어요."); return false; }
        trusted = now;
        return true;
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
    static async Task Boost(string to)
    {
        var models = await Busy("모델을 확인하는 중", _ => ai.Models());
        bool on = to is "on" or "켜기" || to is not ("off" or "끄기") && !ai.Fast;
        if (on && ai.Now?.Fast != true)
        {
            var can = models.Where(m => m.Fast).Select(m => m.Name).ToList();
            Screen.Under(can.Count == 0 ? $"{ai.Name}에는 부스트가 없어요." : $"{ai.ModelName}에는 부스트가 없어요. /모델 에서 부스트가 되는 모델을 고르세요: " + string.Join(", ", can));
            return;
        }
        ai.Fast = on;
        ai.Restart();
        // Codex는 이어 가는 대화의 속도를 바꾸지 못한다. 새 대화로 옮기고 나눈 말을 전한다
        if (ai is Codex && ai.Session != "") (ai.Session, seen, handover) = ("", null, talk.Count > 0);
        Save("settings.json", "boost-" + ai.Id, on ? "on" : "off");
        Screen.Under(on ? "부스트를 켰어요. 답이 빨라지는 대신 사용량이나 추가 요금이 더 들 수 있어요." : "부스트를 껐어요.");
    }
    /// 대화를 AI가 요약하게 하고, 새 대화에 그 요약을 붙여 이어 간다
    static async Task Compact()
    {
        if (ai.Session == "") { Screen.Under("아직 요약할 대화가 없어요."); return; }
        bool was = tools.ReadOnly;
        tools.ReadOnly = true;
        string problem;
        bool stopped = false;
        try
        {
            problem = await Busy("대화를 요약하는 중", async stop =>
            {
                string p = await ai.Ask("지금까지의 대화를 새 대화에서 이어 갈 수 있게 요약해 줘. 사용자가 원한 것, 결정한 것, 바꾼 파일, 남은 일을 빠짐없이 짧게. 도구는 쓰지 마.", [], stop);
                stopped = stop.IsCancellationRequested;
                return p;
            });
        }
        finally { tools.ReadOnly = was; }
        string note = ai.Said.Trim();
        if (stopped || problem != "" || note == "") { Screen.Under(problem != "" ? Screen.Red(problem) : "요약하지 않았어요."); return; }
        Fresh();
        talk.Add((false, note));
        handover = true;
        Screen.Under("요약한 것으로 가볍게 이어 가요.");
    }
    [System.Runtime.InteropServices.DllImport("winmm", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern bool PlaySoundW(string? file, IntPtr module, uint how);
    static void Listen(string name)
    {
        var sounds = work.Pictures().Where(p => p.Sound).ToList();
        if (name == "")
        {
            PlaySoundW(null, 0, 0);
            Screen.Under(sounds.Count == 0 ? "게임에 넣은 소리가 없어요. /소리 로 만들어 보세요" : "들을 이름을 써 주세요: " + string.Join(", ", sounds.Select(p => p.Name)));
        }
        else if (sounds.Find(p => p.Name == name || $"#{p.Id}" == name) is not { } hit || work.PictureFile($"#{hit.Id}") is not { } file) Screen.Under("그런 소리가 없어요: " + name);
        else if (!file.EndsWith(".wav", StringComparison.OrdinalIgnoreCase)) Screen.Under("mp3는 편집기의 소스 창에서 들어 볼 수 있어요");
        else Screen.Under(PlaySoundW(file, 0, 0x20003) ? $"'{hit.Name}' 틀었어요. 멈추려면 /듣기" : "소리를 틀지 못했어요");
    }
    /// 음성 모델을 내려받는다. 처음 한 번만
    static async Task<bool> GetVoiceModel()
    {
        if (Prompt.Pick("말로 입력하려면 음성 모델 574MB를 huggingface.co에서 한 번 내려받아야 해요", ["내려받기", "그만두기"]) != 0) return false;
        string part = Voice.Model + ".part";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Voice.Model)!);
            long got = 0, all = 0;
            await Busy("음성 모델 내려받는 중 (Esc로 그만두기)", async stop =>
            {
                using var web = new System.Net.Http.HttpClient { Timeout = Timeout.InfiniteTimeSpan };
                using var answer = await web.GetAsync(Voice.Source, System.Net.Http.HttpCompletionOption.ResponseHeadersRead, stop);
                answer.EnsureSuccessStatusCode();
                all = answer.Content.Headers.ContentLength ?? 0;
                await using var from = await answer.Content.ReadAsStreamAsync(stop);
                await using (var to = File.Create(part))
                {
                    var block = new byte[1 << 20];
                    for (int n; (n = await from.ReadAsync(block, stop)) > 0; got += n) await to.WriteAsync(block.AsMemory(0, n), stop);
                }
                if (all > 0 && got != all) throw new IOException("다 받지 못했어요");
                File.Move(part, Voice.Model, true);
                return true;
            });
        }
        catch (OperationCanceledException) { }
        catch (Exception e) { Screen.Under(Screen.Red("내려받지 못했어요: " + e.Message)); }
        finally { File.Delete(part); }
        return File.Exists(Voice.Model);
    }
    static void Copy(string text)
    {
        using var p = Process.Start(new ProcessStartInfo("clip.exe") { UseShellExecute = false, RedirectStandardInput = true })!;
        p.StandardInput.BaseStream.Write([0xff, 0xfe, .. System.Text.Encoding.Unicode.GetBytes(text.ReplaceLineEndings("\r\n"))]);
        p.StandardInput.Close();
        p.WaitForExit(3000);
    }
    static async Task ChangeModel(string to)
    {
        ai.Need();
        var from = ai;
        var models = await Busy("모델 목록을 받는 중", _ => from.Models(to == ""));
        var pick = Named(models, to);
        // 다른 AI의 모델 이름이면 그 AI로 바꾼다
        if (pick == null && to != "")
            foreach (var a in all.Where(a => a != ai && a.Find() != null))
            {
                var others = await Busy($"{a.Name}의 모델을 찾는 중", _ => a.Models());
                if (Named(others, to) is { } there) { (from, pick) = (a, there); break; }
            }
        while (pick == null && to == "")
        {
            var others = all.Where(a => a != from && a.Find() != null).ToList();
            int name = models.Max(m => Screen.Width(m.Name)) + 3;
            int at = Prompt.Pick($"{from.Name} 모델을 고르세요", [.. models.Select(m => Screen.Pad(m.Name, name) + (m.Id == from.Model && from == ai ? "(지금) " : "") + (m.Fast ? "[부스트] " : "") + m.About), .. others.Select(a => $"{a.Name} 모델 보기 ...")], Math.Max(models.FindIndex(m => m.Id == from.Model), 0));
            if (at < 0) return;
            if (at < models.Count) { pick = models[at]; break; }
            from = others[at - models.Count];
            var next = from;
            models = await Busy("모델 목록을 받는 중", _ => next.Models());
        }
        if (pick == null) { Screen.Under("쓸 수 있는 값: " + string.Join(", ", models.Select(m => m.Name))); return; }
        Use(from, pick);
        if (from != ai) { await ChangeAi(from.Id); return; }
        SaveModel();
        ai.Restart();       // 대화는 이어진다
        Screen.Under("모델: " + pick.Name);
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
        if (next.Find() == null && !await Install(next)) return;
        bool? login = await Busy($"{next.Program}에 연결하는 중", async _ => { await Ready(next); return await next.LoggedIn(); });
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
        if (login == false) Screen.Under("아직 로그인하지 않았어요. /login 을 입력하면 브라우저에서 로그인할 수 있어요.");
        Look(ai);
    }
    static async Task<bool> Install(Ai a)
    {
        string how = "npm install -g " + a.Package;
        if (Engine.OnPath("npm.cmd") is not { } npm) { Screen.Under($"{a.Program}가 없어요. {a.Page} 에서 설치하세요."); return false; }
        if (Prompt.Pick($"{a.Program}가 없어요. 지금 설치할까요?", [$"설치하기  ({how})", "그만두기"]) != 0) { Screen.Under($"설치하지 않았어요. 직접 하려면: {how}"); return false; }
        var (code, text) = await Busy($"{a.Program}를 설치하는 중", stop => Engine.Run(npm, engine.Work, 600, stop, null, "install", "-g", a.Package));
        if (code != 0 || a.Find() == null) { Screen.Under(Screen.Red("설치하지 못했어요. " + text.Split('\n')[^1])); return false; }
        Screen.Under($"{a.Program}를 설치했어요.");
        return true;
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
            if (p.ExitCode == 0) Look(ai);
        }
        finally { if (Screen.Keys) Console.TreatControlCAsInput = true; }
    }
}
