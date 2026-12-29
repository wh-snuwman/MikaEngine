using System.Text.Json.Nodes;

namespace MikaEngine.Cli;

/// AI에게 맡기는 정도. 안전: 고치거나 켜는 일은 모두 묻는다. 일반: 위험한 일만 묻는다. 자동: 묻지 않는다
enum Level { Safe, Normal, Auto }
enum Allow { No, Once, Always }

sealed class Question(string title, string detail)
{
    public readonly string Title = title, Detail = detail;
    readonly TaskCompletionSource<Allow> answer = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public Task<Allow> Answer => answer.Task;
    public void Reply(Allow a) => answer.TrySetResult(a);
}

sealed partial class Tools
{
    Level level = Level.Normal;
    readonly HashSet<string> always = [];
    public Level Level { get => level; set { if (level != value) always.Clear(); level = value; } }
    /// 지금 답을 기다리는 물음. 화면을 맡은 쪽이 가져가 답한다
    public volatile Question? Pending;

    async Task Need(string kind, bool risky, string title, string detail)
    {
        if (Level == Level.Auto || Level == Level.Normal && !risky || always.Contains(kind)) return;
        // AI가 적은 글의 제어 문자가 화면을 속이지 못하게 한다
        var shown = string.Concat(detail.Replace("\r", "").Select(c => c == '\n' || !char.IsControl(c) && char.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.Format ? c : ' '));
        var q = new Question(title, shown.Length > 3000 ? shown[..3000] + $"\n... (모두 {shown.Length}자)" : shown);
        Pending = q;
        try
        {
            var got = await q.Answer.WaitAsync(Stop);
            if (got == Allow.No) throw new ToolError("사용자가 허락하지 않았어요.");
            if (got == Allow.Always) always.Add(kind);
        }
        finally { Pending = null; }
    }

    /// 되돌릴 수 없거나, 나중에 저절로 실행될 수 있는 파일인가
    bool Dangerous(string path)
    {
        var parts = path.Replace('\\', '/').Split('/');
        return parts.Any(p => p.Equals(".git", StringComparison.OrdinalIgnoreCase) || p.Contains('~'))
            || Path.GetExtension(path).ToLowerInvariant() is ".exe" or ".dll" or ".bat" or ".cmd" or ".ps1" or ".vbs" or ".js" or ".lnk" or ".com" or ".scr"
            || !Workspace.Tracked(path) && !path.Equals("main.mika", StringComparison.OrdinalIgnoreCase) && Work.Has(path);
    }

    /// 파일과 소스를 바꾸는 도구의 허락
    async Task Permit(string name, JsonObject args, string path)
    {
        switch (name)
        {
            case "write_file":
            case "edit_file":
                string body = name == "write_file" ? Text(args, "content") : $"- {Text(args, "old_text")}\n+ {Text(args, "new_text")}";
                bool bad = Dangerous(path);
                await Need(bad ? "danger-file" : "write", bad, $"{path} 를 {(name == "write_file" ? "쓰려고" : "고치려고")} 해요", body);
                break;
            case "delete_file":
                await Need("delete", true, $"{path} 를 지우려고 해요", Workspace.Tracked(path) ? "/undo 로 되돌릴 수 있어요" : "되돌릴 수 없어요");
                break;
            case "add_image" or "make_image" or "make_sound" or "make_music" or "add_sound":
                await Need("source", false, "게임 소스를 넣으려고 해요", $"{name} {Text(args, "name")}");
                break;
        }
    }
}
