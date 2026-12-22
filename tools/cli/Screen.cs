using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace Snuwfield.Cli;

/// 터미널에 쓰는 모든 것. 사람이 볼 때는 박스로 묶어 그리고, 파일이나 다른 프로그램으로 보낼 때는 글만 쓴다.
static class Screen
{
    public static readonly bool Keys = !Console.IsInputRedirected && !Console.IsOutputRedirected;    // 사람이 앞에 있다
    static bool color = !Console.IsOutputRedirected && Environment.GetEnvironmentVariable("NO_COLOR") is null or "";
    static readonly object gate = new();

    public static void Start()
    {
        Console.OutputEncoding = new UTF8Encoding(false);
        if (Console.IsInputRedirected) Console.InputEncoding = new UTF8Encoding(false);
        if (!Keys) return;
        Console.TreatControlCAsInput = true;
        IntPtr h = GetStdHandle(-11);
        if (!GetConsoleMode(h, out int mode) || !SetConsoleMode(h, mode | 4)) color = false;     // 색과 커서 이동
        new Timer(_ => { lock (gate) DrawStatus(); }, null, 100, 100);
    }
    [DllImport("kernel32")] static extern IntPtr GetStdHandle(int which);
    [DllImport("kernel32")] static extern bool GetConsoleMode(IntPtr h, out int mode);
    [DllImport("kernel32")] static extern bool SetConsoleMode(IntPtr h, int mode);

    // ---- 색. 두 주요 색은 아이콘에서 가져온다 ----
    public static Art.Rgb Left = new(168, 26, 255), Right = new(255, 85, 255);
    public static string Paint(string code, string text) => color && text != "" ? $"\x1b[{code}m{text}\x1b[0m" : text;
    public static string Paint(Art.Rgb c, string text) => Paint($"38;2;{c.R};{c.G};{c.B}", text);
    public static string Dim(string s) => Paint("38;2;140;136;150", s);
    public static string Accent(string s) => Paint(Left.To(Right, 0.75), s);
    public static string Green(string s) => Paint("92", s);
    public static string Red(string s) => Paint("91", s);
    public static string Bold(string s) => Paint("1", s);
    /// 왼쪽 색에서 오른쪽 색으로 번지는 글. from과 span은 화면 전체에서의 자리
    static string Fade(string s, int from, int span)
    {
        if (!color) return s;
        var b = new StringBuilder();
        for (int i = 0; i < s.Length; i += 3) b.Append(Paint(Left.To(Right, Math.Clamp((double)(from + i) / Math.Max(span, 1), 0, 1)), s.Substring(i, Math.Min(3, s.Length - i))));
        return b.ToString();
    }
    public static string Fade(string s) => Fade(s, 0, s.Length);

    // ---- 너비 ----
    public static int Wide => Keys ? Math.Clamp(Console.WindowWidth - 1, 24, 120) : 100;
    public static int Width(char c) =>
        c >= 0x1100 && (c <= 0x115f || c is >= '\u2e80' and <= '\ua4cf' || c is >= '\uac00' and <= '\ud7a3' || c is >= '\uf900' and <= '\ufaff' || c is >= '\ufe30' and <= '\ufe6f' || c is >= '\uff00' and <= '\uff60' || c is >= '\uffe0' and <= '\uffe6') ? 2
        : char.IsLowSurrogate(c) ? 0 : char.IsHighSurrogate(c) ? 2 : 1;
    /// 색 표시를 뺀 너비
    public static int Width(string s)
    {
        int n = 0;
        for (int i = 0; i < s.Length; i++) if (s[i] == '\x1b') { while (i < s.Length && s[i] != 'm') i++; } else n += Width(s[i]);
        return n;
    }
    /// 너비에 맞춰 자른다. 색 표시는 남긴다
    public static string Fit(string s, int most) => Wrap(s, Math.Max(most, 2)) is { Count: > 1 } cut ? cut[0] : s;
    public static List<string> Wrap(string s, int most)
    {
        var all = new List<string>();
        foreach (string line in s.Split('\n'))
        {
            var b = new StringBuilder();
            string style = "";
            int n = 0;
            for (int i = 0; i < line.Length; i++)
            {
                if (line[i] == '\x1b')
                {
                    int end = line.IndexOf('m', i);
                    style = line[i..(end + 1)];
                    b.Append(style);
                    i = end;
                    continue;
                }
                int w = Width(line[i]);
                if (n + w > most) { all.Add(b + (style != "" ? "\x1b[0m" : "")); b.Clear().Append(style); n = 0; }
                b.Append(line[i]);
                n += w;
            }
            all.Add(b.ToString());
        }
        return all;
    }
    static string Fill(string s, int width) => s + new string(' ', Math.Max(width - Width(s), 0));

    // ---- 박스 ----
    /// 위아래 테두리. 왼쪽에 제목, 오른쪽에 곁글
    public static string Edge(bool top, string title, string side, int width, int at = 0, int span = 0)
    {
        if (span == 0) span = width;
        var (a, b) = top ? ("╭", "╮") : ("╰", "╯");
        side = side == "" || Width(side) + 8 > width ? "" : side;
        title = title == "" ? "" : Fit(title, width - 6 - (side == "" ? 0 : Width(side) + 4));
        int used = (title == "" ? 0 : Width(title) + 2) + (side == "" ? 0 : Width(side) + 2);
        int line = Math.Max(width - 4 - used, 0), x = at;
        string s = Fade(a + "─", x, span);
        x += 2;
        if (title != "") { s += " " + Bold(title) + " "; x += Width(title) + 2; }
        s += Fade(new string('─', line), x, span);
        x += line;
        if (side != "") { s += " " + Dim(side) + " "; x += Width(side) + 2; }
        return s + Fade("─" + b, x, span);
    }
    static string Bar(int at, int span) => Paint(Left.To(Right, (double)at / Math.Max(span, 1)), "│");
    public static string Row(string text, int width, int at = 0, int span = 0)
    {
        if (span == 0) span = width;
        return Bar(at, span) + " " + Fill(Fit(text, width - 4), width - 4) + " " + Bar(at + width, span);
    }
    /// 박스 하나. rows가 있으면 안쪽 줄 수를 맞춘다
    public static List<string> Panel(string title, IEnumerable<string> lines, int width, int at = 0, int span = 0, int rows = 0, string side = "")
    {
        var all = new List<string> { Edge(true, title, side, width, at, span) };
        foreach (string l in lines) all.Add(Row(l, width, at, span));
        while (all.Count < rows + 1) all.Add(Row("", width, at, span));
        all.Add(Edge(false, "", "", width, at, span));
        return all;
    }
    public static List<string> Beside(List<string> a, List<string> b) => [.. a.Zip(b, (x, y) => x + y)];
    /// btop처럼 네모로 채운 막대
    public static string Meter(double part, int cells)
    {
        int n = part <= 0 ? 0 : Math.Clamp((int)Math.Round(part * cells), 1, cells);
        return Fade(new string('■', n), 0, cells) + Paint("38;2;60;56;70", new string('■', cells - n));
    }

    // ---- 지금 쓰는 박스. 줄이 오는 대로 붙이고 다 되면 닫는다 ----
    static bool open;           // 박스 안에 쓰는 중
    static bool rowOpen;        // 글이 오는 중인 줄이 있다
    static int width, column;
    static string status = "";
    static readonly Stopwatch clock = new();
    static bool drawn;
    static int frame;

    public static void Open(string title, string side = "")
    {
        lock (gate)
        {
            if (!Keys) return;
            Close();
            width = Wide;
            open = true;
            Console.Write(Edge(true, title, side, width) + "\n");
        }
    }
    public static void Close(string foot = "")
    {
        lock (gate)
        {
            Wipe();
            EndSay();
            if (!Keys) { if (foot != "") Console.Write(foot + "\n"); return; }
            if (!open) return;
            open = false;
            Console.Write(Edge(false, "", foot, width) + "\n");
        }
    }
    public static void Line(string text = "")
    {
        lock (gate)
        {
            Wipe();
            EndSay();
            if (!open) Console.Write(text + "\n");
            else foreach (string l in Wrap(text, width - 4)) Console.Write(Row(l, width) + "\n");
            DrawStatus();
        }
    }
    /// 박스 하나를 통째로
    public static void Box(string title, string text)
    {
        Open(title);
        Line(text);
        Close();
    }

    /// 하는 일을 맨 아래 한 줄에 보여 준다. ""이면 지운다
    public static void Status(string text)
    {
        lock (gate)
        {
            if (text != "" && status == "") clock.Restart();
            status = text;
            if (text == "") Wipe(); else DrawStatus();
        }
    }
    public static double Elapsed => clock.Elapsed.TotalSeconds;
    static void DrawStatus()
    {
        if (!Keys || status == "" || rowOpen) return;
        string s = Accent("⠋⠙⠹⠸⠼⠴⠦⠧⠇⠏"[frame++ % 10].ToString()) + " " + status + Dim($"  {clock.Elapsed.TotalSeconds:n0}초");
        if (open) Console.Write("\r" + Row(s, width) + "\n" + Edge(false, "", "Esc 멈춤", width) + "\x1b[1A\r");
        else Console.Write("\r\x1b[K" + Fit(s + Dim("  Esc 멈춤"), Wide));
        drawn = true;
    }
    static void Wipe()
    {
        if (drawn) Console.Write("\r\x1b[J");
        drawn = false;
    }

    // ---- AI의 말. 글자가 오는 대로 쓰되 낱말이 줄 끝에서 잘리지 않게 하고, 굵게와 코드 표시는 색으로 바꾼다 ----
    static bool bold, code;
    static int stars, wordWidth;
    static readonly StringBuilder word = new();
    static string Style => !color ? "" : code ? $"\x1b[0;38;2;{Right.R};{Right.G};{Right.B}m" : bold ? "\x1b[0;1m" : "\x1b[0m";
    public static void Say(string text)
    {
        lock (gate)
        {
            foreach (char c in text)
            {
                if (c == '\r') continue;
                if (c == '*' && !code) { if (++stars == 2) { stars = 0; bold = !bold; word.Append(Style); } continue; }
                if (stars == 1) { stars = 0; Put('*'); }
                if (c == '`') { code = !code; word.Append(Style); continue; }
                Put(c);
            }
        }
    }
    static void Put(char c)
    {
        if (c == '\n')
        {
            Flush();
            if (bold || code) (bold, code) = (false, false);
            if (!rowOpen) Begin();
            Console.Write((color ? "\x1b[0m" : "") + "\n");
            rowOpen = false;
        }
        else if (c == ' ')
        {
            Flush();
            if (!open || column < width - 4) { if (!rowOpen) Begin(); Console.Write(' '); column++; }
        }
        else
        {
            word.Append(c);
            wordWidth += Width(c);
            if (open && wordWidth >= width - 6 || Width(c) == 2 && !char.IsSurrogate(c) && !open) Flush();
        }
    }
    static void Begin()
    {
        Wipe();
        // 오른쪽 테두리까지 먼저 그리고 안으로 돌아온다
        if (open) Console.Write(Row("", width) + "\r\x1b[2C");
        Console.Write(Style);
        (rowOpen, column) = (true, 0);
    }
    static void Flush()
    {
        if (word.Length == 0) return;
        if (rowOpen && open && column + wordWidth > width - 4) { Console.Write("\n"); rowOpen = false; }
        if (!rowOpen) Begin();
        Console.Write(word);
        column += wordWidth;
        word.Clear();
        wordWidth = 0;
    }
    public static void EndSay()
    {
        lock (gate)
        {
            if (stars == 1) word.Append('*');
            if (wordWidth > 0 || stars == 1) Flush();
            word.Clear();
            (bold, code, stars, wordWidth) = (false, false, 0, 0);
            if (!rowOpen) return;
            Console.Write((color ? "\x1b[0m" : "") + "\n");
            rowOpen = false;
        }
    }

    /// 바뀐 줄만 최대 몇 줄 보여 준다
    public static void Changes(string before, string after)
    {
        var lines = Compare(before.Split('\n'), after.Split('\n'));
        const int most = 14;
        foreach (var (kind, text) in lines.Take(most)) Line("    " + Fit(kind == '+' ? Green("+ " + text) : Red("- " + text), Wide - 8));
        if (lines.Count > most) Line(Dim($"    ... {lines.Count - most}줄 더"));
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

