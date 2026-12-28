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
        // 한글 콘솔은 이런 기호를 두 칸으로 그리기도 한다. 콘솔마다 다르므로 직접 써 보고 잰다
        foreach (char c in "·■○◔◑◕●✻▶⏸⎿⠋⠙⠹⠸⠼⠴⠦⠧⠇⠏█▀▄▌▐░▒▓")
        {
            pen.Append('\r').Append(c);
            Out();
            if (Console.CursorLeft == 2) broad.Add(c);
        }
        pen.Append("\r\x1b[K");
        Out();
        IntPtr input = GetStdHandle(-10);
        if (GetConsoleMode(input, out int first)) AppDomain.CurrentDomain.ProcessExit += (_, _) => SetConsoleMode(input, first);
        (seenWide, seenHigh) = Size();
        Painting();
    }
    /// 일하는 동안에는 창을 마우스로 눌러도 글자 선택이 시작되지 않게 한다. 선택하고 있으면 콘솔이 쓰기를 모두 멈춘다
    static void Mouse(bool pick)
    {
        IntPtr input = GetStdHandle(-10);
        if (Keys && GetConsoleMode(input, out int mode)) SetConsoleMode(input, 0x80 | (pick ? mode | 0x40 : mode & ~0x40));
    }

    // ---- 화면에 내보내기. 모든 글은 pen에 모았다가 한 번에 쓴다. AI의 말은 heard에 쌓이고 그리는 스레드가 정해진 간격으로 옮겨 적으므로, 글이 빨리 와도 입력이 밀리지 않는다 ----
    static readonly StringBuilder pen = new(), heard = new();
    static readonly Stream raw = Console.OpenStandardOutput();
    static Thread? painter;
    static int hold;            // 여러 줄을 쓰는 중. 다 쓴 다음 한 번만 그린다
    static void Out()
    {
        if (pen.Length == 0) return;
        byte[] all = Encoding.UTF8.GetBytes(pen.ToString());
        pen.Clear();
        try { raw.Write(all); raw.Flush(); } catch (IOException) { }
    }
    static void All(Action write)
    {
        lock (gate)
        {
            hold++;
            try { write(); }
            finally { if (--hold == 0) { if (status != "") Draw(); else Out(); } }
        }
    }
    static void Painting()
    {
        if (painter == null) { painter = new Thread(Paints) { IsBackground = true, Name = "그리기" }; painter.Start(); }
    }
    static void Paints()
    {
        for (int n = 1; ; n++)
        {
            Thread.Sleep(50);
            lock (gate)
            {
                bool more;
                lock (heard) more = heard.Length > 0;
                Refit();
                if (more) All(Hear);
                else if (status != "" && n % 2 == 0) Spin();
            }
        }
    }
    // ---- 창 크기가 바뀌면 지금까지의 글을 새 폭으로 다시 쓴다. 이미 쓴 줄은 터미널이 멋대로 접어서 커서 자리가 어긋난다 ----
    static readonly List<Action> past = [];     // 다시 쓰는 법. 오래된 것부터
    static readonly StringBuilder said = new(); // 지금 오는 중인 AI의 말
    static int depth;                           // 겹쳐 부른 쓰기. 바깥 것만 남긴다
    static bool replaying;
    static int seenWide, seenHigh, nextWide, nextHigh;
    static long turnedAt;
    public static volatile int Turns;           // 다시 그린 횟수. 입력 줄은 이것이 바뀌면 다시 그린다
    public static event Action? Turned;
    static (int, int) Size() { try { return (Console.WindowWidth, Console.WindowHeight); } catch (IOException) { return (seenWide, seenHigh); } }
    static void Record(Action again)
    {
        past.Add(again);
        if (past.Count > 600) past.RemoveRange(0, 100);
    }
    /// 쓰고, 창이 바뀌면 다시 쓸 수 있게 남긴다
    public static void Block(Action write) => All(() =>
    {
        depth++;
        try { write(); }
        finally { depth--; }
        if (depth == 0 && !replaying && Keys) Record(write);
    });
    static void Refit()
    {
        if (!Keys) return;
        var (w, h) = Size();
        if (w == seenWide && h == seenHigh) { turnedAt = 0; return; }
        // 끌고 있는 동안에는 기다렸다가 멈춘 뒤에 한 번만 그린다
        if (turnedAt == 0 || w != nextWide || h != nextHigh) { (nextWide, nextHigh, turnedAt) = (w, h, Environment.TickCount64); return; }
        if (Environment.TickCount64 - turnedAt < 150) return;
        (seenWide, seenHigh, turnedAt) = (w, h, 0);
        Replay();
        Turns++;
        Turned?.Invoke();
    }
    static void Replay()
    {
        replaying = true;
        hold++;
        try
        {
            pen.Clear().Append("\x1b[0m\x1b[?25l\x1b[H\x1b[2J\x1b[3J");
            (drawn, away, textCol, rowOpen, column, talking, shown, bold, code, stars, wordWidth, blank, below) = (false, 0, 0, false, 0, false, "", false, false, 0, 0, true, []);
            word.Clear();
            foreach (var again in past.ToArray()) again();
            if (said.Length > 0) { foreach (char c in said.ToString()) Take(c); }
        }
        finally
        {
            hold--;
            replaying = false;
        }
        Out();
        try { textCol = Console.CursorLeft; } catch (IOException) { }
        if (status != "") Draw();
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
    static readonly HashSet<char> broad = [];
    public static int Width(char c) => broad.Contains(c) ? 2 :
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
    /// 글에 섞인 제어 문자를 뺀다. 색 표시만 남긴다. 그대로 두면 파일이나 AI의 글이 터미널을 마음대로 조종할 수 있다
    static string Plain(string s) => System.Text.RegularExpressions.Regex.Replace(s, @"\x1b(?!\[[0-9;]*m)|[\x00-\x08\x0b-\x1a\x1c-\x1f\x7f-\x9f]", "");
    public static List<string> Wrap(string s, int most)
    {
        s = Plain(s);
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
    /// btop처럼 네모로 채운 막대
    public static string Meter(double part, int cells)
    {
        cells = Math.Max(cells / Width('■'), 1);
        int n = part <= 0 ? 0 : Math.Clamp((int)Math.Round(part * cells), 1, cells);
        return Fade(new string('■', n), 0, cells) + Paint("38;2;60;56;70", new string('■', cells - n));
    }

    /// 한도를 쓴 정도. 넉넉하면 초록, 60%부터 노랑, 85%부터 빨강
    public static string Gauge(double percent, int cells)
    {
        cells = Math.Max(cells / Width('■'), 1);
        int n = percent <= 0 ? 0 : Math.Clamp((int)Math.Round(percent / 100 * cells), 1, cells);
        return Level(percent, new string('■', n)) + Paint("38;2;60;56;70", new string('■', cells - n));
    }
    public static string Level(double percent, string text) => Paint(percent >= 85 ? "91" : percent >= 60 ? "93" : "92", text);

    // ---- 창 아래에 붙는 부분: 하는 일, 입력 줄, 안내. 글을 쓸 때마다 지웠다가 다시 그린다 ----
    static List<string> below = [];     // 지금 그릴 아래 부분
    static int cursorRow, cursorCol;    // 그 안에서 커서가 놓일 자리. 줄이 -1이면 커서를 숨긴다
    static int away;                    // 글이 끝난 자리에서 커서까지 내려온 줄 수
    static int textCol;                 // 글이 끝난 자리의 칸
    static bool drawn;
    static string status = "";
    static readonly Stopwatch clock = new();
    static int spinAt;                  // 커서에서 하는 일 줄까지의 줄 수
    public static string Foot = "";     // 맨 아래 안내
    public static IReadOnlyList<string> Later = [];     // 일이 끝나면 이어서 보낼 말

    public static void Clear()
    {
        if (!Keys) return;
        lock (gate)
        {
            Wipe();
            past.Clear();
            // 화면에 있던 글은 지우지 않고 위로 올려 보낸다
            pen.Append(new string('\n', Console.WindowHeight) + "\x1b[H");
            blank = true;
            Out();
        }
    }
    /// 입력 줄 모양: 오른쪽 위 곁글, 위아래 줄, 안내
    public static List<string> Frame(IEnumerable<string> rows, string side, IEnumerable<string> foot)
    {
        var all = new List<string>();
        side = Fit(side, Wide - 2);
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
    static string Doing() => Fit(Accent("⠋⠙⠹⠸⠼⠴⠦⠧⠇⠏"[(int)(clock.ElapsedMilliseconds / 100 % 10)].ToString()) + " " + status + Dim($"  {clock.Elapsed.TotalSeconds:n0}초  (Esc 멈춤)"), Wide);
    /// 하는 일 줄만 다시 쓴다. 입력 줄은 건드리지 않아서 한글을 조합하는 중에도 흔들리지 않는다
    static void Spin()
    {
        if (!Keys) return;
        if (!drawn || spinAt == 0) { Draw(); return; }
        pen.Append("\x1b[?25l").Append(Down(spinAt)).Append('\r').Append(Doing()).Append("\x1b[K").Append(Down(-spinAt)).Append(Column(away == 0 ? textCol : cursorCol)).Append(away == 0 ? "" : "\x1b[?25h");
        Out();
    }
    static string Down(int n) => n == 0 ? "" : n > 0 ? $"\x1b[{n}B" : $"\x1b[{-n}A";
    static void Draw()
    {
        if (hold > 0) return;
        Out();
        if (!Keys) return;
        List<string> all = below;
        int row = below.Count > 0 ? cursorRow : -1;
        if (status != "")
        {
            all = ["", Doing(), .. Later.Select(l => Fit(Dim("  다음  " + l.Replace('\n', ' ')), Wide)), .. below.Count > 0 ? below : [Foot]];
            if (row >= 0) row += all.Count - below.Count;
        }
        else if (all.Count == 0) return;
        // 지금 자리를 알아내 창 맨 아래까지 빈 줄로 채운다
        if (!drawn) textCol = Console.CursorLeft;
        int top = Console.CursorTop - Console.WindowTop - (drawn ? away : 0) + 1;
        int most = Math.Max(Console.WindowHeight - 1, 3), cut = Math.Max(all.Count - most, 0);
        var show = all[cut..];
        int gap = Math.Max(Console.WindowHeight - top - show.Count, 0), at = row < 0 ? -1 : Math.Max(row - cut, 0);
        pen.Append("\x1b[?2026h\x1b[?25l").Append(Back());
        pen.Append("\x1b[J\n").Append('\n', gap).AppendJoin("\x1b[K\n", show).Append("\x1b[K");
        int last = gap + show.Count;
        away = at < 0 ? 0 : gap + 1 + at;
        spinAt = cut > 0 ? 0 : gap + 2 - away;
        if (last - away > 0) pen.Append($"\x1b[{last - away}A");
        pen.Append(at < 0 ? Column(textCol) : Column(cursorCol) + "\x1b[?25h").Append("\x1b[?2026l");
        Out();
        drawn = true;
    }
    static string Column(int n) => n > 0 ? $"\r\x1b[{n}C" : "\r";
    /// 글이 끝난 자리로 돌아가는 글
    static string Back() => drawn ? (away > 0 ? $"\x1b[{away}A" : "") + Column(textCol) : "";
    static string Tail(string s, int most) { while (Width(s) > most) s = s[1..]; return s; }
    static void Wipe()
    {
        if (drawn) pen.Append(Back() + "\x1b[J\x1b[?25h" + (rowOpen ? shown : ""));
        (drawn, away) = (false, 0);
    }
    /// 아래 부분을 치운다
    public static void Bare() { lock (gate) { Wipe(); below = []; if (hold == 0) Out(); } }

    // ---- 글 ----
    static bool rowOpen;        // 글이 오는 중인 줄이 있다
    static int column;
    static bool blank = true;   // 바로 위가 빈 줄이다
    public static void Line(string text = "") => Block(() =>
    {
        EndSay();
        Wipe();
        if (!Keys) pen.Append(Plain(text) + "\n");
        else foreach (string l in Wrap(text, Wide)) pen.Append(l + "\n");
        blank = text == "";
    });
    /// 한 덩어리의 첫 줄. 위를 한 줄 띄운다
    public static void Head(string text) => Block(() =>
    {
        EndSay();
        if (Keys && !blank) Line();
        Line(text);
    });
    /// 바로 위에 딸린 글
    public static void Under(string text) => Block(() =>
    {
        bool first = true;
        foreach (string l in Wrap(text, Wide - 6)) { Line((first ? Dim("  ⎿  ") : "     ") + l); first = false; }
    });
    /// 사용자가 한 말. 바탕색으로 구분한다
    public static void Mine(IEnumerable<string> rows) => Block(() =>
    {
        if (!blank) Line();
        foreach (string r in rows) Line(color ? "\x1b[48;2;44;38;54m" + Fill(r.Replace("\x1b[0m", "\x1b[0;48;2;44;38;54m"), Wide) + "\x1b[0m" : r);
    });

    /// 하는 일을 입력 줄 위에 보여 준다. ""이면 지운다
    public static void Status(string text)
    {
        lock (gate)
        {
            if (text != "" && status == "") { clock.Restart(); Mouse(false); }
            if (text == "" && status != "") { EndSay(); Mouse(true); }
            Painting();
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
    public static void Say(string text) { lock (heard) heard.Append(text); }
    static void Hear()
    {
        string text;
        lock (heard) { text = heard.ToString(); heard.Clear(); }
        if (text != "")
        {
            Wipe();
            if (Keys) said.Append(text);
            foreach (char c in text) Take(c);
        }
    }
    static void Take(char c)
    {
        if (char.IsControl(c) && c != '\n' && c != '\t' || !talking && word.Length == 0 && char.IsWhiteSpace(c)) return;       // 말머리의 빈칸은 버린다
        if (c == '*' && !code) { if (++stars == 2) { stars = 0; bold = !bold; word.Append(Style); } return; }
        if (stars == 1) { stars = 0; Put('*'); }
        if (c == '`') { code = !code; word.Append(Style); return; }
        Put(c);
    }
    static void Put(char c)
    {
        if (c == '\n')
        {
            Flush();
            if (bold || code) (bold, code) = (false, false);
            if (!rowOpen) Begin();
            blank = column == 0;
            pen.Append((color ? "\x1b[0m" : "") + "\n");
            rowOpen = false;
        }
        else if (c == ' ')
        {
            Flush();
            if (!Keys || column < Wide - 3) { if (!rowOpen) Begin(); pen.Append(' '); column++; }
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
            if (!talking && !blank) pen.Append("\n");
            pen.Append(talking ? "  " : Bold("●") + " ");
        }
        talking = true;
        pen.Append(shown);
        (rowOpen, column) = (true, 0);
    }
    static void Flush()
    {
        if (word.Length == 0) return;
        if (rowOpen && Keys && column + wordWidth > Wide - 3) { pen.Append("\n"); rowOpen = false; }
        if (!rowOpen) Begin();
        pen.Append(word);
        shown = Style;
        column += wordWidth;
        word.Clear();
        wordWidth = 0;
    }
    public static void EndSay() => All(() =>
    {
        if (replaying) return;
        Hear();
        // 끝난 말은 한 덩어리로 남긴다
        if (said.Length > 0)
        {
            string all = said.ToString();
            said.Clear();
            Record(() => { foreach (char c in all) Take(c); Close(); });
        }
        Close();
    });
    static void Close()
    {
        if (!talking && word.Length == 0 && stars == 0) return;
        Wipe();
        if (stars == 1) word.Append('*');
        if (wordWidth > 0 || stars == 1) Flush();
        word.Clear();
        (bold, code, stars, wordWidth) = (false, false, 0, 0);
        if (rowOpen) { pen.Append((color ? "\x1b[0m" : "") + "\n"); blank = false; }
        (rowOpen, talking, shown) = (false, false, "");
    }

    /// 바뀐 줄만 최대 몇 줄 보여 준다
    public static void Changes(string before, string after, int most = 14) => Block(() =>
    {
        var lines = Compare(before.Split('\n'), after.Split('\n'));
        foreach (var (kind, text) in lines.Take(most)) Line("     " + Fit(kind == '+' ? Green("+ " + text) : Red("- " + text), Wide - 6));
        if (lines.Count > most) Line(Dim($"     ... {lines.Count - most}줄 더"));
    });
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

