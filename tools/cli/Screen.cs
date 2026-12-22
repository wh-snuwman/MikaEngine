using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace MikaEngine.Cli;

/// 터미널에 쓰는 모든 것. 글은 위에서부터 쌓이고, 입력 줄은 창 맨 아래에 붙어 있다. 파일이나 다른 프로그램으로 보낼 때는 글만 쓴다.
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
        new Timer(_ => { lock (gate) if (status != "") Draw(); }, null, 100, 100);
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
    public static string Pad(string s, int width) { s = Fit(s, width - 1); return Fill(s, width); }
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

    // ---- 창 아래에 붙는 부분: 하는 일, 입력 줄, 안내. 글을 쓸 때마다 지웠다가 다시 그린다 ----
    static List<string> below = [];     // 지금 그릴 아래 부분
    static int cursorRow, cursorCol;    // 그 안에서 커서가 놓일 자리. 줄이 -1이면 커서를 숨긴다
    static int away;                    // 글이 끝난 자리에서 커서까지 내려온 줄 수
    static int textCol;                 // 글이 끝난 자리의 칸
    static bool drawn;
    static string status = "";
    static readonly Stopwatch clock = new();
    static int frame;
    public static string Ahead = "", Foot = "";     // 일하는 동안 미리 친 글, 맨 아래 안내

    public static void Clear()
    {
        if (!Keys) return;
        lock (gate)
        {
            Wipe();
            // 화면에 있던 글은 지우지 않고 위로 올려 보낸다
            Console.Write(new string('\n', Console.WindowHeight) + "\x1b[H");
            blank = true;
        }
    }
    /// 입력 줄 모양: 오른쪽 위 곁글, 위아래 줄, 안내
    public static List<string> Frame(IEnumerable<string> rows, string side, IEnumerable<string> foot)
    {
        var all = new List<string>();
        if (side != "") all.Add(new string(' ', Math.Max(Wide - Width(side) - 2, 0)) + side);
        all.Add(Fade(new string('─', Wide)));
        all.AddRange(rows);
        all.Add(Fade(new string('─', Wide)));
        all.AddRange(foot);
        return all;
    }
    public static void Below(List<string> lines, int row, int col)
    {
        lock (gate) { (below, cursorRow, cursorCol) = (lines, row, col); Draw(); }
    }
    static void Draw()
    {
        if (!Keys) return;
        if (status != "")
        {
            string s = Accent("⠋⠙⠹⠸⠼⠴⠦⠧⠇⠏"[frame++ % 10].ToString()) + " " + status + Dim($"  {clock.Elapsed.TotalSeconds:n0}초  (Esc 멈춤)");
            below = Frame([Fit(Accent("> ") + (Ahead == "" ? Dim("끝나면 이어서 할 말을 미리 써 두세요") : Tail(Ahead, Wide - 4)), Wide)], "", [Foot]);
            below.InsertRange(0, ["", Fit(s, Wide)]);
            cursorRow = -1;
        }
        else if (below.Count == 0) return;
        // 지금 자리를 알아내 창 맨 아래까지 빈 줄로 채운다
        if (!drawn) textCol = Console.CursorLeft;
        int top = Console.CursorTop - Console.WindowTop - (drawn ? away : 0) + 1;
        int most = Math.Max(Console.WindowHeight - 1, 3);
        var show = below.Count > most ? below[^most..] : below;
        int gap = Math.Max(Console.WindowHeight - top - show.Count, 0), at = cursorRow < 0 ? -1 : Math.Max(cursorRow - (below.Count - show.Count), 0);
        var b = new StringBuilder("\x1b[?2026h\x1b[?25l").Append(Back());
        b.Append("\x1b[J\n").Append('\n', gap).AppendJoin("\x1b[K\n", show).Append("\x1b[K");
        int last = gap + show.Count;
        away = at < 0 ? 0 : gap + 1 + at;
        if (last - away > 0) b.Append($"\x1b[{last - away}A");
        b.Append(at < 0 ? Column(textCol) : Column(cursorCol) + "\x1b[?25h").Append("\x1b[?2026l");
        Console.Write(b);
        drawn = true;
    }
    static string Column(int n) => n > 0 ? $"\r\x1b[{n}C" : "\r";
    /// 글이 끝난 자리로 돌아가는 글
    static string Back() => drawn ? (away > 0 ? $"\x1b[{away}A" : "") + Column(textCol) : "";
    static string Tail(string s, int most) { while (Width(s) > most) s = s[1..]; return s; }
    static void Wipe()
    {
        if (drawn) Console.Write(Back() + "\x1b[J\x1b[?25h" + (rowOpen ? shown : ""));
        (drawn, away) = (false, 0);
    }
    /// 아래 부분을 치운다
    public static void Bare() { lock (gate) { Wipe(); below = []; } }

    // ---- 글 ----
    static bool rowOpen;        // 글이 오는 중인 줄이 있다
    static int column;
    static bool blank = true;   // 바로 위가 빈 줄이다
    public static void Line(string text = "")
    {
        lock (gate)
        {
            Wipe();
            EndSay();
            if (!Keys) Console.Write(text + "\n");
            else foreach (string l in Wrap(text, Wide)) Console.Write(l + "\n");
            blank = text == "";
            if (status != "") Draw();
        }
    }
    /// 한 덩어리의 첫 줄. 위를 한 줄 띄운다
    public static void Head(string text)
    {
        lock (gate)
        {
            EndSay();
            if (Keys && !blank) Line();
            Line(text);
        }
    }
    /// 바로 위에 딸린 글
    public static void Under(string text)
    {
        bool first = true;
        foreach (string l in Wrap(text, Wide - 6)) { Line((first ? Dim("  ⎿  ") : "     ") + l); first = false; }
    }
    /// 사용자가 한 말. 바탕색으로 구분한다
    public static void Mine(IEnumerable<string> rows)
    {
        lock (gate)
        {
            if (!blank) Line();
            foreach (string r in rows) Line(color ? "\x1b[48;2;44;38;54m" + Fill(r.Replace("\x1b[0m", "\x1b[0;48;2;44;38;54m"), Wide) + "\x1b[0m" : r);
        }
    }

    /// 하는 일을 입력 줄 위에 보여 준다. ""이면 지운다
    public static void Status(string text)
    {
        lock (gate)
        {
            if (text != "" && status == "") clock.Restart();
            status = text;
            if (text == "") Bare(); else Draw();
        }
    }
    public static double Elapsed => clock.Elapsed.TotalSeconds;

    // ---- AI의 말. 글자가 오는 대로 쓰되 낱말이 줄 끝에서 잘리지 않게 하고, 굵게와 코드 표시는 색으로 바꾼다 ----
    static bool bold, code, talking;
    static int stars, wordWidth;
    static readonly StringBuilder word = new();
    static string shown = "";     // 화면에 마지막으로 쓴 글의 모양
    static string Style => !color ? "" : code ? $"\x1b[0;38;2;{Right.R};{Right.G};{Right.B}m" : bold ? "\x1b[0;1m" : "\x1b[0m";
    public static void Say(string text)
    {
        lock (gate)
        {
            Wipe();
            foreach (char c in text)
            {
                if (c == '\r' || !talking && word.Length == 0 && char.IsWhiteSpace(c)) continue;       // 말머리의 빈칸은 버린다
                if (c == '*' && !code) { if (++stars == 2) { stars = 0; bold = !bold; word.Append(Style); } continue; }
                if (stars == 1) { stars = 0; Put('*'); }
                if (c == '`') { code = !code; word.Append(Style); continue; }
                Put(c);
            }
            if (status != "") Draw();
        }
    }
    static void Put(char c)
    {
        if (c == '\n')
        {
            Flush();
            if (bold || code) (bold, code) = (false, false);
            if (!rowOpen) Begin();
            blank = column == 0;
            Console.Write((color ? "\x1b[0m" : "") + "\n");
            rowOpen = false;
        }
        else if (c == ' ')
        {
            Flush();
            if (!Keys || column < Wide - 3) { if (!rowOpen) Begin(); Console.Write(' '); column++; }
        }
        else
        {
            word.Append(c);
            wordWidth += Width(c);
            if (Keys && wordWidth >= Wide - 6 || Width(c) == 2 && !char.IsSurrogate(c) && !Keys) Flush();
        }
    }
    static void Begin()
    {
        if (Keys)
        {
            if (!talking && !blank) Console.Write("\n");
            Console.Write(talking ? "  " : Bold("●") + " ");
        }
        talking = true;
        Console.Write(shown);
        (rowOpen, column) = (true, 0);
    }
    static void Flush()
    {
        if (word.Length == 0) return;
        if (rowOpen && Keys && column + wordWidth > Wide - 3) { Console.Write("\n"); rowOpen = false; }
        if (!rowOpen) Begin();
        Console.Write(word);
        shown = Style;
        column += wordWidth;
        word.Clear();
        wordWidth = 0;
    }
    public static void EndSay()
    {
        lock (gate)
        {
            if (!talking && word.Length == 0 && stars == 0) return;
            Wipe();
            if (stars == 1) word.Append('*');
            if (wordWidth > 0 || stars == 1) Flush();
            word.Clear();
            (bold, code, stars, wordWidth) = (false, false, 0, 0);
            if (rowOpen) { Console.Write((color ? "\x1b[0m" : "") + "\n"); blank = false; }
            (rowOpen, talking, shown) = (false, false, "");
            if (status != "") Draw();
        }
    }

    /// 바뀐 줄만 최대 몇 줄 보여 준다
    public static void Changes(string before, string after, int most = 14)
    {
        var lines = Compare(before.Split('\n'), after.Split('\n'));
        foreach (var (kind, text) in lines.Take(most)) Line("     " + Fit(kind == '+' ? Green("+ " + text) : Red("- " + text), Wide - 6));
        if (lines.Count > most) Line(Dim($"     ... {lines.Count - most}줄 더"));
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

