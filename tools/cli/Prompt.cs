using System.Text;

namespace MikaEngine.Cli;

/// 명령 하나. 영어 이름과 한글 이름을 모두 쓸 수 있다
sealed record Order(string Name, string Hangul, string Help, params string[] More)
{
    public bool Is(string text) => All.Contains(text, StringComparer.OrdinalIgnoreCase);
    public bool Starts(string text) => All.Any(n => n.StartsWith(text, StringComparison.OrdinalIgnoreCase));
    IEnumerable<string> All => [Name, Hangul, .. More];
}

/// 입력 줄. 한글 너비, 여러 줄, 지난 입력, 명령 고르기를 다룬다
sealed class Prompt(IReadOnlyList<Order> orders)
{
    readonly List<string> history = [];
    public Func<string> Side = () => "";      // 입력 줄 오른쪽 위의 글
    public Action Turn = () => { };           // Shift+Tab
    public string Example = "";
    int pick;           // 고른 명령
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
        pick = 0;
        Draw(text.ToString(), at);
        while (true)
        {
            var k = Console.ReadKey(true);
            bool ctrl = (k.Modifiers & ConsoleModifiers.Control) != 0, alt = (k.Modifiers & ConsoleModifiers.Alt) != 0;
            bool wasLeaving = leaving, moved = false;
            var hit = Hints(text.ToString());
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
                    // 명령을 다 쓰지 않았으면 고른 것으로 한다
                    if (hit.Count > 0 && !hit[pick].Is(text.ToString()))
                    {
                        string name = text.ToString().Any(c => c > 0x7f) ? hit[pick].Hangul : hit[pick].Name;
                        text.Clear().Append(name);
                    }
                    string all = text.ToString().Trim();
                    Finish(text.ToString());
                    if (all != "" && (history.Count == 0 || history[^1] != all)) history.Add(all);
                    return all;
                }
            }
            else if (k.Key == ConsoleKey.Tab && (k.Modifiers & ConsoleModifiers.Shift) != 0) Turn();
            else if (k.Key == ConsoleKey.Tab)
            {
                if (hit.Count > 0) { text.Clear().Append(hit[pick].Name).Append(' '); at = text.Length; }
            }
            else if (hit.Count > 0 && k.Key is (ConsoleKey.UpArrow or ConsoleKey.DownArrow))
            {
                pick = (pick + (k.Key == ConsoleKey.UpArrow ? hit.Count - 1 : 1)) % hit.Count;
                moved = true;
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
            if (!moved) pick = 0;
            if (!Console.KeyAvailable) Draw(text.ToString(), at);
        }
    }
    static bool Pair(StringBuilder s, int low) => low > 0 && low < s.Length && char.IsLowSurrogate(s[low]) && char.IsHighSurrogate(s[low - 1]);
    List<Order> Hints(string text) => text.StartsWith('/') && !text.Contains(' ') && !text.Contains('\n') ? [.. orders.Where(c => c.Starts(text)).OrderBy(c => c.Is(text) ? 0 : 1)] : [];

    // 줄바꿈을 직접 해서 한글이 섞여도 커서 자리가 맞는다
    (List<string> Rows, int Row, int Col) Lay(string text, int at)
    {
        int wide = Screen.Wide, c = 2, ar = 0, ac = 2;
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
        if (text == "") rows[0] += Screen.Dim(Example);
        var hit = Hints(text);
        int room = Math.Clamp(Console.WindowHeight - rows.Count - 5, 1, 10), top = Math.Clamp(pick - room / 2, 0, Math.Max(hit.Count - room, 0));
        var foot = leaving ? ["  " + Screen.Dim("한 번 더 누르면 끝나요")]
            : hit.Count == 0 ? [Screen.Foot]
            : hit.Skip(top).Take(room).Select((h, i) =>
            {
                string line = "  " + Screen.Pad(h.Name, 12) + Screen.Pad(h.Hangul, 14);
                return Screen.Fit(i + top == pick ? Screen.Accent(line) + h.Help : line + Screen.Dim(h.Help), Screen.Wide);
            }).ToList();
        Screen.Below(Screen.Frame(rows, Side(), foot), r + 2, c);
    }
    void Finish(string text)
    {
        leaving = false;
        Screen.Bare();
        if (text.Trim() != "") Screen.Mine(Lay(text, 0).Rows);
    }

    /// 위아래로 고르기. 그만두면 -1
    public static int Pick(string title, IReadOnlyList<string> items, int at = 0)
    {
        if (!Screen.Keys || items.Count == 0) return -1;
        at = Math.Max(at, 0);
        try
        {
            while (true)
            {
                int n = Math.Min(items.Count, Math.Clamp(Console.WindowHeight - 7, 3, 15)), top = Math.Clamp(at - n / 2, 0, items.Count - n);
                var rows = Enumerable.Range(top, n).Select(i => Screen.Fit(i == at ? Screen.Accent("> " + items[i]) : "  " + items[i], Screen.Wide));
                Screen.Below(Screen.Frame([Screen.Bold(title), "", .. rows], "", ["  " + Screen.Dim("위아래 화살표로 고르고 Enter, 그만두려면 Esc")]), -1, 0);
                var k = Console.ReadKey(true);
                if (k.Key == ConsoleKey.UpArrow) at = (at + items.Count - 1) % items.Count;
                else if (k.Key == ConsoleKey.DownArrow) at = (at + 1) % items.Count;
                else if (k.Key == ConsoleKey.Enter) return at;
                else if (k.Key == ConsoleKey.Escape || k.Key == ConsoleKey.C && k.Modifiers == ConsoleModifiers.Control) return -1;
            }
        }
        finally { Screen.Bare(); }
    }
}
