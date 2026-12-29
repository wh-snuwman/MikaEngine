using System.Text;

namespace MikaEngine.Cli;

/// 부탁을 잘못 들어준 것이 아니라 AI가 고쳐서 다시 부르면 되는 문제
sealed class ToolError(string message) : Exception(message);

/// 소스 저장소에 있는 그림이나 소리 하나. 형식은 src\core\sources.mika 와 같다
sealed record Picture(int Id, string Name, string File)
{
    public bool Sound => File.EndsWith(".wav", StringComparison.OrdinalIgnoreCase) || File.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase);
}

/// 게임 폴더 하나. AI는 여기 있는 게임 파일만 읽고 쓴다.
sealed class Workspace(string folder)
{
    public string Folder { get; private set; } = Path.GetFullPath(folder);
    /// 게임 폴더를 옮긴다. 되돌리기 기록은 게임 안의 경로라 그대로 남는다
    public void Move(string to)
    {
        if (to.Equals(Folder, StringComparison.OrdinalIgnoreCase))
        {
            // 대소문자만 바꿀 때는 다른 이름을 거친다
            string middle = Folder + ".rename";
            Directory.Move(Folder, middle);
            Directory.Move(middle, to);
        }
        else Directory.Move(Folder, to);
        Folder = to;
    }
    public string Name => Path.GetFileName(Folder);
    public bool Dirty;                                  // 고친 뒤 아직 검사하지 않았다

    const string Index = "sources/index.txt";
    /// 지금 있는 게임 파일: 경로 -> 내용. 자동으로 만드는 main.mika와 소스 목록도 되돌리기에 필요해서 함께 담는다
    public SortedDictionary<string, string> Files()
    {
        var all = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (string name in new[] { "main.mika", "project.mika", Index }) Add(name);
        string scenes = Path.Combine(Folder, "scenes");
        if (Directory.Exists(scenes) && !Linked(scenes))
            foreach (string dir in Directory.GetDirectories(scenes).Where(d => !Linked(d)))
                foreach (string file in Directory.GetFiles(dir, "*.mika")) Add($"scenes/{Path.GetFileName(dir)}/{Path.GetFileName(file)}");
        return all;
        void Add(string path)
        {
            string at = Path.Combine(Folder, path);
            if (File.Exists(at) && !Linked(at)) all[path] = File.ReadAllText(at);
        }
    }
    /// 게임 폴더의 모든 코드. 장면 밖의 파일도 import할 수 있으므로, 켜도 되는지 물은 뒤 코드가 바뀌었는지는 이것으로 본다
    public string Code() => Folder + "\n" + string.Join("\n", All(Folder).Where(f => f.EndsWith(".mika", StringComparison.OrdinalIgnoreCase)).Select(f => f + "\n" + File.ReadAllText(f)));
    /// 코드와, 그림과 소리 같은 나머지 파일이 바뀐 때
    public string Stamp() => Code() + "\n" + string.Join("\n", All(Folder).Where(f => Path.GetFileName(f) != "save.txt" && !f.StartsWith(Path.Combine(Folder, "db") + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)).Select(f => new FileInfo(f)).Select(f => $"{f.FullName} {f.Length} {f.LastWriteTimeUtc.Ticks}"));
    /// 폴더 안의 모든 파일. 바깥으로 이어진 바로 가기는 따라가지 않는다
    static IEnumerable<string> All(string folder) =>
        Directory.GetFiles(folder).Where(f => !Linked(f)).Order(StringComparer.Ordinal).Concat(Directory.GetDirectories(folder).Where(d => !Linked(d)).Order(StringComparer.Ordinal).SelectMany(All));
    public string List()
    {
        var s = new StringBuilder();
        foreach (var (path, text) in Files()) if (path is not ("main.mika" or Index)) s.Append(path).Append($"  ({text.Count(c => c == '\n')}줄)\n");
        foreach (string other in Others()) s.Append(other).Append('\n');
        foreach (var p in Pictures()) s.Append($"소스 \"{p.Name}\"  ({(p.Sound ? "소리. playSound나 playMusic에 쓴다" : "그림. see_image로 볼 수 있음")})\n");
        return s.ToString();
    }

    // ---- 소스 저장소 ----
    static bool Plain(string p) => p.Length > 0 && p.Trim() == p && !p.EndsWith('.') && p.IndexOfAny(Path.GetInvalidFileNameChars()) < 0;
    internal static bool Linked(string at) => Path.Exists(at) && (File.GetAttributes(at) & FileAttributes.ReparsePoint) != 0;
    public List<Picture> Pictures()
    {
        string at = Path.Combine(Folder, Index);
        if (!File.Exists(at) || Linked(Path.Combine(Folder, "sources")) || Linked(at)) return [];
        return [.. File.ReadAllText(at).Replace("\r", "").Split('\n').Select(l => l.Split('\t')).Where(p => p.Length == 3 && int.TryParse(p[0], out int id) && id > 0 && Plain(p[2])).Select(p => new Picture(int.Parse(p[0]), p[1], p[2]))];
    }
    /// 이름이나 번호로 찾은 소스의 파일. 폴더 바깥으로 이어진 것은 열지 않는다
    public string? PictureFile(string name)
    {
        var all = Pictures();
        if ((all.Find(p => p.Name == name) ?? all.Find(p => name == $"{p.Id}" || name == $"#{p.Id}" || name == p.File)) is not { } hit) return null;
        string folder = Path.Combine(Folder, "sources"), at = Path.Combine(folder, hit.File);
        return File.Exists(at) && !Linked(folder) && !Linked(at) ? at : null;
    }
    public string AddPicture(string name, byte[] all, int w, int h, bool replace) => Add(name == "" ? "그림" : name, ".png", replace, at => Art.Save(at, all, w, h));
    /// 파일을 소스로 넣고 정해진 이름을 돌려준다. replace면 같은 이름의 소스가 새 파일을 가리키게 한다. 예전 파일은 되돌릴 때 쓰도록 남긴다
    public string Add(string name, string kind, bool replace, Action<string> save)
    {
        string folder = Path.Combine(Folder, "sources"), at = Path.Combine(Folder, Index);
        if (Linked(folder) || Linked(at)) throw new ToolError("바로 가기로 이어진 소스 폴더에는 쓸 수 없어요");
        Directory.CreateDirectory(folder);
        var lines = (File.Exists(at) ? File.ReadAllText(at) : "next\t1\n").Replace("\r", "").Split('\n', StringSplitOptions.RemoveEmptyEntries).ToList();
        var there = Pictures();
        int n = 1;
        while (Directory.EnumerateFiles(folder, $"ai-{n}.*").Any()) n++;
        string file = $"ai-{n}{kind}";
        save(Path.Combine(folder, file));
        name = string.Concat(name.Where(c => !char.IsControl(c) && c is not ('"' or '\\'))).Trim();
        if (name == "") name = "소스";
        if (replace && there.Find(p => p.Name == name && p.Sound == (kind != ".png")) is { } old) lines[lines.FindIndex(l => l.StartsWith(old.Id + "\t") && l.EndsWith("\t" + old.File))] = $"{old.Id}\t{name}\t{file}";
        else
        {
            string free = name;
            for (int i = 2; there.Any(p => p.Name == free || $"{p.Id}" == free); i++) free = $"{name} {i}";
            name = free;
            int next = lines.Where(l => l.StartsWith("next\t")).Select(l => int.TryParse(l[5..], out int v) ? v : 1).Append(1).Concat(there.Select(p => p.Id + 1)).Max();
            lines.RemoveAll(l => l.StartsWith("next\t"));
            lines.Insert(0, $"next\t{next + 1}");
            lines.Add($"{next}\t{name}\t{file}");
        }
        // 편집기가 반쯤 쓴 목록을 읽지 않게 한 번에 바꾼다
        File.WriteAllText(at + ".new", string.Join("\n", lines) + "\n");
        File.Move(at + ".new", at, true);
        return name;
    }

    /// 되돌리기가 지켜 주는 파일
    public static bool Tracked(string path)
    {
        var p = path.Replace('\\', '/').Split('/');
        return p is ["project.mika"] || p is ["scenes", _, var f] && f.EndsWith(".mika");
    }
    public bool Has(string path) => File.Exists(At(path, false));
    /// 되돌리기가 지키지 않는 그 밖의 파일. list_files에 보인다
    IEnumerable<string> Others() => All(Folder).Select(f => Path.GetRelativePath(Folder, f).Replace('\\', '/'))
        .Where(p => !Tracked(p) && p is not ("main.mika" or "save.txt") && !(p.Split('/')[0] is ".git" or "db" or "sources" or "images")).Take(200);
    /// 쓸 수 있는 경로만 실제 경로로 바꾼다
    string At(string path, bool write)
    {
        path = path.Replace('\\', '/');
        var parts = path.Split('/');
        if (!parts.All(Plain)) throw new ToolError($"쓸 수 없는 경로예요: {path}. 게임 폴더 안의 경로만 됩니다");
        // engine/ 과 samples/ 는 읽기만 하는 곳이고, db/ 는 db 도구로만 고친다
        if (write && parts[0].ToLowerInvariant() is "engine" or "samples" or "db") throw new ToolError($"쓸 수 없는 경로예요: {path}" + (parts[0].Equals("db", StringComparison.OrdinalIgnoreCase) ? ". DB는 db 도구로 고치세요" : ""));
        if (write && path.Equals("main.mika", StringComparison.OrdinalIgnoreCase)) throw new ToolError("main.mika는 엔진이 만들어요. 고치지 않아도 됩니다");
        return Outside(path) ? throw new ToolError("바로 가기로 이어진 파일은 쓸 수 없어요: " + path) : Path.Combine(Folder, path);
    }
    /// 폴더 바깥으로 이어진 바로 가기를 거치는 경로인가
    bool Outside(string path)
    {
        string at = Folder;
        foreach (string p in path.Split('/'))
        {
            at = Path.Combine(at, p);
            if (Linked(at)) return true;
        }
        return false;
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
        if (Tracked(path)) text = Clean(text);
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
            if (Outside(path)) { kept.Add(path); continue; }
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
