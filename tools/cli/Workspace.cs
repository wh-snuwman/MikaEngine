using System.Text;

namespace MikaEngine.Cli;

/// 부탁을 잘못 들어준 것이 아니라 AI가 고쳐서 다시 부르면 되는 문제
sealed class ToolError(string message) : Exception(message);

/// 게임 폴더 하나. AI는 여기 있는 게임 파일만 읽고 쓴다.
sealed class Workspace(string folder)
{
    public string Folder { get; } = Path.GetFullPath(folder);
    public string Name => Path.GetFileName(Folder);
    public bool Dirty;                                  // 고친 뒤 아직 검사하지 않았다

    /// 지금 있는 게임 파일: 경로 -> 내용. 자동으로 만드는 main.mika도 되돌리기에 필요해서 함께 담는다
    public SortedDictionary<string, string> Files()
    {
        var all = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (string name in new[] { "main.mika", "project.mika" }) Add(name);
        string scenes = Path.Combine(Folder, "scenes");
        if (Directory.Exists(scenes))
            foreach (string dir in Directory.GetDirectories(scenes))
                foreach (string file in Directory.GetFiles(dir, "*.mika")) Add($"scenes/{Path.GetFileName(dir)}/{Path.GetFileName(file)}");
        return all;
        void Add(string path)
        {
            string at = Path.Combine(Folder, path);
            if (File.Exists(at)) all[path] = File.ReadAllText(at);
        }
    }
    public string List()
    {
        var s = new StringBuilder();
        foreach (var (path, text) in Files()) if (path != "main.mika") s.Append(path).Append($"  ({text.Count(c => c == '\n')}줄)\n");
        string sources = Path.Combine(Folder, "sources");
        if (Directory.Exists(sources)) foreach (string f in Directory.GetFiles(sources)) s.Append($"sources/{Path.GetFileName(f)}  (소스 파일. 읽기 전용)\n");
        return s.ToString();
    }

    /// 쓸 수 있는 경로만 실제 경로로 바꾼다
    string At(string path, bool write)
    {
        path = path.Replace('\\', '/');
        var parts = path.Split('/');
        bool plain = parts.All(p => p.Length > 0 && p.Trim() == p && !p.EndsWith('.') && p.IndexOfAny(Path.GetInvalidFileNameChars()) < 0);
        if (!plain || path != "project.mika" && path != "main.mika" && !(parts.Length == 3 && parts[0] == "scenes" && parts[2].EndsWith(".mika")))
            throw new ToolError($"쓸 수 없는 경로예요: {path}. project.mika 또는 scenes/장면/이름.mika 만 됩니다");
        if (write && path == "main.mika") throw new ToolError("main.mika는 엔진이 만들어요. 고치지 않아도 됩니다");
        // 폴더 바깥으로 이어진 바로 가기는 따라가지 않는다
        string at = Folder;
        foreach (string p in parts)
        {
            at = Path.Combine(at, p);
            if (Path.Exists(at) && (File.GetAttributes(at) & FileAttributes.ReparsePoint) != 0) throw new ToolError("바로 가기로 이어진 파일은 쓸 수 없어요: " + path);
        }
        return at;
    }
    static string Clean(string text) => text.Replace("\r", "").TrimEnd() + "\n";

    public string Read(string path)
    {
        string at = At(path, false);
        return File.Exists(at) ? File.ReadAllText(at).Replace("\r", "") : throw new ToolError($"{path} 파일이 없어요. list_files로 확인하세요");
    }
    public (string Before, string After) Write(string path, string text)
    {
        string at = At(path, true), before = File.Exists(at) ? File.ReadAllText(at).Replace("\r", "") : "";
        Directory.CreateDirectory(Path.GetDirectoryName(at)!);
        text = Clean(text);
        File.WriteAllText(at, text);
        Dirty = true;
        return (before, text);
    }
    public (string Before, string After) Edit(string path, string old, string fresh)
    {
        string text = Read(path);
        (old, fresh) = (old.Replace("\r", ""), fresh.Replace("\r", ""));
        if (old == "") throw new ToolError("old_text가 비어 있어요");
        int at = text.IndexOf(old, StringComparison.Ordinal);
        if (at < 0) throw new ToolError($"{path}에 그 글이 없어요. read_file로 지금 내용을 확인하세요");
        if (text.IndexOf(old, at + 1, StringComparison.Ordinal) >= 0) throw new ToolError($"{path}에 같은 글이 여러 군데 있어요. 앞뒤 줄을 더 넣어 하나만 가리키게 하세요");
        return Write(path, text[..at] + fresh + text[(at + old.Length)..]);
    }
    public void Delete(string path)
    {
        string at = At(path, true);
        if (path == "project.mika") throw new ToolError("project.mika는 지울 수 없어요");
        if (!File.Exists(at)) throw new ToolError($"{path} 파일이 없어요");
        File.Delete(at);
        Sweep(at);
        Dirty = true;
    }
    static void Sweep(string at)
    {
        string dir = Path.GetDirectoryName(at)!;
        if (Path.GetFileName(Path.GetDirectoryName(dir)) == "scenes" && !Directory.EnumerateFileSystemEntries(dir).Any()) Directory.Delete(dir);
    }

    // ---- 되돌리기 ----
    sealed record Step(SortedDictionary<string, string> Before, SortedDictionary<string, string> After);
    readonly Stack<Step> steps = new(), undone = new();

    /// 한 번의 부탁으로 바뀐 것: 경로와 +(새 파일) ~(고침) -(지움)
    public static List<(char Kind, string Path)> Diff(SortedDictionary<string, string> before, SortedDictionary<string, string> after)
    {
        var all = new List<(char, string)>();
        foreach (string path in before.Keys.Union(after.Keys).Order(StringComparer.Ordinal))
        {
            bool was = before.TryGetValue(path, out var a), now = after.TryGetValue(path, out var b);
            if (a != b) all.Add((!was ? '+' : !now ? '-' : '~', path));
        }
        return all;
    }
    public void Remember(SortedDictionary<string, string> before, SortedDictionary<string, string> after)
    {
        if (Diff(before, after).Count == 0) return;
        steps.Push(new(before, after));
        undone.Clear();
    }
    /// 마지막 부탁으로 바뀐 것
    public (SortedDictionary<string, string> Before, SortedDictionary<string, string> After)? Last => steps.TryPeek(out var s) ? (s.Before, s.After) : null;
    /// 마지막 부탁 하나를 되돌린다. 그 뒤에 사람이 고친 파일은 그대로 두고 이름을 알려 준다
    public (List<(char Kind, string Path)> Done, List<string> Kept)? Undo()
    {
        if (!steps.TryPop(out var step)) return null;
        undone.Push(step);
        return Move(step.After, step.Before);
    }
    /// 되돌린 것을 다시 한다
    public (List<(char Kind, string Path)> Done, List<string> Kept)? Redo()
    {
        if (!undone.TryPop(out var step)) return null;
        steps.Push(step);
        return Move(step.Before, step.After);
    }
    (List<(char Kind, string Path)>, List<string>) Move(SortedDictionary<string, string> from, SortedDictionary<string, string> to)
    {
        var now = Files();
        var done = new List<(char, string)>();
        var kept = new List<string>();
        foreach (var (kind, path) in Diff(from, to))
        {
            if (now.GetValueOrDefault(path) != from.GetValueOrDefault(path) && path != "main.mika" && !path.EndsWith("/_scene.mika")) { kept.Add(path); continue; }
            string at = Path.Combine(Folder, path);
            if (to.TryGetValue(path, out var text))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(at)!);
                File.WriteAllText(at, text);
            }
            else if (File.Exists(at)) { File.Delete(at); Sweep(at); }
            done.Add((kind, path));
        }
        return (done, kept);
    }
}
