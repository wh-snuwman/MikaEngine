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
    public override Task<List<(string Id, string Name)>> Models() => Task.FromResult<List<(string, string)>>(
        [("claude-opus-5-6", "Opus 5.6"), ("claude-sonnet-5-6", "Sonnet 5.6"), ("claude-haiku-5-5", "Haiku 5.5"), ("claude-fable-5-2", "Fable 5.2")]);
    public override string[] LoginArgs => ["auth", "login"];

    async Task Start()
    {
        string exe = Need().Exe, guide = await Guide();
        var info = new ProcessStartInfo(exe)
        {
            WorkingDirectory = Engine.Work, UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
            StandardInputEncoding = new UTF8Encoding(false), StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8,
        };
        // 기본 도구는 모두 끄고 게임 도구만 준다. 사용자의 다른 설정, 확장, 메모도 읽지 않는다
        foreach (string a in new[] { "-p", "--verbose", "--input-format", "stream-json", "--output-format", "stream-json", "--include-partial-messages",
            "--tools", "", "--allowedTools", "mcp__mikaengine", "--permission-mode", "dontAsk", "--strict-mcp-config", "--mcp-config", Tools.Config,
            "--setting-sources", "", "--disable-slash-commands", "--system-prompt-file", guide, "--model", Model, "--effort", Effort }) info.ArgumentList.Add(a);
        if (Session != "") { info.ArgumentList.Add("--resume"); info.ArgumentList.Add(Session); }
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
    public override async Task<string> Ask(string text, CancellationToken stop)
    {
        if (process is null or { HasExited: true }) { Restart(); await Start(); }
        bool said = false, stopped = false;
        Said = "";
        string failure = "";
        try
        {
            await Send(new JsonObject { ["type"] = "user", ["message"] = new JsonObject { ["role"] = "user", ["content"] = new JsonArray(new JsonObject { ["type"] = "text", ["text"] = text }) } });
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
                if (type == "stream_event" && !stopped)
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
                if (type == "assistant" && (string?)n["error"] is { Length: > 0 } why) failure = why;
                if (type == "result")
                {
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
            return "Claude 로그인이 필요해요. /login 을 입력하면 브라우저에서 로그인할 수 있어요.";
        }
        return text;
    }
}
