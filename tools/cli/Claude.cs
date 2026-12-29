using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Channels;

namespace MikaEngine.Cli;

/// 설치된 Claude Code를 대화 상대로 켜 두고 말을 주고받는다. 로그인이나 API 키는 Claude Code가 알아서 한다.
sealed class Claude(Engine engine, Tools tools) : Ai(engine, tools)
{
    public override string Id => "claude";
    public override string Name => "Claude";
    public override string Program => "Claude Code";
    public override string Page => "https://claude.com/claude-code";
    Process? process;
    Channel<JsonNode> inbox = Channel.CreateUnbounded<JsonNode>();
    readonly StringBuilder trouble = new();

    public override (string Exe, string[] First)? Find()
    {
        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string? set = Environment.GetEnvironmentVariable("MIKA_CLI_CLAUDE");
        string? exe = !string.IsNullOrEmpty(set) ? (File.Exists(set) ? set : null)
            : Engine.OnPath("claude.exe") ?? new[] { Path.Combine(home, @".local\bin\claude.exe") }.FirstOrDefault(File.Exists) ?? Engine.OnPath("claude.cmd");
        return exe == null ? null : (exe, []);
    }
    public override string Package => "@anthropic-ai/claude-code";
    static readonly string[] deep = ["low", "medium", "high", "xhigh", "max"];
    public static readonly Brain First = new("claude-opus-5-6", "Opus 5.6", "", deep, false);
    /// claude-opus-5-6 은 Opus 5.6. 계정에 따라 이름에 번호가 빠져 오기도 한다
    static string? Title(string id) => System.Text.RegularExpressions.Regex.Match(id, @"^claude-([a-z]+)-(\d+)(?:-(\d{1,2}))?(?:-\d{8})?$") is { Success: true } m
        ? char.ToUpper(m.Groups[1].Value[0]) + m.Groups[1].Value[1..] + " " + m.Groups[2].Value + (m.Groups[3].Success ? "." + m.Groups[3].Value : "") : null;
    /// Claude Code를 잠깐 켜서 모델 목록과 한도를 물어본다
    async Task<List<Brain>> Ask(bool models)
    {
        var all = new List<Brain>();
        JsonObject Want(string what) => new() { ["type"] = "control_request", ["request_id"] = what, ["request"] = new JsonObject { ["subtype"] = what } };
        await Talk(["-p", "--verbose", "--input-format", "stream-json", "--output-format", "stream-json", "--tools", "", "--strict-mcp-config", "--setting-sources", "", "--disable-slash-commands", "--no-session-persistence"], null, Want("initialize"), (n, send) =>
        {
            if ((string?)n["type"] != "control_response" || n["response"] is not JsonObject r) return false;
            var body = r["response"];
            if ((string?)r["request_id"] == "initialize")
            {
                foreach (var m in body?["models"] as JsonArray ?? [])
                {
                    string id = (string?)m!["resolvedModel"] ?? (string?)m["value"] ?? "";
                    if (id == "" || (string?)m["value"] == "default" || all.Any(b => b.Id == id)) continue;
                    all.Add(new Brain(id, Title(id) ?? (string?)m["displayName"] ?? id, (string?)m["description"] ?? "",
                        [.. (m["supportedEffortLevels"] as JsonArray ?? []).Select(e => (string?)e ?? "").Where(deep.Contains)], (bool?)m["supportsFastMode"] == true));
                }
                if (models) return true;
                send(Want("get_usage"));
                return false;
            }
            var limits = body?["rate_limits"];
            Limit? Read(string key) => limits?[key] is JsonObject o && (double?)o["utilization"] is { } used ? new(used, DateTimeOffset.TryParse((string?)o["resets_at"], out var at) ? at : null) : null;
            (Usage.FiveHour, Usage.Week) = (Read("five_hour"), Read("seven_day"));
            Usage.Plan = (string?)body?["subscription_type"] ?? "";
            Usage.Why = limits == null ? "Claude 구독으로 로그인하면 한도가 보여요. /login" : "";
            return true;
        });
        return all;
    }
    public override Task Measure() => Ask(false);
    protected override async Task<List<Brain>> Fetch() => await Ask(true) is { Count: > 0 } found ? found :
        [First, new("claude-sonnet-5-6", "Sonnet 5.6", "", deep, false), new("claude-haiku-5-5", "Haiku 5.5", "", deep, false), new("claude-fable-5-2", "Fable 5.2", "", deep, true)];
    protected override string[] StatusArgs => ["auth", "status"];
    public override string[] LoginArgs => ["auth", "login"];

    async Task Start()
    {
        string exe = Need().Exe, guide = await Guide();
        var info = new ProcessStartInfo(exe)
        {
            WorkingDirectory = Engine.Work, UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
            StandardInputEncoding = new UTF8Encoding(false), StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8,
        };
        // 기본 도구는 웹에서 찾고 읽는 것만 남기고 끈다. 파일은 게임 도구로만 만진다. 사용자의 다른 설정, 확장, 메모도 읽지 않는다
        foreach (string a in new[] { "-p", "--verbose", "--input-format", "stream-json", "--output-format", "stream-json", "--include-partial-messages",
            "--tools", "WebSearch,WebFetch,Task", "--allowedTools", "mcp__mikaengine,WebSearch,WebFetch,Task", "--permission-mode", "dontAsk", "--strict-mcp-config", "--mcp-config", Tools.Config,
            "--setting-sources", "", "--disable-slash-commands", "--append-system-prompt-file", guide, "--model", Model }) info.ArgumentList.Add(a);
        if (HasEffort) { info.ArgumentList.Add("--effort"); info.ArgumentList.Add(Depth); }
        if (Boost) { info.ArgumentList.Add("--settings"); info.ArgumentList.Add("{\"fastMode\":true}"); }
        if (Session != "") { info.ArgumentList.Add("--resume"); info.ArgumentList.Add(Session); }
        // 허락을 묻는 동안 도구가 시간 초과로 끊기지 않게 한다
        info.Environment["MCP_TOOL_TIMEOUT"] = "3600000";
        var p = Process.Start(info)!;
        var box = Channel.CreateUnbounded<JsonNode>();
        lock (trouble) trouble.Clear();
        (process, inbox) = (p, box);
        p.ErrorDataReceived += (_, e) => { lock (trouble) if (e.Data != null && trouble.Length < 4000) trouble.AppendLine(e.Data); };
        p.BeginErrorReadLine();
        _ = Task.Run(async () =>
        {
            try
            {
                while (await p.StandardOutput.ReadLineAsync() is { } line)
                    try { if (JsonNode.Parse(line) is { } n) box.Writer.TryWrite(n); } catch (JsonException) { }
            }
            catch (Exception e) when (e is IOException or ObjectDisposedException or InvalidOperationException) { }
            box.Writer.TryComplete();
        });
    }
    /// 모델이나 대화를 바꾸면 다음 말부터 새로 켠다
    public override void Restart()
    {
        if (process == null) return;
        try { process.Kill(true); } catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception) { }
        process.Dispose();
        process = null;
    }

    async Task Send(JsonObject o)
    {
        await process!.StandardInput.WriteLineAsync(o.ToJsonString());
        await process.StandardInput.FlushAsync();
    }

    /// 한 번 말하고 답이 끝날 때까지 화면에 옮긴다. 문제가 있으면 그 글, 없으면 ""
    public override async Task<string> Ask(string text, IReadOnlyList<Shown> pictures, CancellationToken stop)
    {
        if (process is null or { HasExited: true }) { Restart(); await Start(); }
        bool said = false, stopped = false;
        Said = "";
        string failure = "";
        try
        {
            var content = new JsonArray(new JsonObject { ["type"] = "text", ["text"] = text });
            foreach (var p in pictures) content.Add(new JsonObject { ["type"] = "image", ["source"] = new JsonObject { ["type"] = "base64", ["media_type"] = "image/png", ["data"] = Convert.ToBase64String(await File.ReadAllBytesAsync(p.File, stop)) } });
            await Send(new JsonObject { ["type"] = "user", ["message"] = new JsonObject { ["role"] = "user", ["content"] = content } });
            var wait = stop;
            CancellationTokenSource? grace = null;
            while (true)
            {
                JsonNode n;
                try { n = await inbox.Reader.ReadAsync(wait); }
                catch (OperationCanceledException) when (!stopped)
                {
                    // 하던 말을 멈추게 하고 잠깐 기다린다
                    stopped = true;
                    grace = new CancellationTokenSource(TimeSpan.FromSeconds(6));
                    wait = grace.Token;
                    await Send(new JsonObject { ["type"] = "control_request", ["request_id"] = Guid.NewGuid().ToString("N"), ["request"] = new JsonObject { ["subtype"] = "interrupt" } });
                    continue;
                }
                catch (OperationCanceledException) { Restart(); break; }
                string type = (string?)n["type"] ?? "";
                if ((string?)n["session_id"] is { Length: > 0 } id) Session = id;
                if (type == "system" && (string?)n["subtype"] == "api_retry") Screen.Status("연결을 다시 시도하는 중");
                // 하위 에이전트가 하는 말은 옮기지 않는다. 그 도구 호출은 게임 도구 쪽에서 보인다
                if (type == "stream_event" && !stopped && n["parent_tool_use_id"] == null)
                {
                    var e = n["event"]!;
                    string kind = (string?)e["type"] ?? "";
                    if (kind == "content_block_start") Screen.Status((string?)e["content_block"]?["type"] == "tool_use" ? "코드 쓰는 중" : "생각하는 중");
                    if (kind == "content_block_delta" && (string?)e["delta"]?["type"] == "text_delta" && (string?)e["delta"]!["text"] is { } t)
                    {
                        if (!said) t = t.TrimStart();
                        if (t != "") { Screen.Say(t); Said += t; said = true; }
                    }
                    if (kind == "content_block_stop" && said) { Screen.EndSay(); Said += "\n"; said = false; }
                }
                if (type == "assistant" && !stopped)
                    foreach (var b in n["message"]?["content"] as JsonArray ?? [])
                        if ((string?)b?["type"] == "tool_use" && (string?)b["name"] is "Task" or "Agent")
                            Tools.Note("하위 에이전트", (string?)b!["input"]?["description"] ?? "");
                        else if ((string?)b?["type"] == "tool_use" && (string?)b["name"] is "WebSearch" or "WebFetch")
                            Tools.Note((string?)b!["name"] == "WebSearch" ? "웹 검색" : "웹 읽기", (string?)b["input"]?["query"] ?? (string?)b["input"]?["url"] ?? "");
                if (type == "assistant" && (string?)n["error"] is { Length: > 0 } why) failure = why;
                if (type == "result")
                {
                    var u = n["usage"];
                    Usage.Spend(((long?)u?["input_tokens"] ?? 0) + ((long?)u?["cache_creation_input_tokens"] ?? 0) + ((long?)u?["cache_read_input_tokens"] ?? 0), (long?)u?["output_tokens"] ?? 0);
                    if (Boost && (string?)n["fast_mode_state"] is { } state and not "on") Screen.Under(state == "cooldown" ? "부스트가 잠깐 쉬는 중이라 보통 속도로 답했어요." : "이 계정에서는 부스트를 쓸 수 없어서 보통 속도로 답했어요.");
                    if (stopped) break;
                    if ((bool?)n["is_error"] == true || failure != "") return Explain(failure, (string?)n["result"] ?? (string?)n["subtype"] ?? "");
                    break;
                }
            }
            grace?.Dispose();
        }
        catch (Exception e) when (e is ChannelClosedException or IOException)
        {
            string why;
            lock (trouble) why = trouble.ToString().Trim();
            Restart();
            // 사라진 대화를 이으려 했으면 새로 시작할 수 있게 한다
            if (why.Contains("No conversation found")) { Session = ""; return "이어 갈 대화가 없어요. 다시 말하면 새 대화로 시작해요."; }
            return "Claude Code가 꺼졌어요. " + why;
        }
        finally { Screen.EndSay(); }
        return "";
    }
    string Explain(string kind, string text)
    {
        if (kind == "authentication_failed" || text.Contains("authenticate") || text.Contains("/login"))
        {
            Restart();
            LoggedOut = true;
            return "Claude 로그인이 필요해요. /login 을 입력하면 브라우저에서 로그인할 수 있어요.";
        }
        return text;
    }
}
