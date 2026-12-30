using System.Text;
using System.Text.Json.Nodes;

namespace MikaEngine.Cli;

/// 게임 파일 밖의 일: 명령, 엔진 명령, DB, 스킬, 메모
sealed partial class Tools
{
    /// 메모를 적는 곳. 화면을 맡은 쪽이 정한다
    public Action<string> Memo = _ => { };

    static JsonNode[] Powers() =>
    [
        Tool("run_command", "게임 폴더에서 PowerShell 명령을 돌리고 출력을 돌려준다. git도 된다. 끝나지 않는 프로그램이나 입력을 기다리는 명령은 쓰지 않는다.",
            ("command", "string", "PowerShell 명령", true), ("seconds", "integer", "기다릴 시간. 기본 120, 600까지", false)),
        Tool("engine", "엔진 명령. play(사용자가 직접 해 보도록 화면에 게임 창 켜기. 확인에는 simulate를 쓴다), stop(켠 게임 끄기), build(exe 만들기), undo(지난 부탁으로 바뀐 것 되돌리기), redo(다시 하기). 사용자가 바랄 때만 쓴다.",
            ("action", "string", "play, stop, build, undo, redo 중 하나", true)),
        Tool("db", "게임의 DB 표를 보고 고친다. 게임이 켜져 있으면 잠겨 있다.",
            ("action", "string", "tables, rows, make_table, drop_table, add_column, drop_column, insert, update, delete", true), ("table", "string", "표 이름", false), ("db", "string", "DB 이름. 기본 main", false),
            ("column", "string", "열 이름", false), ("kind", "string", "새 열의 종류. text 또는 num", false), ("id", "integer", "고치거나 지울 행의 id", false),
            ("values", "string", "insert, update에 넣을 값. JSON 객체. 예: {\"이름\":\"민\",\"점수\":10}", false)),
        Tool("read_skill", "지침 뒤에 붙은 스킬 목록에서 하나를 읽는다.", ("name", "string", "스킬 이름", true), ("file", "string", "스킬 폴더 안의 다른 파일", false)),
        Tool("memo", "이 게임에서 다음 대화에도 지킬 것을 한 줄 적는다. 사용자가 기억해 달라고 하거나 늘 지켜야 할 것을 말했을 때 쓴다.", ("text", "string", "적을 것", true)),
    ];

    async Task<string?> Power(string name, JsonObject args)
    {
        switch (name)
        {
            case "run_command":
            {
                string command = Text(args, "command");
                int seconds = (int)Math.Clamp(Optional(args, "seconds", 120), 1, 600);
                await Need("command", true, "명령을 실행하려고 해요", command);
                Note("명령", command.Split('\n')[0]);
                string shell = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe");
                var (code, said) = await Engine.Run(shell, Work.Folder, seconds, Stop, new() { ["MIKA_CLI_TOKEN"] = "" }, "-NoProfile", "-NonInteractive", "-Command",
                    "[Console]::OutputEncoding = [Text.Encoding]::UTF8; $ProgressPreference = 'SilentlyContinue'; " + command);
                Work.Dirty = true;
                if (said.Length > 16000) said = said[..8000] + "\n... (가운데 생략) ...\n" + said[^8000..];
                return $"종료 코드 {code}\n{said}";
            }
            case "engine":
            {
                string action = Text(args, "action");
                switch (action)
                {
                    case "play":
                        await Need("play", true, "화면에 게임 창을 켜려고 해요", Work.Name);
                        await Safe(Work);
                        Note("게임 켜기");
                        await engine.Play(Work, Stop);
                        return "게임을 켰어요";
                    case "stop":
                        engine.Stop();
                        return "게임을 껐어요";
                    case "build":
                        await Need("build", false, "exe를 만들려고 해요", "엔진의 export 폴더에 같은 이름이 있으면 덮어써요");
                        Note("exe 만들기");
                        return "만들었어요: " + await engine.Export(Work, Stop);
                    case "undo" or "redo":
                        await Need("undo", false, action == "undo" ? "지난 부탁으로 바뀐 것을 되돌리려고 해요" : "되돌린 것을 다시 하려고 해요", Work.Name);
                        if ((action == "undo" ? Work.Undo() : Work.Redo()) is not { } moved) return "할 것이 없어요";
                        Work.Dirty = true;
                        Note(action == "undo" ? "되돌리기" : "다시 하기");
                        return string.Join("\n", moved.Done.Select(d => d.Path).Concat(moved.Kept.Select(k => k + " (사람이 고쳐서 그대로 둠)")));
                }
                throw new ToolError("action은 play, stop, build, undo, redo 중 하나예요");
            }
            case "db":
            {
                string action = Text(args, "action");
                bool reads = action is "tables" or "rows";
                if (!reads) await Need(action is "drop_table" or "drop_column" or "delete" ? "db-delete" : "db", action is "drop_table" or "drop_column" or "delete", "DB를 고치려고 해요", args.ToJsonString(new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
                Note("DB", action + "  " + Text(args, "table", false));
                var request = new JsonObject();
                foreach (var (key, value) in args) request[key] = value?.ToString() ?? "";
                return await engine.Database(Work, request.ToJsonString(), Stop);
            }
            case "read_skill":
                Note("스킬", Text(args, "name"));
                return Extras.Skill(Work.Folder, Text(args, "name"), Text(args, "file", false));
            case "memo":
            {
                string line = Text(args, "text").Trim();
                await Need("memo", false, "이 게임의 메모를 적으려고 해요", line);
                Note("메모", line.Split('\n')[0]);
                Memo(line);
                return "적었어요";
            }
        }
        return null;
    }
}

/// 사용자의 지침(CLAUDE.md), 게임 폴더의 지침, 스킬. 어느 AI에게나 같게 전한다
static class Extras
{
    static string Home => Environment.GetEnvironmentVariable("CLAUDE_CONFIG_DIR") is { Length: > 0 } set ? set : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".claude");

    static IEnumerable<(string Name, string Folder)> Skills(string game)
    {
        foreach (string root in new[] { Path.Combine(game, @".claude\skills"), Path.Combine(Home, "skills") })
            if (Directory.Exists(root))
                foreach (string d in Directory.GetDirectories(root).Order(StringComparer.Ordinal))
                    if (File.Exists(Path.Combine(d, "SKILL.md"))) yield return (Path.GetFileName(d), d);
    }
    static string Cut(string text, int most) => text.Length > most ? text[..most] + "\n... (길어서 여기까지)" : text;

    public static string Instructions(string game)
    {
        var s = new StringBuilder();
        foreach (var (title, file) in new[] { ("사용자의 지침", Path.Combine(Home, "CLAUDE.md")), ("이 게임 폴더의 지침", Path.Combine(game, "CLAUDE.md")), ("이 게임 폴더의 지침", Path.Combine(game, "AGENTS.md")) })
            if (File.Exists(file) && !(file.StartsWith(game) && Workspace.Linked(file))) s.Append($"\n\n# {title}\n").Append(Cut(File.ReadAllText(file), 8000));
        var list = Skills(game).DistinctBy(k => k.Name, StringComparer.OrdinalIgnoreCase).Take(40).ToList();
        if (list.Count == 0) return s.ToString();
        s.Append("\n\n# 스킬 (read_skill로 읽습니다)\n");
        foreach (var (name, folder) in list)
        {
            string about = File.ReadLines(Path.Combine(folder, "SKILL.md")).Take(20).FirstOrDefault(l => l.StartsWith("description:")) ?? "";
            s.Append($"- {name}: {Cut(about.Replace("description:", "").Trim(), 200)}\n");
        }
        return s.ToString();
    }
    public static string Skill(string game, string name, string file)
    {
        var hit = Skills(game).FirstOrDefault(k => k.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        if (hit.Folder == null) throw new ToolError($"'{name}' 스킬이 없어요");
        string root = Path.GetFullPath(hit.Folder) + Path.DirectorySeparatorChar, at = Path.GetFullPath(Path.Combine(root, file == "" ? "SKILL.md" : file));
        if (!at.StartsWith(root, StringComparison.OrdinalIgnoreCase) || !File.Exists(at) || Workspace.Linked(at)) throw new ToolError($"스킬 폴더에 그 파일이 없어요: {file}");
        return Cut(File.ReadAllText(at), 24000);
    }
}
