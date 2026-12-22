using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace Snuwfield.Cli;

/// 터미널에 쓰는 모든 것. 맨 아래에는 지금 하는 일을 한 줄로 보여 준다.
static partial class Screen
{
    public static readonly bool Keys = !Console.IsInputRedirected && !Console.IsOutputRedirected;    // 사람이 앞에 있다
    static bool color = !Console.IsOutputRedirected && Environment.GetEnvironmentVariable("NO_COLOR") is null or "";
    static readonly object gate = new();
    static string status = "";
    static readonly Stopwatch clock = new();
    static bool drawn, lineOpen;
    static int frame;

    public static void Start()
    {
        Console.OutputEncoding = new UTF8Encoding(false);
        if (Console.IsInputRedirected) Console.InputEncoding = new UTF8Encoding(false);
        if (!Keys) return;
        Console.TreatControlCAsInput = true;
        IntPtr h = GetStdHandle(-11);
        if (!GetConsoleMode(h, out int mode) || !SetConsoleMode(h, mode | 4)) color = false;     // 색과 커서 이동
        new Timer(_ => { lock (gate) Draw(); }, null, 120, 120);
    }
    [DllImport("kernel32")] static extern IntPtr GetStdHandle(int which);
    [DllImport("kernel32")] static extern bool GetConsoleMode(IntPtr h, out int mode);
    [DllImport("kernel32")] static extern bool SetConsoleMode(IntPtr h, int mode);

    public static string Paint(string code, string text) => color ? $"\x1b[{code}m{text}\x1b[0m" : text;
    public static string Dim(string s) => Paint("90", s);
    public static string Blue(string s) => Paint("94", s);
    public static string Green(string s) => Paint("92", s);
    public static string Red(string s) => Paint("91", s);
    public static string Bold(string s) => Paint("1", s);

    /// 하는 일. ""이면 줄을 지운다
    public static void Status(string text)
    {
        lock (gate)
        {
            if (text != "" && status == "") clock.Restart();
            status = text;
            if (text == "") Wipe(); else Draw();
        }
    }
    static void Draw()
    {
        if (!Keys || status == "" || lineOpen) return;
        string dots = "|/-\\"[frame++ % 4].ToString();
        string s = $"{dots} {status} {clock.Elapsed.TotalSeconds:n0}초  Esc 멈춤";
        Console.Write("\r\x1b[K" + Blue(dots) + Dim(Fit(s, Console.WindowWidth - 2)[1..]));
        drawn = true;
    }
    static void Wipe()
    {
        if (drawn) Console.Write("\r\x1b[K");
        drawn = false;
    }
    public static void Line(string text = "")
    {
        lock (gate)
        {
            Wipe();
            if (lineOpen) Console.Write("\n");
            lineOpen = false;
            Console.Write(text + "\n");
            Draw();
        }
    }

    // ---- AI의 말. 글자가 오는 대로 쓰고, 굵게와 코드 표시만 색으로 바꾼다 ----
    static bool bold, code;
    static int stars;
    public static void Say(string text)
    {
        lock (gate)
        {
            var s = new StringBuilder();
            foreach (char c in text)
            {
                if (c == '\r') continue;
                if (c == '*' && !code) { if (++stars == 2) { stars = 0; bold = !bold; s.Append(Style()); } continue; }
                if (stars == 1) { s.Append('*'); stars = 0; }
                if (c == '`') { code = !code; s.Append(Style()); continue; }
                if (c == '\n') { if (bold || code) { bold = code = false; s.Append(Style()); } }
                s.Append(c);
            }
            if (s.Length == 0) return;
            Wipe();
            Console.Write(s);
            for (int i = s.Length - 1; i >= 0; i--) if (s[i] != '\x1b') { lineOpen = s[^1] != '\n'; break; }
        }
    }
    static string Style() => !color ? "" : code ? "\x1b[96m" : bold ? "\x1b[0;1m" : "\x1b[0m";
    public static void EndSay()
    {
        lock (gate)
        {
            if (stars == 1) Console.Write("*");
            (bold, code, stars) = (false, false, 0);
            if (color) Console.Write("\x1b[0m");
            if (lineOpen) Console.Write("\n");
            lineOpen = false;
        }
    }

    // ---- 너비 ----
    public static int Width(char c) =>
        c >= 0x1100 && (c <= 0x115f || c is >= '\u2e80' and <= '\ua4cf' || c is >= '\uac00' and <= '\ud7a3' || c is >= '\uf900' and <= '\ufaff' || c is >= '\ufe30' and <= '\ufe6f' || c is >= '\uff00' and <= '\uff60' || c is >= '\uffe0' and <= '\uffe6') ? 2
        : char.IsLowSurrogate(c) ? 0 : char.IsHighSurrogate(c) ? 2 : 1;
    public static string Fit(string s, int most)
    {
        int n = 0;
        for (int i = 0; i < s.Length; i++) if ((n += Width(s[i])) > most) return s[..i];
        return s;
    }

    /// 바뀐 줄만 최대 몇 줄 보여 준다
    public static void Changes(string before, string after)
    {
        var (a, b) = (before.Split('\n'), after.Split('\n'));
        var lines = Compare(a, b);
        const int most = 14;
        int wide = Keys ? Math.Max(Console.WindowWidth - 10, 20) : 200;
        foreach (var (kind, text) in lines.Take(most)) Line("      " + (kind == '+' ? Green("+ " + Fit(text, wide)) : Red("- " + Fit(text, wide))));
        if (lines.Count > most) Line(Dim($"      ... {lines.Count - most}줄 더"));
    }
    public static List<(char Kind, string Text)> Compare(string[] a, string[] b)
    {
        int head = 0, tail = 0;
        while (head < a.Length && head < b.Length && a[head] == b[head]) head++;
        while (tail < a.Length - head && tail < b.Length - head && a[^(tail + 1)] == b[^(tail + 1)]) tail++;
        var (x, y) = (a[head..^tail], b[head..^tail]);
        var all = new List<(char, string)>();
        if (x.Length > 1500 || y.Length > 1500) return [.. x.Select(l => ('-', l)), .. y.Select(l => ('+', l))];
        var same = new int[x.Length + 1, y.Length + 1];
        for (int i = x.Length - 1; i >= 0; i--) for (int j = y.Length - 1; j >= 0; j--) same[i, j] = x[i] == y[j] ? same[i + 1, j + 1] + 1 : Math.Max(same[i + 1, j], same[i, j + 1]);
        for (int i = 0, j = 0; i < x.Length || j < y.Length;)
        {
            if (i < x.Length && j < y.Length && x[i] == y[j]) { i++; j++; }
            else if (j == y.Length || i < x.Length && same[i + 1, j] >= same[i, j + 1]) all.Add(('-', x[i++]));
            else all.Add(('+', y[j++]));
        }
        return all;
    }
}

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
    (string Out, int Row, int Col, int Rows) Lay(string text, int at)
    {
        int wide = Math.Max(Console.WindowWidth - 1, 10), r = 0, c = 2, ar = 0, ac = 2;
        var s = new StringBuilder(Screen.Blue("> "));
        for (int i = 0; ; i++)
        {
            int w = i < text.Length && text[i] != '\n' ? Screen.Width(text[i]) : 0;
            if (c + w > wide) { s.Append("\n  "); r++; c = 2; }
            if (i == at) (ar, ac) = (r, c);
            if (i == text.Length) break;
            if (text[i] == '\n') { s.Append("\n  "); r++; c = 2; } else { s.Append(text[i]); c += w; }
        }
        return (s.ToString(), ar, ac, r);
    }
    void Draw(string text, int at)
    {
        var (shown, r, c, rows) = Lay(text, at);
        var s = new StringBuilder("\x1b[?25l").Append(row > 0 ? $"\x1b[{row}A" : "").Append("\r\x1b[J").Append(shown);
        var under = Hints(text).Select(h => $"  {h.Name,-10} {h.Help}").ToList();
        if (leaving) under = ["  한 번 더 누르면 끝나요"];
        foreach (string line in under.Take(Math.Max(Console.WindowHeight - rows - 3, 0))) { s.Append('\n').Append(Screen.Dim(Screen.Fit(line, Console.WindowWidth - 1))); rows++; }
        if (rows > r) s.Append($"\x1b[{rows - r}A");
        s.Append('\r').Append($"\x1b[{c}C").Append("\x1b[?25h");
        Console.Write(s);
        row = r;
    }
    void Finish(string text)
    {
        leaving = false;
        Console.Write((row > 0 ? $"\x1b[{row}A" : "") + "\r\x1b[J" + Lay(text, 0).Out + "\n");
        row = 0;
    }

    /// 위아래로 고르기. 그만두면 -1
    public static int Pick(string title, IReadOnlyList<string> items, int at = 0)
    {
        if (!Screen.Keys || items.Count == 0) return -1;
        Console.WriteLine(title);
        int show = Math.Clamp(Console.WindowHeight - 4, 3, 15), n = Math.Min(items.Count, show);
        Console.Write("\x1b[?25l");
        while (true)
        {
            int top = Math.Clamp(at - n / 2, 0, items.Count - n);
            for (int i = top; i < top + n; i++) Console.Write("\r\x1b[K" + (i == at ? Screen.Blue("> " + Screen.Fit(items[i], Console.WindowWidth - 4)) : "  " + Screen.Fit(items[i], Console.WindowWidth - 4)) + "\n");
            var k = Console.ReadKey(true);
            Console.Write($"\x1b[{n}A");
            if (k.Key == ConsoleKey.UpArrow) at = (at + items.Count - 1) % items.Count;
            else if (k.Key == ConsoleKey.DownArrow) at = (at + 1) % items.Count;
            else if (k.Key is ConsoleKey.Enter or ConsoleKey.Escape || k.Key == ConsoleKey.C && k.Modifiers == ConsoleModifiers.Control)
            {
                Console.Write("\x1b[1A\r\x1b[J\x1b[?25h");
                return k.Key == ConsoleKey.Enter ? at : -1;
            }
        }
    }
}
