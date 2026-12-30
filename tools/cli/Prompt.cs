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
        reading = true;
        try
        {
            while (true)
            {
                Got got = Got.More;
                for (int ticks = 0; !Console.KeyAvailable && got == Got.More; ticks++)
                {
                    if (wantVoice) { wantVoice = false; Start(); Draw(); }
                    if (voice != null)
                    {
                        got = Follow();
                        if (ticks % 6 == 0 || voice == null) Draw();    // 소리 막대를 움직인다
                    }
                    else if (Stale || turns != Screen.Turns) { turns = Screen.Turns; Draw(); }
                    Thread.Sleep(15);
                }
                if (got == Got.More)
                {
                    var key = Console.ReadKey(true);
                    if (voice != null && Listening(key)) { Draw(); continue; }
                    got = Press(key);
                }
                switch (got)
                {
                    case Got.Quit: Finish(""); return null;
                    case Got.Line: Finish(done); return done;
                }
                if (!Console.KeyAvailable) Draw();
            }
        }
        finally
        {
            reading = false;
            voice?.Cancel();
            voice = null;
        }
    }

    // ---- 말로 입력 ----
    Voice? voice;
    bool reading, wantVoice, send;
    int voiceAt, voiceLength;
    long voiceFrom;
    string voiceShown = "", note = "";
    (string Text, int At) voiceBefore;
    /// 다음에 입력을 받을 때부터 듣는다
    public void Listen() => wantVoice = true;
    void Start()
    {
        if (!File.Exists(Voice.Model)) { note = "음성 모델이 없어요. /마이크 를 입력하면 내려받아요"; return; }
        voiceBefore = (text.ToString(), at);
        Keep();
        Cut();
        (voiceAt, voiceLength, voiceShown, send, note) = (at, 0, "", false, "");
        (voice, voiceFrom) = (new Voice(), Environment.TickCount64);
    }
    /// 받아쓴 글을 입력 줄에 채운다. 다 끝났고 보내기로 했으면 Line
    Got Follow()
    {
        var v = voice!;
        bool finished = v.Done;
        string said = v.Text;
        if (said != voiceShown)
        {
            voiceShown = said;
            string put = (voiceAt > 0 && !char.IsWhiteSpace(text[voiceAt - 1]) && said != "" ? " " : "") + said;
            text.Remove(voiceAt, voiceLength).Insert(voiceAt, put);
            voiceLength = put.Length;
            (at, mark) = (voiceAt + voiceLength, -1);
        }
        if (!finished) return Got.More;
        voice = null;
        if (v.Error != "") note = v.Error;
        return send && v.Error == "" && text.Length > 0 ? Press(new ConsoleKeyInfo('\r', ConsoleKey.Enter, false, false, false)) : Got.More;
    }
    /// 듣는 중에 누른 키. 여기서 다 처리했으면 참. 다른 키는 듣기를 멈추고 평소처럼 처리한다
    bool Listening(ConsoleKeyInfo k)
    {
        if (k.Key == ConsoleKey.F2) voice!.End();
        else if (k.Key == ConsoleKey.Enter && k.Modifiers == 0) { send = true; voice!.End(); }
        else if (k.Key == ConsoleKey.Escape)
        {
            voice!.Cancel();
            voice = null;
            text.Clear().Append(voiceBefore.Text);
            (at, mark) = (voiceBefore.At, -1);
        }
        else
        {
            voice!.Cancel();
            voice = null;
            return false;
        }
        return true;
    }
    string Meter()
    {
        var v = voice!;
        var levels = v.Levels;
        string bars = new(Enumerable.Range(0, 16).Select(i => "▁▂▃▄▅▆▇█"[i < 16 - levels.Length ? 0 : (int)(levels[i - (16 - levels.Length)] * 7)]).ToArray());
        char spin = "|/-\\"[(int)(Environment.TickCount64 / 120 % 4)];
        string state = v.Ending ? $"{spin} 마무리하는 중" : !v.Ready ? $"{spin} 모델 불러오는 중 (말해도 돼요)" : v.Heard ? "듣는 중" : Environment.TickCount64 - voiceFrom < 5000 ? "듣는 중 · 말해 보세요" : "소리가 안 들려요 · 윈도우 기본 마이크를 확인하세요";
        return "  " + Screen.Red("● " + bars) + "  " + state + Screen.Dim("  F2 끝 · Enter 보내기 · Esc 취소");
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
    void Put(string s) { text.Clear().Append(s); (at, back, mark) = (text.Length, history.Count, -1); }

    // ---- 고르기와 되돌리기 ----
    int mark = -1;      // 고르기 시작한 자리. 고른 것이 없으면 -1
    readonly Stack<(string Text, int At)> before = new(), after = new();
    bool typing;        // 글자를 이어서 치는 중. 되돌리면 한꺼번에 지워진다
    (int From, int To) Chosen => mark < 0 || mark == at ? (at, at) : (Math.Min(mark, at), Math.Max(mark, at));
    bool Picked => Chosen.From != Chosen.To;
    void Keep(bool letter = false)
    {
        if (!letter || !typing) before.Push((text.ToString(), at));
        typing = letter;
        after.Clear();
    }
    void Back(Stack<(string Text, int At)> from, Stack<(string Text, int At)> to)
    {
        if (!from.TryPop(out var s)) return;
        to.Push((text.ToString(), at));
        text.Clear().Append(s.Text);
        (at, mark, typing) = (Math.Min(s.At, text.Length), -1, false);
    }
    /// 고른 것을 지운다. 지웠으면 참
    bool Cut()
    {
        var (from, to) = Chosen;
        mark = -1;
        if (from == to) return false;
        text.Remove(from, to - from);
        at = from;
        return true;
    }
    void Insert(string s)
    {
        Keep(s.Length == 1 && !Picked && !char.IsWhiteSpace(s[0]));
        Cut();
        text.Insert(at, s);
        at += s.Length;
    }
    int Left(int i) => Math.Max(0, i - (Pair(text, i - 1) ? 2 : 1));
    int Right(int i) => Math.Min(text.Length, i + (Pair(text, i + 1) ? 2 : 1));
    int WordLeft(int i)
    {
        while (i > 0 && char.IsWhiteSpace(text[i - 1])) i--;
        while (i > 0 && !char.IsWhiteSpace(text[i - 1])) i--;
        return i;
    }
    int WordRight(int i)
    {
        while (i < text.Length && !char.IsWhiteSpace(text[i])) i++;
        while (i < text.Length && char.IsWhiteSpace(text[i])) i++;
        return i;
    }
    int LineStart(int i) { while (i > 0 && text[i - 1] != '\n') i--; return i; }
    int LineEnd(int i) { while (i < text.Length && text[i] != '\n') i++; return i; }
    /// 윗줄이나 아랫줄의 같은 칸. 그런 줄이 없으면 -1
    int Line(int i, bool up)
    {
        int start = LineStart(i), end = LineEnd(i), col = i - start;
        if (up) return start == 0 ? -1 : Math.Min(LineStart(start - 1) + col, start - 1);
        return end == text.Length ? -1 : Math.Min(end + 1 + col, LineEnd(end + 1));
    }
    /// 커서를 옮긴다. Shift를 누르고 있으면 고른다
    void Move(int to, bool shift)
    {
        if (!shift) mark = -1;
        else if (mark < 0) mark = at;
        at = to;
        typing = false;
    }

    Got Press(ConsoleKeyInfo k)
    {
        bool ctrl = (k.Modifiers & ConsoleModifiers.Control) != 0, alt = (k.Modifiers & ConsoleModifiers.Alt) != 0;
        bool shift = (k.Modifiers & ConsoleModifiers.Shift) != 0;
        bool wasLeaving = leaving, moved = false;
        var hit = Hints(text.ToString());
        leaving = false;
        if (ctrl && !alt && k.Key is ConsoleKey.C or ConsoleKey.X && Picked)
        {
            var (from, to) = Chosen;
            Desk.Copy(text.ToString(from, to - from));
            if (k.Key == ConsoleKey.X) { Keep(); Cut(); }
        }
        else if (k.Key == ConsoleKey.Escape && Picked) mark = -1;
        else if (ctrl && k.Key == ConsoleKey.C || k.Key == ConsoleKey.Escape)
        {
            if (text.Length == 0 && ctrl)
            {
                if (wasLeaving) return Got.Quit;
                leaving = true;
            }
            if (text.Length > 0) Keep();
            text.Clear();
            (at, mark) = (0, -1);
        }
        else if (ctrl && k.Key == ConsoleKey.D && text.Length == 0) return Got.Quit;
        else if (k.Key == ConsoleKey.Enter || k.KeyChar is '\r' or '\n')
        {
            // 붙여 넣은 글은 줄바꿈 뒤에 글자가 바로 이어진다
            if (ctrl || alt || shift || k.KeyChar == '\n' || Console.KeyAvailable) Insert("\n");
            else if (at > 0 && text[at - 1] == '\\') (text[at - 1], mark) = ('\n', -1);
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
                before.Clear();
                after.Clear();
                typing = false;
                pick = 0;
                return Got.Line;
            }
        }
        else if (k.Key == ConsoleKey.F2) { if (reading) Listen(); else return Got.More; }
        else if (k.Key == ConsoleKey.Tab && shift) Turn();
        else if (k.Key == ConsoleKey.Tab)
        {
            if (hit.Count > 0) { Keep(); text.Clear().Append(hit[pick].Name).Append(' '); (at, mark) = (text.Length, -1); }
        }
        else if (hit.Count > 0 && !shift && k.Key is (ConsoleKey.UpArrow or ConsoleKey.DownArrow))
        {
            pick = (pick + (k.Key == ConsoleKey.UpArrow ? hit.Count - 1 : 1)) % hit.Count;
            moved = true;
        }
        else if (k.Key == ConsoleKey.Backspace || ctrl && k.Key == ConsoleKey.W)
        {
            int from = ctrl ? WordLeft(at) : Left(at);
            if (Picked) { Keep(); Cut(); }
            else if (at > 0) { Keep(); text.Remove(from, at - from); (at, mark) = (from, -1); }
        }
        else if (k.Key == ConsoleKey.Delete)
        {
            int to = ctrl ? WordRight(at) : Right(at);
            if (Picked) { Keep(); Cut(); }
            else if (at < text.Length) { Keep(); text.Remove(at, to - at); mark = -1; }
        }
        else if (k.Key == ConsoleKey.LeftArrow) Move(!shift && Picked ? Chosen.From : ctrl ? WordLeft(at) : Left(at), shift);
        else if (k.Key == ConsoleKey.RightArrow) Move(!shift && Picked ? Chosen.To : ctrl ? WordRight(at) : Right(at), shift);
        else if (k.Key == ConsoleKey.Home) Move(ctrl ? 0 : LineStart(at), shift);
        else if (k.Key == ConsoleKey.End || ctrl && k.Key == ConsoleKey.E) Move(ctrl && k.Key == ConsoleKey.End ? text.Length : LineEnd(at), shift);
        else if (ctrl && !alt && k.Key == ConsoleKey.A) { (mark, at, typing) = (0, text.Length, false); }
        else if (ctrl && !alt && k.Key == ConsoleKey.V) { if (Desk.Paste().Replace("\r", "") is { Length: > 0 } pasted) Insert(string.Concat(pasted.Where(c => c is '\n' or '\t' || !char.IsControl(c)))); }
        else if (ctrl && !alt && k.Key == ConsoleKey.Z) Back(before, after);
        else if (ctrl && !alt && k.Key == ConsoleKey.Y) Back(after, before);
        else if (ctrl && k.Key == ConsoleKey.U) { Keep(); text.Remove(0, at); (at, mark) = (0, -1); }
        else if (k.Key is ConsoleKey.UpArrow or ConsoleKey.DownArrow)
        {
            bool up = k.Key == ConsoleKey.UpArrow;
            // 여러 줄이면 줄 사이를 먼저 옮긴다
            if (Line(at, up) is >= 0 and var there) Move(there, shift);
            else if (shift) Move(up ? 0 : text.Length, true);
            else
            {
                int to = back + (up ? -1 : 1);
                if (to < 0 || to > history.Count) return Got.More;
                if (back == history.Count) draft = text.ToString();
                back = to;
                text.Clear().Append(to == history.Count ? draft : history[to]);
                (at, mark) = (text.Length, -1);
            }
        }
        else if (!char.IsControl(k.KeyChar) && (!ctrl || alt)) Insert(k.KeyChar.ToString());
        else return Got.More;
        if (!moved) pick = 0;
        return Got.More;
    }
    static bool Pair(StringBuilder s, int low) => low > 0 && low < s.Length && char.IsLowSurrogate(s[low]) && char.IsHighSurrogate(s[low - 1]);
    List<Order> Hints(string text) => text.StartsWith('/') && !text.Contains(' ') && !text.Contains('\n') ? [.. orders.Where(c => c.Starts(text)).OrderBy(c => c.Is(text) ? 0 : 1)] : [];

    // 줄바꿈을 직접 해서 한글이 섞여도 커서 자리가 맞는다
    (List<string> Rows, int Row, int Col) Lay(string text, int at, int from = 0, int to = 0)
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
            bool lit = i >= from && i < to;
            if (text[i] == '\n') Next();
            else
            {
                // 고른 글자는 뒤집어 보인다. 두 칸짜리 문자(서로게이트)는 앞뒤를 함께 감싼다
                if (lit && !char.IsLowSurrogate(text[i])) s.Append("\x1b[7m");
                s.Append(text[i]);
                if (lit && !char.IsHighSurrogate(text[i])) s.Append("\x1b[27m");
                c += w;
            }
        }
        rows.Add(s.ToString());
        return (rows, ar, ac);
        void Next() { rows.Add(s.ToString()); s.Clear().Append("  "); c = 2; }
    }
    public void Draw()
    {
        Stale = false;
        string text = this.text.ToString();
        var (rows, r, c) = Lay(text, at, Chosen.From, Chosen.To);
        if (text == "") rows[0] += Screen.Dim(Example);
        var hit = Hints(text);
        int room = Math.Clamp(Console.WindowHeight - rows.Count - 5, 1, 10), top = Math.Clamp(pick - room / 2, 0, Math.Max(hit.Count - room, 0));
        var foot = voice != null ? [Screen.Fit(Meter(), Screen.Wide)]
            : note != "" ? [Screen.Fit("  " + Screen.Red(note), Screen.Wide)]
            : leaving ? ["  " + Screen.Dim("한 번 더 누르면 끝나요")]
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
        note = "";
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
