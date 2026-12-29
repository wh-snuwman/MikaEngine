namespace MikaEngine.Cli;

/// AI가 읽기만 하는 엔진 소스와 예제 게임. engine/... 은 src 폴더, samples/... 는 samples 폴더다.
/// 그 두 폴더의 글 파일만 열고 바깥으로 이어진 바로 가기는 따라가지 않는다
sealed class Library(string root)
{
    const int Most = 800, Hits = 60;

    static string Folder(string area) => area switch { "engine" => "src", "samples" => "samples", _ => throw new ToolError("where는 game, engine, samples 중 하나예요") };
    public static bool Has(string path) => path.Replace('\\', '/') is var p && (p.StartsWith("engine/") || p.StartsWith("samples/"));
    static bool Readable(string file) => Path.GetExtension(file).ToLowerInvariant() is ".mika" or ".md" or ".txt" && Path.GetFileName(file) != "save.txt";

    IEnumerable<string> Paths(string area)
    {
        string start = Path.Combine(root, Folder(area));
        return Directory.Exists(start) && !Workspace.Linked(start) ? Walk(start, area) : [];
        static IEnumerable<string> Walk(string dir, string shown) =>
            Directory.GetFiles(dir).Where(f => Readable(f) && !Workspace.Linked(f)).Order(StringComparer.Ordinal).Select(f => $"{shown}/{Path.GetFileName(f)}")
                // db는 게임이 모은 진짜 자료라 보이지 않는다
                .Concat(Directory.GetDirectories(dir).Where(d => !Workspace.Linked(d) && !Path.GetFileName(d).Equals("db", StringComparison.OrdinalIgnoreCase)).Order(StringComparer.Ordinal)
                    .SelectMany(d => Walk(d, $"{shown}/{Path.GetFileName(d)}")));
    }
    public string Read(string path)
    {
        path = path.Replace('\\', '/');
        // 목록에 있는 경로만 연다. .. 이나 드라이브 글자가 든 경로는 목록에 없다
        string area = path.Split('/')[0];
        if (!Paths(area).Contains(path, StringComparer.OrdinalIgnoreCase)) throw new ToolError($"{path} 파일이 없어요. list_files의 where=\"{area}\"로 확인하세요");
        return File.ReadAllText(Path.Combine(root, Folder(area), path[(area.Length + 1)..])).Replace("\r", "");
    }
    public IEnumerable<(string Path, string Text)> All(string area) => Paths(area).Select(p => (p, Read(p)));
    public string List(string area) => string.Join("\n", All(area).Select(f => $"{f.Path}  ({f.Text.Count(c => c == '\n')}줄)"));

    /// from번째 줄부터 count줄. count가 0이면 끝까지인데, 너무 길면 앞부분만 준다
    public static string Part(string text, int from, int count)
    {
        var lines = text.TrimEnd('\n').Split('\n');
        int start = Math.Clamp(from, 1, lines.Length), most = count > 0 ? Math.Min(count, Most) : Most;
        if (start == 1 && lines.Length <= most) return text;
        int end = Math.Min(lines.Length, start + most - 1);
        return $"({start}~{end}줄, 전체 {lines.Length}줄)\n" + string.Join("\n", lines[(start - 1)..end]);
    }
    public static string Search(string query, IEnumerable<(string Path, string Text)> files)
    {
        var words = query.Split('|', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0) throw new ToolError("찾을 글이 비어 있어요");
        var found = new List<string>();
        int more = 0;
        foreach (var (path, text) in files)
        {
            var lines = text.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                if (!words.Any(w => lines[i].Contains(w, StringComparison.OrdinalIgnoreCase))) continue;
                if (found.Count == Hits) more++;
                else found.Add($"{path}:{i + 1}: {(lines[i].Trim() is { Length: > 200 } long_ ? long_[..200] + "..." : lines[i].Trim())}");
            }
        }
        if (found.Count == 0) return "찾은 것이 없어요";
        return string.Join("\n", found) + (more > 0 ? $"\n... {more}곳 더 있어요. 찾을 글을 좁히세요" : "");
    }
}
