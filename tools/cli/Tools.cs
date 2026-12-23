using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace MikaEngine.Cli;

/// AI가 쓰는 도구. 이 프로그램 안에서 도는 MCP 서버로 내준다. 이것 말고는 아무 도구도 주지 않는다.
sealed class Tools : IDisposable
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
                using var read = new StreamReader(c.Request.InputStream, Encoding.UTF8);
                var ask = JsonNode.Parse(await read.ReadToEndAsync())!;
                if (ask["id"] == null) c.Response.StatusCode = 202;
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
        Tool("list_files", "게임의 파일과 줄 수를 보여 준다."),
        Tool("read_file", "게임 파일 하나를 읽는다.", ("path", "string", "예: scenes/게임/플레이어.mika", true)),
        Tool("write_file", "파일을 새로 만들거나 전체를 바꿔 쓴다. 이미 있는 파일을 조금 고칠 때는 edit_file을 쓴다. 새 오브젝트는 파일만 쓰면 장면에 저절로 들어간다.",
            ("path", "string", "project.mika 또는 scenes/장면/이름.mika", true), ("content", "string", "파일 전체 내용", true)),
        Tool("edit_file", "파일의 한 부분을 바꾼다. old_text는 파일에 딱 한 번 나와야 한다.",
            ("path", "string", "파일 경로", true), ("old_text", "string", "지금 있는 글 그대로 (공백과 줄바꿈 포함)", true), ("new_text", "string", "바꿀 글", true)),
        Tool("delete_file", "오브젝트 파일을 지운다. 장면에서도 빠진다.", ("path", "string", "파일 경로", true)),
        Tool("check", "새 파일을 장면에 넣고, 코드와 이름을 검사하고, 짧게 돌려 보고, 필요하면 컴파일까지 해 본다. 고친 다음에는 꼭 부른다."),
        Tool("simulate", "창 없이 게임을 빠르게 돌리고 1초마다 변수와 모든 오브젝트의 위치를 알려 준다. 움직임, 충돌, 점수, 끝나는 조건을 확인할 때 쓴다.",
            ("seconds", "integer", "돌릴 시간. 1~30", true), ("input", "string", "누를 키와 시간(초). 예: right@0-2,space@1,click:0:-50@1.5 (click:x:y는 그 자리를 누르기)", false)),
        Tool("look", "게임을 몇 초 돌린 뒤의 화면을 그림으로 본다. 배치, 색, 글자가 어떻게 보이는지 확인할 때만 쓴다. 몇 초 걸린다.",
            ("seconds", "number", "시작하고 몇 초 뒤의 화면인지. 0.5~10", true), ("hold", "string", "그동안 누르고 있을 키. 예: right", false)),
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
            if (name == "look")
            {
                double at = Math.Clamp(Number(args, "seconds"), 0.5, 10);
                string hold = Text(args, "hold", false);
                Note("화면 보기", $"{at:0.#}초 뒤" + (hold == "" ? "" : $"  {hold}"));
                var keys = hold.Split([',', ' '], StringSplitOptions.RemoveEmptyEntries);
                if (keys.Any(k => !k.All(char.IsLetterOrDigit))) throw new ToolError("hold에는 키 이름만 쓸 수 있어요");
                // 화면을 보려면 게임을 진짜로 켠다. AI가 쓴 코드가 사람 모르게 컴퓨터를 건드리지 못하게 한다
                var risky = await engine.Risks(Work, Stop);
                if (risky.Count > 0) throw new ToolError("파일이나 프로그램을 다룰 수 있는 코드가 있어서 AI는 게임을 켤 수 없어요. 그 코드를 빼거나 사용자에게 /look 을 부탁하세요:\n" + string.Join("\n", risky.Take(10)));
                byte[] png = await engine.Look(Work, at, keys, Stop);
                return Result(new JsonObject { ["type"] = "image", ["data"] = Convert.ToBase64String(png), ["mimeType"] = "image/png" }, false);
            }
            if (name == "see_image")
            {
                string which = Text(args, "name");
                Note("그림 보기", which);
                (byte[] p, int w, int h) = Art.Load(Picture(which), which);
                (p, w, h) = Art.Shrink(p, w, h, 1024, false);
                string file = Path.Combine(engine.Work, $"see-{Environment.ProcessId}.png");
                try { Art.Save(file, p, w, h); return Result(new JsonObject { ["type"] = "image", ["data"] = Convert.ToBase64String(File.ReadAllBytes(file)), ["mimeType"] = "image/png" }, false); }
                finally { File.Delete(file); }
            }
            return Result(Words(await Do(name, args)), false);
        }
        catch (ToolError e)
        {
            Screen.Under(Screen.Dim(e.Message.Split('\n')[0]));
            return Result(Words(e.Message), true);
        }
        catch (OperationCanceledException) { return Result(Words("사용자가 멈췄어요"), true); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException or FormatException) { return Result(Words("도구를 쓰지 못했어요: " + e.Message), true); }
        finally { one.Release(); }
    }
    static JsonObject Words(string text) => new() { ["type"] = "text", ["text"] = text };
    static JsonObject Result(JsonNode content, bool bad) => new() { ["content"] = new JsonArray(content), ["isError"] = bad };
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
        foreach (string l in new Art(Work.PictureFile(name)!, !trim).Draw(Math.Min(Screen.Wide - 6, trim ? 32 : 56), true)) Screen.Line("     " + l);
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
    static double Number(JsonObject args, string name) =>
        args[name] is JsonValue v && double.TryParse(v.ToString(), System.Globalization.CultureInfo.InvariantCulture, out double n) ? n : throw new ToolError($"{name}에는 숫자가 필요해요");

    static bool Yes(JsonObject args, string name) => args[name] is JsonValue v && v.ToString() == "true";
    async Task<string> Do(string name, JsonObject args)
    {
        string path = name is "read_file" or "write_file" or "edit_file" or "delete_file" ? Text(args, "path") : "";
        if (ReadOnly && name is ("write_file" or "edit_file" or "delete_file" or "add_image" or "make_image" or "make_sound" or "make_music" or "add_sound")) throw new ToolError("계획 모드라 파일을 고칠 수 없어요. 무엇을 어떻게 고칠지 말로만 정리하세요");
        switch (name)
        {
            case "list_files":
                return Work.List();
            case "read_file":
                Note("읽기", path);
                return Work.Read(path);
            case "write_file":
            case "edit_file":
                var (before, after) = name == "write_file" ? Work.Write(path, Text(args, "content")) : Work.Edit(path, Text(args, "old_text"), Text(args, "new_text"));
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
                var bad = await engine.Check(Work, Stop);
                foreach (string b in bad.Take(5)) Screen.Under(Screen.Red(b));
                return bad.Count == 0 ? "문제 없음" : "문제가 있습니다:\n" + string.Join("\n", bad.Take(40));
            case "simulate":
                int seconds = (int)Math.Clamp(Number(args, "seconds"), 1, 30);
                string input = Text(args, "input", false);
                Note("모의 실행", $"{seconds}초  {input}");
                if (Work.Dirty) await engine.Check(Work, Stop);
                return await engine.Simulate(Work, seconds, input, Stop);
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
