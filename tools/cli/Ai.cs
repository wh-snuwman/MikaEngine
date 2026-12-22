using System.Diagnostics;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace MikaEngine.Cli;

/// 대화 상대. 사용자가 설치한 공식 프로그램을 불러 쓰고, 로그인과 API 키는 그 프로그램이 알아서 한다.
abstract class Ai(Engine engine, Tools tools) : IDisposable
{
    protected readonly Engine Engine = engine;
    protected readonly Tools Tools = tools;
    public string Model = "", ModelName = "", Effort = "medium", Session = "";
    public string Said { get; protected set; } = "";        // 마지막 답

    public abstract string Id { get; }
    public abstract string Name { get; }
    public abstract string Program { get; }
    public abstract string Page { get; }
    public virtual bool HasEffort => true;
    /// 실행 파일과 맨 앞에 붙일 인자. 없으면 null
    public abstract (string Exe, string[] First)? Find();
    public abstract Task<List<(string Id, string Name)>> Models();
    /// 로그인 명령. 비어 있으면 프로그램이 로그인 명령을 주지 않는다
    public virtual string[] LoginArgs => [];
    public virtual string LoginHelp => "";
    /// 한 번 말하고 답이 끝날 때까지 화면에 옮긴다. 문제가 있으면 그 글, 없으면 ""
    public abstract Task<string> Ask(string text, CancellationToken stop);
    public virtual void Restart() { }
    public void Dispose() => Restart();

    public (string Exe, string[] First) Need() => Find() ?? throw new InvalidOperationException($"{Program}가 없어요. {Page} 에서 설치하거나 /ai 로 다른 AI를 고르세요.");
    protected async Task<string> Guide()
    {
        string guide = Path.Combine(Engine.Work, "guide.md");
        await File.WriteAllTextAsync(guide, Rules + await Engine.Guide());
        return guide;
    }
    /// npm으로 설치한 프로그램은 cmd 파일을 거치지 않고 node로 바로 켠다. cmd는 따옴표가 든 인자를 망가뜨린다
    protected static (string, string[])? Npm(string set, string name, string script)
    {
        string? js = Environment.GetEnvironmentVariable(set);
        if (string.IsNullOrEmpty(js))
        {
            if (Engine.OnPath(name + ".exe") is { } exe) return (exe, []);
            if (Engine.OnPath(name + ".cmd") is not { } cmd) return null;
            js = Path.Combine(Path.GetDirectoryName(cmd)!, "node_modules", script);
        }
        return File.Exists(js) && Engine.OnPath("node.exe") is { } node ? (node, [js]) : null;
    }

    /// 말 한마디마다 프로그램을 한 번 켜고, 한 줄에 하나씩 오는 JSON을 넘겨준다. 돌려주는 것은 오류로 나온 글
    protected async Task<string> Once(string folder, IEnumerable<string> args, Dictionary<string, string> env, string text, Action<JsonNode> each, CancellationToken stop)
    {
        var (exe, first) = Need();
        var info = new ProcessStartInfo(exe)
        {
            WorkingDirectory = folder, UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
            StandardInputEncoding = new UTF8Encoding(false), StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8,
        };
        foreach (string a in first.Concat(args)) info.ArgumentList.Add(a);
        foreach (var (k, v) in env) info.Environment[k] = v;
        using var p = Process.Start(info)!;
        using var _ = stop.Register(() => { try { p.Kill(true); } catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception) { } });
        var trouble = p.StandardError.ReadToEndAsync(CancellationToken.None);
        try
        {
            await p.StandardInput.WriteAsync(text);
            p.StandardInput.Close();
        }
        catch (IOException) { }         // 켜지자마자 꺼졌다. 까닭은 오류 글에 있다
        while (await p.StandardOutput.ReadLineAsync(CancellationToken.None) is { } line)
        {
            if (stop.IsCancellationRequested || !line.StartsWith('{')) continue;
            try { if (JsonNode.Parse(line) is { } n) each(n); } catch (JsonException) { }
        }
        await p.WaitForExitAsync(CancellationToken.None);
        return p.ExitCode == 0 ? "" : (await trouble).Trim();
    }
    protected async Task<string> Output(params string[] args)
    {
        var (exe, first) = Need();
        var (code, text) = await Engine.Run(exe, Engine.Work, 30, default, null, [.. first, .. args]);
        return code == 0 ? text : throw new InvalidOperationException($"{Program}에서 모델 목록을 받지 못했어요. {text.Split('\n')[^1]}");
    }
    protected void Speak(string text)
    {
        Screen.Say(text);
        Said += text;
    }

    const string Rules = """
        당신은 2D 게임 엔진 Mika Engine의 터미널 개발 도우미입니다. 사용자와 대화하며 열려 있는 게임 하나를 직접 만들고 고칩니다.
        게임은 Mika 언어로 쓰고, 오브젝트 하나가 파일 하나입니다. 파일은 주어진 도구로만 읽고 씁니다.

        # 일하는 방법
        - 고치기 전에 관련된 파일을 읽습니다. 있는 파일은 edit_file로 필요한 곳만 고칩니다.
        - 고친 뒤에는 check를 부르고, 문제가 나오면 스스로 고친 다음 다시 check를 부릅니다. 문제가 남은 채로 끝내지 않습니다.
        - 움직임이나 규칙을 바꿨으면 simulate로 정말 그렇게 되는지 확인합니다. 배치나 색처럼 눈으로 봐야 하는 것만 look을 씁니다.
        - 부탁받은 것만 합니다. 질문이면 파일을 고치지 않고 답합니다. 크게 갈리는 선택이 있을 때만 짧게 하나 묻고, 나머지는 알아서 정합니다.
        - 새 장면은 scenes/새이름/ 에 오브젝트 파일을 쓰면 생깁니다. 변수는 project.mika에서 더합니다. main.mika는 엔진이 만듭니다.
        - _scene.mika는 배경색, 그리는 순서, 처음에 나오지 않는 오브젝트(game.add 대신 game.addInactive)를 바꿀 때만 고칩니다.
        - 확인하지 않은 것을 확인했다고 하지 않습니다.

        # 말하는 방법
        - 한국어로 짧게, 무엇이 어떻게 달라졌는지 게임을 하는 사람의 눈으로 말합니다. 코드를 답에 다시 붙이지 않습니다.
        - 터미널이라 표와 제목은 쓰지 않습니다. 이모지도 쓰지 않습니다.


        """;
}

/// ChatGPT. OpenAI의 Codex CLI로 연결한다
sealed class Codex(Engine engine, Tools tools) : Ai(engine, tools)
{
    public override string Id => "codex";
    public override string Name => "ChatGPT";
    public override string Program => "Codex";
    public override string Page => "https://developers.openai.com/codex/cli";
    public override (string Exe, string[] First)? Find() => Npm("MIKA_CLI_CODEX", "codex", @"@openai\codex\bin\codex.js");
    public override string[] LoginArgs => ["login"];
    public override async Task<List<(string Id, string Name)>> Models()
    {
        string text = await Output("debug", "models");
        // 경고가 앞뒤로 섞여 나올 수 있다. 목록은 한 줄짜리 JSON이다
        var all = JsonNode.Parse(text.Split('\n').First(l => l.StartsWith("{\"models\"")))!["models"]!.AsArray();
        return [.. all.Where(m => (string?)m!["visibility"] == "list").Select(m => ((string)m!["slug"]!, (string?)m["display_name"] ?? (string)m["slug"]!))];
    }

    // 게임 도구만 남기고 끈다. 사용자의 Codex 설정, 플러그인, 앱도 읽지 않는다
    static readonly string[] off = ["shell_tool", "unified_exec", "plugins", "remote_plugin", "multi_agent", "image_generation", "hooks", "browser_use", "computer_use", "in_app_browser", "apps", "tool_suggest", "skill_search", "skill_mcp_dependency_install", "goals", "sleep_tool"];
    public override async Task<string> Ask(string text, CancellationToken stop)
    {
        string guide = await Guide(), problem = "";
        Said = "";
        var args = new List<string> { "exec" };
        if (Session != "") args.Add("resume");
        args.AddRange(["--json", "--skip-git-repo-check", "--ignore-user-config", "-m", Model]);
        foreach (string f in off) args.AddRange(["--disable", f]);
        void Set(string key, JsonNode value) => args.AddRange(["-c", key + "=" + value.ToJsonString(new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping })]);
        Set("model_reasoning_effort", Effort);
        Set("model_instructions_file", guide.Replace('\\', '/'));
        Set("sandbox_mode", "read-only");
        Set("approval_policy", "never");
        Set("web_search", "disabled");
        Set("project_doc_max_bytes", 0);
        Set("skills.include_instructions", false);
        Set("mcp_servers.mikaengine.url", Tools.Url);
        Set("mcp_servers.mikaengine.bearer_token_env_var", "MIKA_CLI_TOKEN");
        Set("mcp_servers.mikaengine.default_tools_approval_mode", "approve");
        Set("mcp_servers.mikaengine.tool_timeout_sec", 300);
        if (Session != "") args.Add(Session);
        args.Add("-");
        string trouble = await Once(Engine.Work, args, new() { ["MIKA_CLI_TOKEN"] = Tools.Pass }, text, n =>
        {
            switch ((string?)n["type"])
            {
                case "thread.started": Session = (string?)n["thread_id"] ?? Session; break;
                case "item.completed" when n["item"] is { } i && (string?)i["type"] == "agent_message":
                    Speak((string?)n["item"]!["text"] + "\n");
                    Screen.EndSay();
                    break;
                case "item.started" or "item.completed" or "turn.started": Screen.Status("생각하는 중"); break;
                case "error": problem = (string?)n["message"] ?? ""; break;
                case "turn.failed": problem = (string?)n["error"]?["message"] ?? problem; break;
                case "turn.completed": problem = ""; break;
            }
        }, stop);
        if (stop.IsCancellationRequested) return "";
        if (problem == "") problem = trouble;
        if (problem.Contains("401") || problem.Contains("not logged in", StringComparison.OrdinalIgnoreCase)) return "ChatGPT 로그인이 필요해요. /login 을 입력하면 브라우저에서 로그인할 수 있어요.";
        if (problem.Contains("no rollout found")) { Session = ""; return "이어 갈 대화가 없어요. 다시 말하면 새 대화로 시작해요."; }
        return problem;
    }
}

/// Gemini. Google의 Gemini CLI로 연결한다
sealed class Gemini(Engine engine, Tools tools) : Ai(engine, tools)
{
    public override string Id => "gemini";
    public override string Name => "Gemini";
    public override string Program => "Gemini CLI";
    public override string Page => "https://geminicli.com";
    public override bool HasEffort => false;
    public override (string Exe, string[] First)? Find() => Npm("MIKA_CLI_GEMINI", "gemini", @"@google\gemini-cli\bundle\gemini.js");
    public override string LoginHelp => "Gemini CLI는 이제 개인 Google 로그인을 받지 않아요. aistudio.google.com 에서 만든 키를 GEMINI_API_KEY 환경 변수로 직접 넣고 터미널을 새로 열어 주세요. 여기에는 키를 입력하지 마세요.";
    public override async Task<List<(string Id, string Name)>> Models()
    {
        // 모델마다 "아이디 (이름)" 한 줄이 줄 맨 앞에 온다
        var all = (await Output("--list-models")).Split('\n').Select(l => System.Text.RegularExpressions.Regex.Match(l, @"^([a-z][\w.-]*) \((.+)\)$")).Where(m => m.Success)
            .Select(m => (m.Groups[1].Value, m.Groups[1].Value == "auto" ? "Gemini 자동" : m.Groups[2].Value)).ToList();
        return all.Count > 0 ? all : [("auto", "Gemini 자동")];
    }

    public override async Task<string> Ask(string text, CancellationToken stop)
    {
        string folder = Path.Combine(Engine.Work, "gemini"), rules = Path.Combine(Engine.Work, "gemini.toml"), problem = "";
        Said = "";
        Directory.CreateDirectory(Path.Combine(folder, ".gemini"));
        File.WriteAllText(Path.Combine(folder, @".gemini\settings.json"), new JsonObject
        {
            ["privacy"] = new JsonObject { ["usageStatisticsEnabled"] = false },
            ["mcpServers"] = new JsonObject { ["mikaengine"] = new JsonObject { ["httpUrl"] = Tools.Url + Tools.Marked, ["headers"] = new JsonObject { ["Authorization"] = "Bearer $MIKA_CLI_TOKEN" }, ["trust"] = true } },
            ["mcp"] = new JsonObject { ["allowed"] = new JsonArray("mikaengine") },
        }.ToJsonString());
        // 게임 도구만 허락한다
        File.WriteAllText(rules, "[[rule]]\ntoolName = \"*\"\ndecision = \"deny\"\npriority = 100\n\n[[rule]]\ntoolName = \"*\"\nmcpName = \"mikaengine\"\ndecision = \"allow\"\npriority = 200\n");
        var args = new List<string> { "-m", Model, "-o", "stream-json", "-e", "none", "--admin-policy", rules };
        if (Session != "") args.AddRange(["-r", Session]);
        args.AddRange(["-p", ""]);
        // 믿는 폴더로 두는 것은 방금 만든 이 작업 폴더뿐이다. 그래야 위의 설정을 읽는다
        string trouble = await Once(folder, args, new() { ["MIKA_CLI_TOKEN"] = Tools.Pass, ["GEMINI_SYSTEM_MD"] = await Guide(), ["GEMINI_CLI_TRUST_WORKSPACE"] = "true" }, text, n =>
        {
            switch ((string?)n["type"])
            {
                case "init": Session = (string?)n["session_id"] ?? Session; break;
                case "message" when (string?)n["role"] == "assistant": Speak((string?)n["content"] ?? ""); break;
                case "tool_use": Screen.EndSay(); Said += "\n"; break;
                case "tool_result": Screen.Status("생각하는 중"); break;
                case "result": Screen.EndSay(); problem = (string?)n["status"] == "success" ? "" : (string?)n["error"]?["message"] ?? "Gemini가 답하지 못했어요."; break;
            }
        }, stop);
        Screen.EndSay();
        if (stop.IsCancellationRequested) return "";
        if (problem == "") problem = trouble;
        if (problem.Contains("Auth method") || problem.Contains("API key") || problem.Contains("API_KEY")) return "Gemini를 쓰려면 키가 필요해요. /login 에서 방법을 볼 수 있어요.";
        if (problem.Contains("Error resuming session")) { Session = ""; return "이어 갈 대화가 없어요. 다시 말하면 새 대화로 시작해요."; }
        return problem;
    }
}
