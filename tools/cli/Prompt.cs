using System.Text;

namespace Snuwfield.Cli;

/// 입력 줄. 한글 너비, 여러 줄, 지난 입력, 명령 제안을 다룬다
sealed class Prompt(IReadOnlyList<(string Name, string Help)> commands)
{
    readonly List<string> history = [];
    int row;            // 커서가 있는 줄 (입력의 첫 줄이 0)
    bool leaving;

    /// 입력을 받는다. 끝내려고 하면 null
    public string? Read(string start = "")
    {
        if (!Screen.Keys)
        {
            string? line = Console.ReadLine();
            if (line != null) Screen.Line("> " + line);
            return line;
        }
        var text = new StringBuilder(start);
        int at = text.Length, back = history.Count;
        string draft = "";
        row = 0;
        Draw(text.ToString(), at);
        while (true)
        {
            var k = Console.ReadKey(true);
            bool ctrl = (k.Modifiers & ConsoleModifiers.Control) != 0, alt = (k.Modifiers & ConsoleModifiers.Alt) != 0;
            bool wasLeaving = leaving;
            leaving = false;
            if (ctrl && k.Key == ConsoleKey.C || k.Key == ConsoleKey.Escape)
            {
                if (text.Length == 0 && ctrl)
                {
                    if (wasLeaving) { Finish(""); return null; }
                    leaving = true;
                }
                text.Clear();
                at = 0;
            }
            else if (ctrl && k.Key == ConsoleKey.D && text.Length == 0) { Finish(""); return null; }
            else if (k.Key == ConsoleKey.Enter || k.KeyChar is '\r' or '\n')
            {
                // 붙여 넣은 글은 줄바꿈 뒤에 글자가 바로 이어진다
                if (ctrl || alt || (k.Modifiers & ConsoleModifiers.Shift) != 0 || k.KeyChar == '\n' || Console.KeyAvailable) text.Insert(at++, '\n');
                else if (at > 0 && text[at - 1] == '\\') text[at - 1] = '\n';
                else
                {
                    string all = text.ToString().Trim();
                    Finish(text.ToString());
                    if (all != "" && (history.Count == 0 || history[^1] != all)) history.Add(all);
                    return all;
                }
            }
            else if (k.Key == ConsoleKey.Tab)
            {
                var hit = Hints(text.ToString());
                if (hit.Count > 0) { text.Clear().Append(hit[0].Name).Append(' '); at = text.Length; }
            }
            else if (k.Key == ConsoleKey.Backspace) { if (at > 0) { int n = Pair(text, at - 1) ? 2 : 1; at -= n; text.Remove(at, n); } }
            else if (k.Key == ConsoleKey.Delete) { if (at < text.Length) text.Remove(at, Pair(text, at + 1) ? 2 : 1); }
            else if (k.Key == ConsoleKey.LeftArrow) at = Math.Max(0, at - (Pair(text, at - 1) ? 2 : 1));
            else if (k.Key == ConsoleKey.RightArrow) at = Math.Min(text.Length, at + (Pair(text, at + 1) ? 2 : 1));
            else if (k.Key == ConsoleKey.Home || ctrl && k.Key == ConsoleKey.A) at = 0;
            else if (k.Key == ConsoleKey.End || ctrl && k.Key == ConsoleKey.E) at = text.Length;
            else if (ctrl && k.Key == ConsoleKey.U) { text.Remove(0, at); at = 0; }
            else if (k.Key is ConsoleKey.UpArrow or ConsoleKey.DownArrow)
            {
                int to = back + (k.Key == ConsoleKey.UpArrow ? -1 : 1);
                if (to < 0 || to > history.Count) continue;
                if (back == history.Count) draft = text.ToString();
                back = to;
                text.Clear().Append(to == history.Count ? draft : history[to]);
                at = text.Length;
            }
            else if (!char.IsControl(k.KeyChar) && (!ctrl || alt)) text.Insert(at++, k.KeyChar);
            else continue;
            if (!Console.KeyAvailable) Draw(text.ToString(), at);
        }
    }
    static bool Pair(StringBuilder s, int low) => low > 0 && low < s.Length && char.IsLowSurrogate(s[low]) && char.IsHighSurrogate(s[low - 1]);
    List<(string Name, string Help)> Hints(string text) => text.StartsWith('/') && !text.Contains(' ') && !text.Contains('\n') ? [.. commands.Where(c => c.Name.StartsWith(text, StringComparison.OrdinalIgnoreCase))] : [];

    // 줄바꿈을 직접 해서 한글이 섞여도 커서 자리가 맞는다
    (List<string> Rows, int Row, int Col) Lay(string text, int at)
    {
        int wide = Screen.Wide - 4, c = 2, ar = 0, ac = 2;
        var rows = new List<string>();
        var s = new StringBuilder(Screen.Accent("> "));
        for (int i = 0; ; i++)
        {
            int w = i < text.Length && text[i] != '\n' ? Screen.Width(text[i]) : 0;
            // 커서가 놓일 한 칸은 남긴다
            if (c + w > wide - 1) Next();
            if (i == at) (ar, ac) = (rows.Count, c);
            if (i == text.Length) break;
            if (text[i] == '\n') Next(); else { s.Append(text[i]); c += w; }
        }
        rows.Add(s.ToString());
        return (rows, ar, ac);
        void Next() { rows.Add(s.ToString()); s.Clear().Append("  "); c = 2; }
    }
    void Draw(string text, int at)
    {
        var (rows, r, c) = Lay(text, at);
        int wide = Screen.Wide;
        var all = new List<string> { Screen.Edge(true, "나", "", wide) };
        all.AddRange(rows.Select(l => Screen.Row(l, wide)));
        all.Add(Screen.Edge(false, "", leaving ? "한 번 더 누르면 끝나요" : "/ 명령", wide));
        int room = Math.Max(Console.WindowHeight - all.Count - 2, 0);
        all.AddRange(Hints(text).Take(room).Select(h => "  " + Screen.Accent($"{h.Name,-10}") + Screen.Dim(h.Help)));
        r++;        // 위 테두리
        Console.Write(new StringBuilder("\x1b[?25l").Append(row > 0 ? $"\x1b[{row}A" : "").Append("\r\x1b[J").AppendJoin('\n', all)
            .Append(all.Count - 1 > r ? $"\x1b[{all.Count - 1 - r}A" : "").Append($"\r\x1b[{c + 2}C\x1b[?25h"));
        row = r;
    }
    void Finish(string text)
    {
        leaving = false;
        var s = new StringBuilder(row > 0 ? $"\x1b[{row}A" : "").Append("\r\x1b[J");
        if (text.Trim() != "") s.AppendJoin('\n', Screen.Panel("나", Lay(text, 0).Rows, Screen.Wide)).Append('\n');
        Console.Write(s);
        row = 0;
    }

    /// 위아래로 고르기. 그만두면 -1
    public static int Pick(string title, IReadOnlyList<string> items, int at = 0)
    {
        if (!Screen.Keys || items.Count == 0) return -1;
        int n = Math.Min(items.Count, Math.Clamp(Console.WindowHeight - 4, 3, 15));
        at = Math.Max(at, 0);
        Console.Write("\x1b[?25l");
        while (true)
        {
            int top = Math.Clamp(at - n / 2, 0, items.Count - n);
            var box = Screen.Panel(title, Enumerable.Range(top, n).Select(i => i == at ? Screen.Accent("> ") + Screen.Bold(items[i]) : "  " + items[i]), Screen.Wide, side: "위아래, Enter");
            Console.Write(string.Join("\n", box) + "\n");
            var k = Console.ReadKey(true);
            Console.Write($"\x1b[{box.Count}A\r");
            if (k.Key == ConsoleKey.UpArrow) at = (at + items.Count - 1) % items.Count;
            else if (k.Key == ConsoleKey.DownArrow) at = (at + 1) % items.Count;
            else if (k.Key is ConsoleKey.Enter or ConsoleKey.Escape || k.Key == ConsoleKey.C && k.Modifiers == ConsoleModifiers.Control)
            {
                Console.Write("\x1b[J\x1b[?25h");
                return k.Key == ConsoleKey.Enter ? at : -1;
            }
        }
    }
}
