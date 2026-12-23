using System.Text;

namespace MikaEngine.Cli;

/// 터미널 화면. 프로그램이 내보낸 글과 제어 문자를 받아 칸마다 무엇이 있는지 기억한다
sealed class Grid
{
    /// 색은 0xRRGGBB, 정하지 않았으면 -1
    public struct Cell
    {
        public string? Text;        // null은 빈칸, ""은 두 칸짜리 글자의 뒤 칸
        public int Ink, Paper;
        public byte Look;           // 1 굵게, 2 밑줄, 4 흐리게
        public readonly bool Same(Cell o) => Ink == o.Ink && Paper == o.Paper && Look == o.Look;
    }
    const int most = 4000;          // 위로 올라간 줄은 이만큼 기억한다
    public int Wide { get; private set; }
    public int High { get; private set; }
    public int X, Y;
    public bool Shown = true, Pasting;
    public string Title = "";
    /// 프로그램이 물어본 것에 돌려줄 답
    public Action<string> Answer = _ => { };
    readonly List<Cell[]> past = [];
    Cell[][] rows, other = [];
    int top, low, keepX, keepY, dropped;
    bool wrap, alternate, reverse;
    Cell pen = new() { Ink = -1, Paper = -1 }, keptPen = new() { Ink = -1, Paper = -1 };

    public Grid(int wide, int high)
    {
        (Wide, High, low) = (wide, high, high - 1);
        rows = Fresh();
    }
    Cell[] Line() { var l = new Cell[Wide]; Array.Fill(l, Blank); return l; }
    Cell[][] Fresh() => [.. Enumerable.Range(0, High).Select(_ => Line())];
    Cell Blank => new() { Ink = -1, Paper = pen.Paper };
    /// 기억하는 줄 수. 0번이 가장 오래된 줄이다
    public int Count => past.Count + High;
    /// 지금까지 잊은 줄 수. 이것을 더하면 줄 번호가 바뀌지 않는다
    public int Dropped => dropped;
    public int Top => past.Count;
    public Cell[] Row(int n) => n < past.Count ? past[n] : rows[n - past.Count];

    public void Resize(int wide, int high)
    {
        if (wide == Wide && high == High) return;
        // 낮아지면 커서가 보이도록 위의 줄을 올려 보내고, 높아지면 아래에 빈 줄을 붙인다
        var all = rows.ToList();
        while (all.Count > high)
        {
            if (Y < all.Count - 1) { all.RemoveAt(all.Count - 1); continue; }
            if (!alternate) Push(all[0]);
            all.RemoveAt(0);
            Y--;
        }
        (Wide, High) = (wide, high);
        rows = [.. all.Select(Cut)];
        while (rows.Length < high) rows = [.. rows, Line()];
        if (alternate) other = [.. other.Take(high).Select(Cut)];
        while (alternate && other.Length < high) other = [.. other, Line()];
        (top, low, wrap) = (0, high - 1, false);
        (X, Y) = (Math.Clamp(X, 0, wide - 1), Math.Clamp(Y, 0, high - 1));
        Cell[] Cut(Cell[] old) { var l = new Cell[wide]; Array.Fill(l, new Cell { Ink = -1, Paper = -1 }); Array.Copy(old, l, Math.Min(old.Length, wide)); return l; }
    }
    void Push(Cell[] line)
    {
        past.Add(line);
        if (past.Count > most) { past.RemoveRange(0, 500); dropped += 500; }
    }

    // ---- 받은 글 읽기 ----
    int state;                  // 0 글, 1 ESC 뒤, 2 CSI, 3 OSC, 4 OSC 안의 ESC, 5 한 글자 버리기
    readonly StringBuilder held = new();
    char high;

    public void Feed(string text)
    {
        foreach (char c in text)
            switch (state)
            {
                case 1:
                    state = 0;
                    held.Clear();
                    if (c == '[') state = 2;
                    else if (c is ']' or 'P' or '^' or '_') state = 3;
                    else if (c is '(' or ')' or '#' or '*' or '+') state = 5;
                    else if (c == '7') Keep();
                    else if (c == '8') Back();
                    else if (c == 'D') Down();
                    else if (c == 'E') { X = 0; Down(); }
                    else if (c == 'M') { if (Y == top) Slide(top, low, -1); else if (Y > 0) Y--; }
                    else if (c == 'c') { pen = new() { Ink = -1, Paper = -1 }; rows = Fresh(); (X, Y, top, low) = (0, 0, 0, High - 1); }
                    break;
                case 2:
                    if (c is >= '@' and <= '~') { state = 0; Order(c, held.ToString()); }
                    else if (c == '\x1b') state = 1;
                    else if (held.Length < 200) held.Append(c);
                    break;
                case 3:
                    if (c == '\a') { state = 0; Name(); }
                    else if (c == '\x1b') state = 4;
                    else if (held.Length < 4000) held.Append(c);
                    break;
                case 4:
                    state = 0;
                    if (c == '\\') Name(); else { state = 1; Feed(c.ToString()); }
                    break;
                case 5: state = 0; break;
                default:
                    if (c == '\x1b') state = 1;
                    else if (c == '\r') (X, wrap) = (0, false);
                    else if (c is '\n' or '\v' or '\f') Down();
                    else if (c == '\b') (X, wrap) = (Math.Max(X - 1, 0), false);
                    else if (c == '\t') X = Math.Min(X / 8 * 8 + 8, Wide - 1);
                    else if (c < ' ' || c is >= '\x7f' and < '\xa0') { }
                    else if (char.IsHighSurrogate(c)) high = c;
                    else if (char.IsLowSurrogate(c)) { if (high != 0) Put($"{high}{c}", 2); high = '\0'; }
                    else Put(c.ToString(), Size(c));
                    break;
            }
    }
    static int Size(char c) => c is '\u200d' or (>= '\ufe00' and <= '\ufe0f') or (>= '\u0300' and <= '\u036f') ? 0 : Screen.Width(c);
    void Name() { string s = held.ToString(); if (s.StartsWith("0;") || s.StartsWith("2;")) Title = s[2..]; }
    void Keep() => (keepX, keepY, keptPen) = (X, Y, pen);
    void Back() => (X, Y, pen, wrap) = (Math.Min(keepX, Wide - 1), Math.Min(keepY, High - 1), keptPen, false);

    void Put(string s, int size)
    {
        if (size == 0) return;
        if (wrap || X + size > Wide) { X = 0; Down(); }
        var row = rows[Y];
        Break(row, X);
        if (size == 2 && X + 1 < Wide) Break(row, X + 1);
        var cell = pen;
        if (reverse) (cell.Ink, cell.Paper) = (pen.Paper < 0 ? 0x0c0c0c : pen.Paper, pen.Ink < 0 ? 0xcccccc : pen.Ink);
        cell.Text = s == " " ? null : s;
        row[X] = cell;
        if (size == 2 && X + 1 < Wide) { cell.Text = ""; row[X + 1] = cell; }
        X += size;
        wrap = X >= Wide;
        if (wrap) X = Wide - 1;
    }
    /// 두 칸짜리 글자의 한쪽을 덮어쓰면 나머지 한쪽도 지운다
    static void Break(Cell[] row, int x)
    {
        if (row[x].Text == "" && x > 0) row[x - 1].Text = null;
        if (x + 1 < row.Length && row[x + 1].Text == "") row[x + 1].Text = null;
    }
    void Down()
    {
        wrap = false;
        if (Y == low) Slide(top, low, 1); else if (Y < High - 1) Y++;
    }
    /// from부터 to까지의 줄을 n줄 위로 민다. 음수면 아래로
    void Slide(int from, int to, int n)
    {
        for (int k = Math.Min(Math.Abs(n), to - from + 1); k > 0; k--)
            if (n > 0)
            {
                if (from == 0 && !alternate) Push(rows[0]);
                Array.Copy(rows, from + 1, rows, from, to - from);
                rows[to] = Line();
            }
            else
            {
                Array.Copy(rows, from, rows, from + 1, to - from);
                rows[from] = Line();
            }
    }
    void Wipe(int y, int from, int to)
    {
        from = Math.Max(from, 0);
        to = Math.Min(to, Wide - 1);
        if (from > to) return;
        Break(rows[y], from);
        Break(rows[y], to);
        for (int x = from; x <= to; x++) rows[y][x] = Blank;
    }
    void Order(char what, string body)
    {
        char mark = body.Length > 0 && body[0] is '?' or '>' or '=' or '!' ? body[0] : ' ';
        int[] n = [.. (mark == ' ' ? body : body[1..]).Replace(':', ';').Split(';').Select(p => int.TryParse(p.TrimEnd(' ', '$', '"', '\''), out int v) ? Math.Min(v, 100000) : 0)];
        int one = Math.Max(n[0], 1);
        if (what is not ('m' or 'h' or 'l' or 'c' or 'n')) wrap = false;
        if (mark == '?' && what is 'h' or 'l' && mark == '?') { foreach (int k in n) Mode(k, what == 'h'); return; }
        if (what == 'c') { if (mark == ' ') Answer("\x1b[?1;2c"); return; }
        if (what == 'n') { if (n[0] == 6) Answer($"\x1b[{Y + 1};{X + 1}R"); else if (n[0] == 5) Answer("\x1b[0n"); return; }
        if (mark != ' ') return;
        switch (what)
        {
            case 'A': Y = Math.Max(Y - one, Y >= top ? top : 0); break;
            case 'B' or 'e': Y = Math.Min(Y + one, Y <= low ? low : High - 1); break;
            case 'C' or 'a': X = Math.Min(X + one, Wide - 1); break;
            case 'D': X = Math.Max(X - one, 0); break;
            case 'E': (X, Y) = (0, Math.Min(Y + one, High - 1)); break;
            case 'F': (X, Y) = (0, Math.Max(Y - one, 0)); break;
            case 'G' or '`': X = Math.Min(one, Wide) - 1; break;
            case 'd': Y = Math.Min(one, High) - 1; break;
            case 'H' or 'f': (Y, X) = (Math.Min(one, High) - 1, Math.Min(n.Length > 1 ? Math.Max(n[1], 1) : 1, Wide) - 1); break;
            case 'J':
                if (n[0] == 3) { dropped += past.Count; past.Clear(); break; }
                if (n[0] == 0) Wipe(Y, X, Wide - 1);
                if (n[0] == 1) Wipe(Y, 0, X);
                for (int y = n[0] == 0 ? Y + 1 : 0; y < (n[0] == 1 ? Y : High); y++) Wipe(y, 0, Wide - 1);
                break;
            case 'K': Wipe(Y, n[0] == 0 ? X : 0, n[0] == 1 ? X : Wide - 1); break;
            case 'X': Wipe(Y, X, X + one - 1); break;
            case 'P' or '@':
                one = Math.Min(one, Wide - X);
                Break(rows[Y], X);
                if (what == 'P') Array.Copy(rows[Y], X + one, rows[Y], X, Wide - X - one); else Array.Copy(rows[Y], X, rows[Y], X + one, Wide - X - one);
                for (int x = 0; x < one; x++) rows[Y][what == 'P' ? Wide - 1 - x : X + x] = Blank;
                break;
            case 'L' or 'M' when Y >= top && Y <= low:
                // 줄을 지우는 것은 위로 올라간 줄로 남기지 않는다
                (bool was, alternate) = (alternate, true);
                Slide(Y, low, what == 'M' ? one : -one);
                alternate = was;
                break;
            case 'S': Slide(top, low, one); break;
            case 'T': Slide(top, low, -one); break;
            case 'r':
                (top, low) = (one - 1, (n.Length > 1 && n[1] > 0 ? Math.Min(n[1], High) : High) - 1);
                if (top >= low) (top, low) = (0, High - 1);
                (X, Y) = (0, 0);
                break;
            case 's': Keep(); break;
            case 'u': Back(); break;
            case 'm': Color(n); break;
        }
    }
    void Mode(int k, bool on)
    {
        if (k == 25) Shown = on;
        if (k == 2004) Pasting = on;
        if (k is 47 or 1047 or 1049 && on != alternate)
        {
            if (on) { Keep(); (other, rows) = (rows, Fresh()); }
            else { (rows, other) = (other, []); Back(); }
            (alternate, top, low) = (on, 0, High - 1);
        }
    }
    static readonly int[] basic = [0x0c0c0c, 0xe05561, 0x5fb878, 0xd8a657, 0x5b8def, 0xb77ee0, 0x4fb3bf, 0xcccccc, 0x767676, 0xff7a85, 0x7fd99a, 0xf0c674, 0x82aaff, 0xd3a4ff, 0x7fdbe6, 0xf2f2f2];
    static int Palette(int n) => n < 16 ? basic[Math.Max(n, 0)] : n > 231 ? (Math.Min(n, 255) - 232) * 10 + 8 is var g ? g << 16 | g << 8 | g : 0
        : Part((n - 16) / 36) << 16 | Part((n - 16) / 6 % 6) << 8 | Part((n - 16) % 6);
    static int Part(int v) => v == 0 ? 0 : 55 + v * 40;
    void Color(int[] n)
    {
        for (int i = 0; i < n.Length; i++)
        {
            int k = n[i];
            if (k == 0) { pen = new() { Ink = -1, Paper = -1 }; reverse = false; }
            else if (k == 1) pen.Look |= 1;
            else if (k == 2) pen.Look |= 4;
            else if (k == 4) pen.Look |= 2;
            else if (k == 7) reverse = true;
            else if (k == 22) pen.Look &= 0xfa;
            else if (k == 24) pen.Look &= 0xfd;
            else if (k == 27) reverse = false;
            else if (k is >= 30 and <= 37) pen.Ink = basic[k - 30];
            else if (k is >= 90 and <= 97) pen.Ink = basic[k - 82];
            else if (k == 39) pen.Ink = -1;
            else if (k is >= 40 and <= 47) pen.Paper = basic[k - 40];
            else if (k is >= 100 and <= 107) pen.Paper = basic[k - 92];
            else if (k == 49) pen.Paper = -1;
            else if (k is 38 or 48)
            {
                int c = -1;
                if (i + 2 < n.Length && n[i + 1] == 5) { c = Palette(n[i + 2]); i += 2; }
                else if (i + 4 < n.Length && n[i + 1] == 2) { c = (n[i + 2] & 255) << 16 | (n[i + 3] & 255) << 8 | n[i + 4] & 255; i += 4; }
                else break;
                if (k == 38) pen.Ink = c; else pen.Paper = c;
            }
        }
    }

    /// 한 줄을 색이 같은 토막으로: 칸 \t 칸 수 \t 글자색 \t 바탕색 \t 모양 \t 글 을 이어 붙인다. 폭이 두 칸이거나 고정폭 글꼴에 없는 글자는 하나씩 따로 준다
    public static string Runs(Cell[] row)
    {
        var s = new StringBuilder();
        int end = row.Length;
        while (end > 0 && row[end - 1].Text == null && row[end - 1].Paper < 0) end--;
        for (int x = 0; x < end;)
        {
            var c = row[x];
            int from = x;
            string text;
            bool lone = c.Text is { Length: > 0 } t && t[0] > '~';
            if (lone)
            {
                text = c.Text!;
                x++;
                if (x < end && row[x].Text == "") x++;
                else while (x < end && row[x].Text == c.Text && row[x].Same(c)) { text += c.Text; x++; }     // ─ 같은 것이 이어지면 묶는다
            }
            else
            {
                var b = new StringBuilder();
                while (x < end && row[x].Same(c) && (row[x].Text is null or "" || row[x].Text![0] <= '~')) b.Append(row[x++].Text is { Length: > 0 } one ? one : " ");
                text = b.ToString();
            }
            if (text.Trim(' ') == "" && c.Paper < 0 && (c.Look & 2) == 0) continue;
            s.Append(from).Append('\t').Append(x - from).Append('\t').Append(Hex(c.Ink)).Append('\t').Append(Hex(c.Paper)).Append('\t').Append(c.Look).Append('\t').Append(text).Append('\t');
        }
        return s.ToString();
        static string Hex(int c) => c < 0 ? "" : "#" + c.ToString("x6");
    }
    /// 고른 자리의 글. 줄은 0번이 가장 오래된 줄이다
    public string Copy(int x1, int y1, int x2, int y2)
    {
        if ((y2, x2).CompareTo((y1, x1)) < 0) (x1, y1, x2, y2) = (x2, y2, x1, y1);
        var all = new List<string>();
        for (int y = Math.Max(y1, 0); y <= Math.Min(y2, Count - 1); y++)
        {
            var row = Row(y);
            var s = new StringBuilder();
            for (int x = y == y1 ? Math.Max(x1, 0) : 0; x < (y == y2 ? Math.Min(x2, row.Length) : row.Length); x++) s.Append(row[x].Text ?? " ");
            all.Add(s.ToString().TrimEnd());
        }
        return string.Join("\n", all);
    }
}
