using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Channels;

namespace Snuwfield.Cli;

/// 설치된 Claude Code를 대화 상대로 켜 두고 말을 주고받는다. 로그인이나 API 키는 Claude Code가 알아서 한다.
sealed class Claude(Engine engine, Tools tools) : IDisposable
{
    public string Model = "claude-opus-5-6", Effort = "medium", Session = "";
    Process? process;
    Channel<JsonNode> inbox = Channel.CreateUnbounded<JsonNode>();
    readonly StringBuilder trouble = new();

    public static string? Find()
    {
        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string? set = Environment.GetEnvironmentVariable("SNUW_CLAUDE");
        if (!string.IsNullOrEmpty(set)) return File.Exists(set) ? set : null;
        return Engine.OnPath("claude.exe") ?? new[] { Path.Combine(home, @".local\bin\claude.exe") }.FirstOrDefault(File.Exists) ?? Engine.OnPath("claude.cmd");
    }

    async Task Start()
    {
        string exe = Find() ?? throw new InvalidOperationException("Claude Code가 없어요. https://claude.com/claude-code 에서 설치한 뒤 다시 켜 주세요.");
        string guide = Path.Combine(engine.Work, "guide.md");
        await File.WriteAllTextAsync(guide, Rules + await engine.Guide());
        var info = new ProcessStartInfo(exe)
        {
            WorkingDirectory = engine.Work, UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
            StandardInputEncoding = new UTF8Encoding(false), StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8,
        };
        // 기본 도구는 모두 끄고 게임 도구만 준다. 사용자의 다른 설정, 확장, 메모도 읽지 않는다
        foreach (string a in new[] { "-p", "--verbose", "--input-format", "stream-json", "--output-format", "stream-json", "--include-partial-messages",
            "--tools", "", "--allowedTools", "mcp__snuwfield", "--permission-mode", "dontAsk", "--strict-mcp-config", "--mcp-config", tools.Config,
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
    public void Restart()
    {
        if (process == null) return;
        try { process.Kill(true); } catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception) { }
        process.Dispose();
        process = null;
    }
    public void Dispose() => Restart();

    async Task Send(JsonObject o)
    {
        await process!.StandardInput.WriteLineAsync(o.ToJsonString());
        await process.StandardInput.FlushAsync();
    }

    /// 한 번 말하고 답이 끝날 때까지 화면에 옮긴다. 문제가 있으면 그 글, 없으면 ""
    public async Task<string> Ask(string text, CancellationToken stop)
    {
        if (process is null or { HasExited: true }) { Restart(); await Start(); }
        bool said = false, stopped = false;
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
                        if (t != "") { if (!said) Screen.Line(); Screen.Say(t); said = true; }
                    }
                    if (kind == "content_block_stop" && said) { Screen.EndSay(); said = false; }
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

    const string Rules = """
        당신은 2D 게임 엔진 SNUWFIELD의 터미널 개발 도우미입니다. 사용자와 대화하며 열려 있는 게임 하나를 직접 만들고 고칩니다.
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
