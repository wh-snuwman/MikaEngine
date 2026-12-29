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
    public readonly List<string> Later = [];  // 일하는 동안 Enter를 친 말. 일이 끝나면 차례로 보낸다
    public volatile bool Stale;               // 곁글이 바뀌어 다시 그려야 한다
    readonly StringBuilder text = new();
    int at, back;       // 커서, 보고 있는 지난 입력
    string draft = "", done = "";
    int pick;           // 고른 명령
    bool leaving;
    public bool Empty => text.Length == 0;
    public enum Got { More, Line, Quit }

    /// 입력을 받는다. 끝내려고 하면 null
    public string? Read()
    {
        if (!Screen.Keys)
        {
            string? line = Console.ReadLine();
            if (line != null) Screen.Line("> " + line);
            return line;
        }
        if (Later.Count > 0)
        {
            string next = Later[0];
            Later.RemoveAt(0);
            Finish(next);
            return next;
        }
        Draw();
        int turns = Screen.Turns;
        while (true)
        {
            while (!Console.KeyAvailable)
            {
                if (Stale || turns != Screen.Turns) { turns = Screen.Turns; Draw(); }
                Thread.Sleep(15);
            }
            switch (Press(Console.ReadKey(true)))
            {
                case Got.Quit: Finish(""); return null;
                case Got.Line: Finish(done); return done;
            }
            if (!Console.KeyAvailable) Draw();
        }
    }
    /// 일하는 동안 친 키. 쓰던 글은 일이 끝나도 그대로 남는다
    public void Typed(ConsoleKeyInfo k)
    {
        if (k.Key == ConsoleKey.UpArrow && Empty && Later.Count > 0) { Put(Later[^1]); Later.RemoveAt(Later.Count - 1); }
        else if (Press(k) == Got.Line && done != "") Later.Add(done);
    }
    /// 보내지 못한 말을 입력 줄로 되돌린다. failed는 AI가 손대지 못하고 실패한 방금 말
    public void Return(string failed = "")
    {
        if (failed == "" && Later.Count == 0) return;
        Put(string.Join("\n", new[] { failed }.Concat(Later).Append(text.ToString()).Where(t => t != "")));
        Later.Clear();
    }
    void Put(string s) { text.Clear().Append(s); (at, back) = (text.Length, history.Count); }

    Got Press(ConsoleKeyInfo k)
    {
        bool ctrl = (k.Modifiers & ConsoleModifiers.Control) != 0, alt = (k.Modifiers & ConsoleModifiers.Alt) != 0;
        bool wasLeaving = leaving, moved = false;
        var hit = Hints(text.ToString());
        leaving = false;
        if (ctrl && k.Key == ConsoleKey.C || k.Key == ConsoleKey.Escape)
        {
            if (text.Length == 0 && ctrl)
            {
                if (wasLeaving) return Got.Quit;
                leaving = true;
            }
            text.Clear();
            at = 0;
        }
        else if (ctrl && k.Key == ConsoleKey.D && text.Length == 0) return Got.Quit;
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
                done = text.ToString().Trim();
                if (done != "" && (history.Count == 0 || history[^1] != done)) history.Add(done);
                Put("");
                pick = 0;
                return Got.Line;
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
            if (to < 0 || to > history.Count) return Got.More;
            if (back == history.Count) draft = text.ToString();
            back = to;
            text.Clear().Append(to == history.Count ? draft : history[to]);
            at = text.Length;
        }
        else if (!char.IsControl(k.KeyChar) && (!ctrl || alt)) text.Insert(at++, k.KeyChar);
        else return Got.More;
        if (!moved) pick = 0;
        return Got.More;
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
    public void Draw()
    {
        Stale = false;
        string text = this.text.ToString();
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
        if (text.Trim() != "") Screen.Block(() => Screen.Mine(Lay(text, 0).Rows));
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
                void Show()
                {
                    var rows = Enumerable.Range(top, n).Select(i => Screen.Fit(i == at ? Screen.Accent("> " + items[i]) : "  " + items[i], Screen.Wide));
                    Screen.Below(Screen.Frame([Screen.Bold(title), "", .. rows], "", ["  " + Screen.Dim("위아래 화살표로 고르고 Enter, 그만두려면 Esc")]), -1, 0);
                }
                Show();
                for (int turns = Screen.Turns; !Console.KeyAvailable; Thread.Sleep(30))
                    if (turns != Screen.Turns) { turns = Screen.Turns; Show(); }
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
