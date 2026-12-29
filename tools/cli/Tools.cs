using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace MikaEngine.Cli;

/// AI가 쓰는 도구. 이 프로그램 안에서 도는 MCP 서버로 내준다. 이것 말고는 아무 도구도 주지 않는다.
sealed partial class Tools : IDisposable
{
    public Workspace Work;
    public CancellationToken Stop;
    readonly Engine engine;
    readonly HttpListener http = new();
    readonly SemaphoreSlim one = new(1);
    public readonly string Pass = Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
    public readonly string Config, Url;
    /// 이 주소로 부르면 도구 이름 앞에 game_을 붙인다. Gemini는 자기 도구를 막을 때 이름이 같은 read_file, write_file도 함께 뺀다
    public const string Marked = "/game";
    public bool ReadOnly;       // 계획만 세우는 중
    /// AI가 적은 할 일. 이번 부탁에서 적었거나 고쳤으면 Planned, 사용자의 답을 기다리면 Waiting
    public List<(bool Done, string Text)> Todo = [];
    public bool Planned, Waiting;
    public int Untried;         // 마지막으로 돌려 본 뒤에 고친 횟수
    public readonly Attach Shown;
    /// 설명과 바탕 그림으로 새 그림을 만들어 파일 경로를 돌려준다. 지금 누구와 이야기하든 ChatGPT가 그린다
    public Func<string, string?, bool, CancellationToken, Task<string>> Draw = (_, _, _, _) => throw new ToolError("그림을 만들 수 없어요");

    public Tools(Engine engine, Workspace work)
    {
        (this.engine, Work, Shown) = (engine, work, new(engine.Work));
        var free = new TcpListener(IPAddress.Loopback, 0);
        free.Start();
        int port = ((IPEndPoint)free.LocalEndpoint).Port;
        free.Stop();
        http.Prefixes.Add($"http://127.0.0.1:{port}/");
        http.Start();
        Url = $"http://127.0.0.1:{port}/mcp";
        Config = Path.Combine(engine.Work, $"mcp-{Environment.ProcessId}.json");
        File.WriteAllText(Config, new JsonObject { ["mcpServers"] = new JsonObject { ["mikaengine"] = new JsonObject {
            ["type"] = "http", ["url"] = Url, ["headers"] = new JsonObject { ["Authorization"] = "Bearer " + Pass } } } }.ToJsonString());
        _ = Listen();
    }
    public void Dispose()
    {
        http.Close();
        Shown.Dispose();
        File.Delete(Config);
    }

    async Task Listen()
    {
        while (http.IsListening)
        {
            HttpListenerContext c;
            try { c = await http.GetContextAsync(); }
            catch (Exception e) when (e is HttpListenerException or ObjectDisposedException or InvalidOperationException) { return; }
            _ = Task.Run(() => Answer(c));
        }
    }
    async Task Answer(HttpListenerContext c)
    {
        try
        {
            if (c.Request.Headers["Authorization"] != "Bearer " + Pass) c.Response.StatusCode = 401;
            else if (c.Request.HttpMethod != "POST") c.Response.StatusCode = 405;
            else
            {
                if (await Body(c.Request.InputStream) is not { } body) c.Response.StatusCode = 413;
                else if (JsonNode.Parse(body) is not JsonObject ask) c.Response.StatusCode = 400;
                else if (ask["id"] == null) c.Response.StatusCode = 202;
                else
                {
                    var back = new JsonObject { ["jsonrpc"] = "2.0", ["id"] = ask["id"]!.DeepClone() };
                    if (await Reply((string?)ask["method"], ask["params"], c.Request.Url!.AbsolutePath.EndsWith(Marked) ? "game_" : "") is { } result) back["result"] = result;
                    else back["error"] = new JsonObject { ["code"] = -32601, ["message"] = "Method not found" };
                    c.Response.ContentType = "application/json";
                    await c.Response.OutputStream.WriteAsync(Encoding.UTF8.GetBytes(back.ToJsonString()));
                }
            }
            c.Response.Close();
        }
        catch (Exception e) when (e is IOException or HttpListenerException or JsonException or ObjectDisposedException or InvalidOperationException) { c.Response.Abort(); }
    }
    const int most = 16_000_000;
    /// 부탁 하나의 글. 너무 길면 null
    static async Task<byte[]?> Body(Stream from)
    {
        using var all = new MemoryStream();
        var part = new byte[81920];
        for (int n; (n = await from.ReadAsync(part)) > 0;)
        {
            if (all.Length + n > most) return null;
            all.Write(part, 0, n);
        }
        return all.ToArray();
    }
    async Task<JsonNode?> Reply(string? method, JsonNode? p, string mark) => method switch
    {
        "initialize" => new JsonObject
        {
            ["protocolVersion"] = (string?)p?["protocolVersion"] ?? "2025-06-18", ["capabilities"] = new JsonObject { ["tools"] = new JsonObject() },
            ["serverInfo"] = new JsonObject { ["name"] = "mikaengine", ["version"] = "1.0" },
        },
        "ping" => new JsonObject(),
        "tools/list" => new JsonObject { ["tools"] = List(mark) },
        "tools/call" => await Call(((string?)p?["name"] ?? "") is { } name && name.StartsWith(mark) ? name[mark.Length..] : "", p?["arguments"] as JsonObject ?? []),
        _ => null,
    };

    static JsonArray List(string mark)
    {
        var all = List();
        foreach (var t in all) t!["name"] = mark + (string?)t["name"];
        return all;
    }
    static JsonArray List() =>
    [
        .. Powers(),
        Tool("list_files", "파일과 줄 수를 보여 준다. 기본은 지금 게임.", ("where", "string", "game(기본), engine(엔진 소스), samples(예제 게임)", false)),
        Tool("read_file", "파일 하나를 읽는다. 게임 파일, 또는 읽기만 되는 engine/... 과 samples/... 파일. 긴 파일은 search로 자리를 찾고 from, lines로 그 부분만 읽는다.",
            ("path", "string", "예: scenes/게임/플레이어.mika, engine/MikaEngine.mika", true), ("from", "integer", "처음 읽을 줄. 1부터", false), ("lines", "integer", "읽을 줄 수", false)),
        Tool("search", "여러 파일에서 글을 찾아 경로, 줄 번호, 그 줄을 보여 준다. 대소문자를 가리지 않는다.",
            ("query", "string", "찾을 글. 여러 개는 a|b 처럼", true), ("where", "string", "game(기본), engine(엔진 소스), samples(예제 게임)", false)),
        Tool("write_file", "파일을 새로 만들거나 전체를 바꿔 쓴다. 이미 있는 파일을 조금 고칠 때는 edit_file을 쓴다. 새 오브젝트는 파일만 쓰면 장면에 저절로 들어간다.",
            ("path", "string", "project.mika 또는 scenes/장면/이름.mika", true), ("content", "string", "파일 전체 내용", true)),
        Tool("edit_file", "파일의 한 부분을 바꾼다. old_text는 파일에 딱 한 번 나와야 한다.",
            ("path", "string", "파일 경로", true), ("old_text", "string", "지금 있는 글 그대로 (공백과 줄바꿈 포함)", true), ("new_text", "string", "바꿀 글", true)),
        Tool("delete_file", "오브젝트 파일을 지운다. 장면에서도 빠진다.", ("path", "string", "파일 경로", true)),
        Tool("check", "새 파일을 장면에 넣고, 코드와 이름을 검사하고, 짧게 돌려 보고, 필요하면 컴파일까지 해 본다. 고친 다음에는 꼭 부른다."),
        Tool("todo", "할 일 목록을 적고 고친다. 단계가 셋 이상인 일은 시작할 때 적고, 하나를 끝낼 때마다 전체 목록을 다시 보낸다. 사용자에게 진행 상황으로 보인다. 남은 일이 있으면 말을 끝내도 엔진이 이어서 하게 한다.",
            ("items", "string", "한 줄에 하나. 끝난 일은 [x], 남은 일은 [ ]로 시작한다. 예: [x] 플레이어 조작\n[ ] 적 세 종류", true), ("waiting", "boolean", "사용자의 답이 없으면 더 할 수 없을 때만 true", false)),
        Tool("simulate", "사람 대신 게임을 해 본다. 정한 입력으로 빠르게 돌리고 1초마다 변수와 달라진 오브젝트의 위치를 알려 준다. 움직임, 충돌, 점수, 장면 넘어가기, 끝나는 조건을 확인한다. shots를 쓰면 그때의 화면도 함께 본다. 실제 시간보다 빨리 끝난다.",
            ("seconds", "integer", "돌릴 시간. 1~60", true), ("input", "string", "누를 것과 시간(초). 예: right@0-2,space@1,click:0:-50@1.5,rightclick:0:0@2,mouse:120:40@0-3 (좌표는 게임 화면 좌표. mouse는 그동안 포인터를 거기 둔다)", false),
            ("shots", "string", "화면을 볼 때(초). 네 개까지. 예: 0.5,4,9.5", false)),
        Tool("look", "게임을 몇 초 돌린 뒤의 화면 한 장을 그림으로 본다. 배치, 색, 글자가 어떻게 보이는지 확인할 때 쓴다.",
            ("seconds", "number", "시작하고 몇 초 뒤의 화면인지. 0.5~60", true), ("input", "string", "그때까지 누를 것. simulate와 같다. 예: enter@0.5,right@1-3", false)),
        Tool("see_image", "그림 하나를 본다. 사용자가 붙인 그림(첨부1)이나 게임의 소스 이름을 쓴다.", ("name", "string", "첨부1 또는 소스 이름", true)),
        Tool("add_image", "사용자가 붙인 그림을 게임의 소스로 넣는다.",
            ("from", "string", "첨부1 같은 첨부 이름", true), ("name", "string", "새 소스 이름. 짧은 한국어", true), ("size", "integer", "긴 쪽의 점 수. 16~1024. 보통 게임에서 보일 크기의 두 배. 기본 256", false), ("replace", "boolean", "같은 이름의 소스가 있으면 바꾼다", false)),
        Tool("make_image", "AI로 새 그림을 만들어 게임의 소스로 넣는다. ChatGPT의 사용량을 쓰고 1분쯤 걸린다. 사용자가 그림이나 그래픽을 바라는 때에만 쓴다.",
            ("name", "string", "새 소스 이름. 짧은 한국어", true), ("prompt", "string", "무엇을 어떤 화풍, 색, 방향으로 그릴지 자세히. 한 게임의 그림은 화풍을 같게 쓴다", true), ("background", "boolean", "화면을 채우는 배경이면 true. 아니면 배경이 투명한 그림이 된다", false),
            ("from", "string", "고치거나 참고할 그림. 첨부1 또는 소스 이름", false), ("size", "integer", "긴 쪽의 점 수. 16~1024. 기본은 256, 배경은 960", false), ("replace", "boolean", "같은 이름의 소스가 있으면 바꾼다", false)),
        Tool("make_sound", "효과음을 설계해서 만들어 게임의 소스로 넣는다. 적은 설계도를 엔진이 바로 소리로 바꾼다. 기본 소리로 모자라거나 사용자가 소리를 바라는 때에 쓴다.\n" + Synth.SoundHelp,
            ("name", "string", "새 소스 이름. 짧은 한국어", true), ("recipe", "string", "설계도. 한 줄이 한 겹. 6초까지", true), ("replace", "boolean", "같은 이름의 소리가 있으면 바꾼다", false)),
        Tool("make_music", "배경음악을 작곡해서 게임의 소스로 넣는다. 처음과 끝이 이어져 되풀이된다. 가락, 화음, 베이스, 드럼을 나누어 8마디 이상 쓰면 좋다.\n" + Synth.MusicHelp,
            ("name", "string", "새 소스 이름. 짧은 한국어", true), ("bpm", "number", "빠르기. 30~300", true), ("score", "string", "악보. 한 줄이 한 악기. 120초까지", true), ("replace", "boolean", "같은 이름의 소리가 있으면 바꾼다", false)),
        Tool("add_sound", "사용자가 붙인 소리 파일(wav, mp3)을 게임의 소스로 넣는다.",
            ("from", "string", "소리1 같은 첨부 이름", true), ("name", "string", "새 소스 이름. 짧은 한국어", true), ("replace", "boolean", "같은 이름의 소리가 있으면 바꾼다", false)),
    ];
    static JsonObject Tool(string name, string about, params (string Name, string Type, string About, bool Need)[] args)
    {
        var fields = new JsonObject();
        foreach (var a in args) fields[a.Name] = new JsonObject { ["type"] = a.Type, ["description"] = a.About };
        return new JsonObject
        {
            ["name"] = name, ["description"] = about,
            ["inputSchema"] = new JsonObject { ["type"] = "object", ["properties"] = fields, ["required"] = new JsonArray([.. args.Where(a => a.Need).Select(a => (JsonNode)a.Name)]), ["additionalProperties"] = false },
        };
    }

    async Task<JsonNode> Call(string name, JsonObject args)
    {
        await Task.Delay(30);       // 도구를 부르기 전에 한 말이 화면에 먼저 나오게 한다
        await one.WaitAsync();
        try
        {
            Stop.ThrowIfCancellationRequested();
            // 검사하고 돌려 볼 때 엔진이 장면 파일을 다시 쓴다. 계획 모드에서는 사본으로 한다
            var on = ReadOnly && name is "look" or "simulate" or "check" ? engine.Aside(Work) : Work;
            if (name == "look")
            {
                double at = Math.Clamp(Number(args, "seconds"), 0.5, 60);
                string keys = Text(args, "input", false);
                Note("화면 보기", $"{at:0.#}초 뒤" + (keys == "" ? "" : $"  {keys}"));
                await Need("sim", false, "게임을 보이지 않는 곳에서 켜 화면을 보려고 해요", $"{at:0.#}초 뒤 {keys}");
                await Safe(on);
                byte[] png = await engine.Look(on, at, keys, Stop);
                Untried = 0;
                return Result([Image(png)], false);
            }
            if (name == "simulate")
            {
                int seconds = (int)Math.Clamp(Number(args, "seconds"), 1, 60);
                string input = Text(args, "input", false);
                double[] shots = [.. Text(args, "shots", false).Split([',', ' '], StringSplitOptions.RemoveEmptyEntries).Take(4)
                    .Select(s => double.TryParse(s, System.Globalization.CultureInfo.InvariantCulture, out double n) ? Math.Clamp(n, 0.1, seconds) : throw new ToolError("shots에는 초를 써 주세요. 예: 0.5,4"))];
                Note("모의 실행", $"{seconds}초  {input}" + (shots.Length > 0 ? $"  화면 {shots.Length}장" : ""));
                await Need("sim", false, "게임을 보이지 않는 곳에서 돌려 보려고 해요", $"{seconds}초 {input}");
                if (on.Dirty) await engine.Check(on, Stop);
                if (shots.Length == 0 && await engine.Simulate(on, seconds, input, Stop) is { } state) { Untried = 0; return Result(Words(state), false); }
                await Safe(on);
                var (text, seen) = await engine.Probe(on, seconds, input, shots, Stop);
                Untried = 0;
                return Result([Words(text), .. seen.Select(Image)], false);
            }
            if (name == "see_image")
            {
                string which = Text(args, "name");
                Note("그림 보기", which);
                (byte[] p, int w, int h) = Art.Load(Picture(which), which);
                (p, w, h) = Art.Shrink(p, w, h, 1024, false);
                string file = Path.Combine(engine.Work, $"see-{Environment.ProcessId}.png");
                try { Art.Save(file, p, w, h); return Result(Image(File.ReadAllBytes(file)), false); }
                finally { File.Delete(file); }
            }
            return Result(Words(await Do(name, args, on)), false);
        }
        catch (ToolError e)
        {
            Screen.Under(Screen.Dim(e.Message.Split('\n')[0]));
            return Result(Words(e.Message), true);
        }
        catch (OperationCanceledException) { return Result(Words("사용자가 멈췄어요"), true); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException or FormatException or System.ComponentModel.Win32Exception) { return Result(Words("도구를 쓰지 못했어요: " + e.Message), true); }
        finally { one.Release(); }
    }
    /// 화면을 보거나 컴파일해서 돌리려면 게임을 진짜로 켠다. AI가 쓴 코드가 사람 모르게 컴퓨터를 건드리지 못하게 한다
    async Task Safe(Workspace on)
    {
        if (await engine.Risks(on, Stop) is not { Count: > 0 } risky) return;
        try { await Need("risky", true, "파일이나 프로그램을 다루는 코드가 든 게임을 켜려고 해요", string.Join("\n", risky.Take(10))); }
        catch (ToolError e)
        {
            Untried = 0;        // 해 볼 수 없는 게임이라 더 재촉하지 않는다
            throw new ToolError(e.Message + " 엔진 기능으로 바꿀 수 있으면 바꾸세요(마우스 고정은 this.moveMouse(0, 0)):\n" + string.Join("\n", risky.Take(10)));
        }
    }
    static JsonObject Image(byte[] png) => new() { ["type"] = "image", ["data"] = Convert.ToBase64String(png), ["mimeType"] = "image/png" };
    static JsonObject Words(string text) => new() { ["type"] = "text", ["text"] = text };
    static JsonObject Result(JsonNode content, bool bad) => Result([content], bad);
    static JsonObject Result(JsonNode[] content, bool bad) => new() { ["content"] = new JsonArray(content), ["isError"] = bad };
    string Picture(string name) => Shown.Find(name)?.File ?? Work.PictureFile(name) ?? throw new ToolError($"'{name}' 그림이 없어요. list_files로 소스 이름을 확인하세요");
    /// 그림을 만들어 소스로 넣는다. 넣은 이름과 크기를 돌려준다
    public async Task<(string Name, int Width, int Height)> Make(string name, string prompt, bool background, string from, int size, bool replace, CancellationToken stop)
    {
        string? file = from == "" ? null : Picture(from);
        Screen.Status("ChatGPT가 그림을 그리는 중");
        return Keep(name, await Draw(prompt, file, background, stop), size > 0 ? size : background ? 960 : 256, !background, replace);
    }
    (string Name, int Width, int Height) Keep(string name, string file, int size, bool trim, bool replace)
    {
        (byte[] p, int w, int h) = Art.Load(file, name);
        (p, w, h) = Art.Shrink(p, w, h, Math.Clamp(size, 16, 1024), trim);
        name = Work.AddPicture(name, p, w, h, replace);
        var drawn = new Art(Work.PictureFile(name)!, !trim);
        Screen.Block(() => { foreach (string l in drawn.Draw(Math.Min(Screen.Wide - 6, trim ? 32 : 56), true)) Screen.Line("     " + l); });
        Screen.Under($"소스 \"{name}\"  {Screen.Dim($"{w}x{h}")}");
        return (name, w, h);
    }
    static string Added((string Name, int Width, int Height) p) => $"소스 \"{p.Name}\"({p.Width}x{p.Height})로 넣었습니다. 쓰려면 오브젝트의 모양을 image로, this.image = \"{p.Name}\"로 하고 onStart에서 this.loadSource(\"{p.Name}\")를 부르세요. 오브젝트 크기는 그림의 비율에 맞추세요.";
    string Heard(string name, short[] samples, bool replace, bool music)
    {
        name = Work.Add(name, ".wav", replace, at => Synth.Save(at, samples));
        string shape = Synth.Shape(samples, 40), length = $"{Synth.Seconds(samples):0.##}초";
        Screen.Under($"소스 \"{name}\"  {Screen.Dim(length)}  {Screen.Accent(shape)}");
        return Use(name, music) + $" 길이 {length}{(music ? "(짧은 곡은 45초가 넘도록 이어 붙임)" : "")}, 시간에 따른 크기 [{shape}]";
    }
    static string Use(string name, bool music) => $"소스 \"{name}\"(으)로 넣었습니다. 쓰려면 onStart에서 this.loadSource(\"{name}\")를 부른 뒤 this.{(music ? "playMusic" : "playSound")}(\"{name}\")를 부르세요.";
    internal static void Note(string what, string about = "")
    {
        Screen.Line($"{Screen.Accent("●")} {what}  {Screen.Dim(about)}");
        Screen.Status(what);
    }

    static string Text(JsonObject args, string name, bool need = true) =>
        args[name] is JsonValue v && v.TryGetValue(out string? s) ? s : need ? throw new ToolError($"{name}이(가) 필요해요") : "";
    static double Optional(JsonObject args, string name, double otherwise) => args[name] == null ? otherwise : Number(args, name);
    static double Number(JsonObject args, string name) =>
        args[name] is JsonValue v && double.TryParse(v.ToString(), System.Globalization.CultureInfo.InvariantCulture, out double n) ? n : throw new ToolError($"{name}에는 숫자가 필요해요");

    static bool Yes(JsonObject args, string name) => args[name] is JsonValue v && v.ToString() == "true";
    async Task<string> Do(string name, JsonObject args, Workspace on)
    {
        string path = name is "read_file" or "write_file" or "edit_file" or "delete_file" ? Text(args, "path") : "";
        if (ReadOnly && name is not ("list_files" or "read_file" or "search" or "check" or "todo" or "read_skill") && !(name == "db" && Text(args, "action") is "tables" or "rows")) throw new ToolError("계획 모드라 파일을 고칠 수 없어요. 무엇을 어떻게 고칠지 말로만 정리하세요");
        await Permit(name, args, path);
        if (await Power(name, args) is { } powered) return powered;
        switch (name)
        {
            case "list_files":
                string area = Text(args, "where", false);
                return area is "" or "game" ? Work.List() : new Library(engine.Root).List(area);
            case "read_file":
                int from = (int)Optional(args, "from", 1), count = (int)Optional(args, "lines", 0);
                Note("읽기", path + (from > 1 || count > 0 ? $"  {Math.Max(from, 1)}줄부터" : ""));
                var library = new Library(engine.Root);
                return Library.Part(Library.Has(path) ? library.Read(path) : Work.Read(path), from, count);
            case "search":
                string query = Text(args, "query"), inside = Text(args, "where", false);
                Note("찾기", query + (inside is "" or "game" ? "" : $"  ({inside})"));
                return Library.Search(query, inside is "" or "game" ? Work.Files().Where(f => f.Key is not ("main.mika" or "sources/index.txt")).Select(f => (f.Key, f.Value)) : new Library(engine.Root).All(inside));
            case "write_file":
            case "edit_file":
                var (before, after) = name == "write_file" ? Work.Write(path, Text(args, "content")) : Work.Edit(path, Text(args, "old_text"), Text(args, "new_text"));
                Untried++;
                if (before == "") Note("새 파일", $"{path}  {after.Count(c => c == '\n')}줄");
                else
                {
                    var lines = Screen.Compare(before.Split('\n'), after.Split('\n'));
                    Note("고침", $"{path}  +{lines.Count(l => l.Kind == '+')} -{lines.Count(l => l.Kind == '-')}");
                    Screen.Changes(before, after);
                }
                return "썼습니다";
            case "delete_file":
                Work.Delete(path);
                Note("지움", path);
                return "지웠습니다";
            case "check":
                Note("검사");
                var bad = await engine.Check(on, Stop);
                foreach (string b in bad.Take(5)) Screen.Under(Screen.Red(b));
                return bad.Count == 0 ? "문제 없음" : "문제가 있습니다:\n" + string.Join("\n", bad.Take(40));
            case "todo":
                var items = Text(args, "items").Split('\n').Select(l => l.Trim().TrimStart('-', '*').Trim()).Where(l => l != "")
                    .Select(l => (Done: l.StartsWith("[x]", StringComparison.OrdinalIgnoreCase), Text: l.StartsWith('[') && l.IndexOf(']') is > 0 and < 4 and var end ? l[(end + 1)..].Trim() : l)).Take(40).ToList();
                (Todo, Planned, Waiting) = (items, true, Yes(args, "waiting"));
                Note("할 일", $"{items.Count(i => i.Done)}/{items.Count}");
                foreach (var (done, what) in items) Screen.Under(done ? Screen.Dim("✓ " + what) : "○ " + what);
                return items.All(i => i.Done) ? "적었습니다. 모두 끝났습니다" : "적었습니다";
            case "add_image":
                string which = Text(args, "from");
                if (Shown.Find(which) is not { } given) throw new ToolError($"'{which}' 첨부가 없어요");
                Note("그림 넣기", $"{which}  {given.From}");
                return Added(Keep(Text(args, "name"), given.File, args["size"] == null ? 256 : (int)Number(args, "size"), true, Yes(args, "replace")));
            case "make_image":
                Note("그림 만들기", Text(args, "prompt"));
                return Added(await Make(Text(args, "name"), Text(args, "prompt"), Yes(args, "background"), Text(args, "from", false), args["size"] == null ? 0 : (int)Number(args, "size"), Yes(args, "replace"), Stop));
            case "make_sound":
                Note("소리 만들기", Text(args, "name"));
                return Heard(Text(args, "name"), Synth.Sound(Text(args, "recipe")), Yes(args, "replace"), false);
            case "make_music":
                Note("음악 만들기", Text(args, "name"));
                double bpm = Number(args, "bpm");
                string score = Text(args, "score");
                return Heard(Text(args, "name"), await Task.Run(() => Synth.Music(score, bpm)), Yes(args, "replace"), true);
            case "add_sound":
                string sound = Text(args, "from");
                if (Shown.Sounds.Find(s => s.Name == sound.Replace(" ", "")) is not { } file) throw new ToolError($"'{sound}' 첨부가 없어요");
                Note("소리 넣기", $"{sound}  {file.From}");
                string put = Work.Add(Text(args, "name"), Path.GetExtension(file.File).ToLowerInvariant(), Yes(args, "replace"), at => File.Copy(file.File, at));
                Screen.Under($"소스 \"{put}\"");
                return Use(put, false) + $" 배경음악이면 this.playMusic(\"{put}\")를 씁니다.";
            default:
                throw new ToolError("없는 도구예요: " + name);
        }
    }
}
