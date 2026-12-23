using System.Globalization;
using System.Text;

namespace MikaEngine.Cli;

/// AI가 글로 적은 설계도를 소리로 만든다. 소리를 직접 만들어 주는 AI가 아니어도 되고, 따로 돈이 들지 않는다.
///   효과음: 한 줄이 한 겹.   square from=300 to=900 at=0 len=0.2 vol=80 attack=0.005 decay=6
///   음악:   한 줄이 한 악기. triangle vol=50 | C4:1 E4:0.5 -:0.5 C4+E4+G4:2
static class Synth
{
    const int Rate = 44100;
    public const double MostSound = 6, MostMusic = 120;
    static readonly string[] waves = ["sine", "triangle", "square", "pulse", "saw", "noise", "pluck", "bell", "organ"];
    public const string SoundHelp = """
        한 줄이 한 겹이고 겹은 함께 울린다. 모양: 파형 이름=값 이름=값 ...
        파형: sine triangle square pulse saw noise pluck bell organ
        from=시작 높이(Hz) to=끝 높이(Hz, 없으면 그대로) at=시작 시각(초) len=길이(초) vol=크기(0~100)
        attack=커지는 시간(초) decay=사라지는 빠르기(0은 일정하게, 5 보통, 15 아주 짧게) vib=떨림 폭(Hz) rate=떨림 빠르기(Hz)
        low=이 높이(Hz)보다 높은 소리를 깎기 lowto=깎는 높이가 끝에서 이 값이 되기 steps=높이를 계단처럼 나눌 수
        noise의 from/to는 잡음의 거칠기다(200은 우르릉, 8000은 쉭).
        예) 폭발: noise from=6000 to=200 len=0.9 vol=100 decay=5 low=4000 lowto=200 + 다음 줄 sine from=140 to=35 len=0.6 vol=90 decay=6
        """;
    public const string MusicHelp = """
        한 줄이 한 악기다. 모양: 악기 이름=값 ... | 음 음 음
        악기: sine triangle square pulse saw pluck bell organ drums.   vol=크기(0~100) decay=사라지는 빠르기(0~15) low=이 높이(Hz)보다 높은 소리를 깎기
        음: 이름과 옥타브:박자. C4:1 F#3:0.5 Bb4:2.  쉼표는 -:1.  화음은 C4+E4+G4:2.  마디 구분용 | 는 써도 된다.
        drums의 음: k 큰북, s 작은북, h 닫힌 하이햇, o 열린 하이햇, t 톰.  k+h:0.5 처럼 겹칠 수 있다.
        곡의 길이는 가장 긴 줄이고, 짧은 줄은 그 길이까지 되풀이한다. 끝과 처음이 이어지게 만든다.
        예) square vol=35 decay=3 | C5:0.5 E5:0.5 G5:1 A5:0.5 G5:0.5 E5:1
            triangle vol=60 | C3:1 G3:1 A2:1 G2:1
            drums vol=45 | k:0.5 h:0.5 s:0.5 h:0.5
        """;

    /// 한 음. 시각과 길이는 초
    sealed record Tone(string Wave, double From, double To, double At, double Length, double Volume, double Attack, double Decay, double Vibrato, double VibratoRate, double Low, double LowTo, int Steps, double Release);

    // ---- 설계도 읽기 ----
    static Dictionary<string, double> Values(IEnumerable<string> words, string line, params string[] known)
    {
        var all = new Dictionary<string, double>();
        foreach (string w in words)
        {
            string[] p = w.Split('=');
            if (p.Length != 2 || !known.Contains(p[0])) throw new ToolError($"'{w}'을(를) 모르겠어요. 쓸 수 있는 이름: {string.Join(" ", known)}\n{line}");
            if (!double.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out double n) || !double.IsFinite(n)) throw new ToolError($"{p[0]}에는 숫자가 필요해요: {line}");
            all[p[0]] = n;
        }
        return all;
    }
    static List<string> Lines(string text)
    {
        var lines = text.Replace("\r", "").Split('\n').Select(l => l.Trim()).Where(l => l != "" && !l.StartsWith("//")).ToList();
        if (lines.Count == 0) throw new ToolError("설계도가 비어 있어요");
        if (lines.Count > 16) throw new ToolError("16줄까지만 쓸 수 있어요");
        return lines;
    }
    static string Wave(string name, string line, params string[] more) =>
        waves.Contains(name) || more.Contains(name) ? name : throw new ToolError($"'{name}' 파형은 없어요. {string.Join(" ", waves.Concat(more))} 가운데에서 고르세요: {line}");
    static double In(double v, double low, double high) => Math.Clamp(v, low, high);

    public static short[] Sound(string recipe)
    {
        var tones = new List<Tone>();
        foreach (string line in Lines(recipe))
        {
            string[] w = line.Split([' ', '\t', ','], StringSplitOptions.RemoveEmptyEntries);
            string wave = Wave(w[0].ToLowerInvariant(), line);
            var v = Values(w.Skip(1), line, "from", "to", "at", "len", "vol", "attack", "decay", "vib", "rate", "low", "lowto", "steps");
            double Of(string name, double or) => v.GetValueOrDefault(name, or);
            double from = In(Of("from", 440), 10, 16000), length = In(Of("len", 0.2), 0.01, MostSound), at = In(Of("at", 0), 0, MostSound), low = In(Of("low", 0), 0, 20000);
            if (at + length > MostSound) throw new ToolError($"효과음은 {MostSound}초까지예요: {line}");
            tones.Add(new(wave, from, In(Of("to", from), 10, 16000), at, length, In(Of("vol", 80), 0, 100) / 100, In(Of("attack", 0.003), 0.001, length), In(Of("decay", 5), 0, 40),
                In(Of("vib", 0), 0, 2000), In(Of("rate", 8), 0, 200), low, In(Of("lowto", low), 0, 20000), (int)In(Of("steps", 0), 0, 64), Math.Min(0.01, length / 4)));
        }
        double[] mix = new double[(int)(tones.Max(t => t.At + t.Length) * Rate) + 1];
        int seed = 1;
        foreach (var t in tones) Play(t, mix, false, seed++);
        return Finish(mix, 0.85);
    }

    public static short[] Music(string score, double bpm)
    {
        if (bpm is < 30 or > 300) throw new ToolError("bpm은 30~300이에요");
        double beat = 60 / bpm;
        var tracks = new List<(string Wave, Dictionary<string, double> Values, List<(string[] Names, double Beats)> Notes)>();
        foreach (string line in Lines(score))
        {
            int cut = line.IndexOf('|');
            if (cut < 0) throw new ToolError("악기와 음 사이에 | 가 필요해요: " + line);
            string[] w = line[..cut].Split([' ', '\t', ','], StringSplitOptions.RemoveEmptyEntries);
            if (w.Length == 0) throw new ToolError("악기 이름이 없어요: " + line);
            string wave = Wave(w[0].ToLowerInvariant(), line, "drums");
            var notes = new List<(string[], double)>();
            foreach (string n in line[(cut + 1)..].Split([' ', '\t', '|', ','], StringSplitOptions.RemoveEmptyEntries))
            {
                string[] p = n.Split(':');
                double beats = 1;
                if (p.Length > 2 || p.Length == 2 && !double.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out beats) || !(beats is >= 0.05 and <= 64)) throw new ToolError($"'{n}'의 박자를 모르겠어요. C4:0.5 처럼 쓰세요");
                string[] names = p[0] is "-" or "" ? [] : p[0].Split('+');
                if (names.Length > 8) throw new ToolError($"화음은 여덟 음까지예요: {n}");
                foreach (string name in names) if (wave == "drums" ? name is not ("k" or "s" or "h" or "o" or "t") : Pitch(name) == 0) throw new ToolError($"'{name}' 음을 모르겠어요. {(wave == "drums" ? "k s h o t 가운데 하나여야 해요" : "C4, F#3, Bb4 처럼 쓰세요")}");
                notes.Add((names, beats));
            }
            if (notes.Count == 0) throw new ToolError("음이 없는 줄이에요: " + line);
            tracks.Add((wave, Values(w.Skip(1), line, "vol", "decay", "low", "attack"), notes));
        }
        double total = tracks.Max(t => t.Notes.Sum(n => n.Beats));
        if (total * beat > MostMusic) throw new ToolError($"음악은 {MostMusic}초까지예요. 지금은 {total * beat:0}초예요");
        double[] mix = new double[Math.Max((int)Math.Round(total * beat * Rate), 1)];
        int seed = 1;
        foreach (var (wave, v, notes) in tracks)
        {
            double volume = In(v.GetValueOrDefault("vol", 50), 0, 100) / 100, low = In(v.GetValueOrDefault("low", 0), 0, 20000);
            double at = 0;
            for (int i = 0; at < total - 1e-6; i = (i + 1) % notes.Count)
            {
                var (names, beats) = notes[i];
                double length = Math.Min(beats, total - at) * beat;
                foreach (string name in names)
                {
                    var tones = wave == "drums" ? Drum(name, volume) : [new(wave, Pitch(name), Pitch(name), 0, length, volume / Math.Sqrt(names.Length), In(v.GetValueOrDefault("attack", 0.005), 0.001, length), In(v.GetValueOrDefault("decay", 1.5), 0, 40), 0, 0, low, low, 0, 0.04)];
                    foreach (var t in tones) Play(t with { At = at * beat }, mix, true, seed++);
                }
                at += beats;
            }
        }
        // 재생기는 처음으로 돌아갈 때 0.1초쯤 쉰다. 짧은 곡은 이어 붙여 두어 그 틈이 자주 나지 않게 한다
        short[] once = Finish(mix, 0.7);
        return [.. Enumerable.Repeat(once, (int)Math.Ceiling(45 / Seconds(once))).SelectMany(s => s)];
    }
    static Tone[] Drum(string name, double v) => name switch
    {
        "k" => [new("sine", 150, 42, 0, 0.28, v * 1.3, 0.001, 5, 0, 0, 0, 0, 0, 0.02)],
        "s" => [new("noise", 9000, 5000, 0, 0.17, v * 0.8, 0.001, 6, 0, 0, 7000, 3000, 0, 0.01), new("triangle", 210, 150, 0, 0.1, v * 0.7, 0.001, 6, 0, 0, 0, 0, 0, 0.01)],
        "h" => [new("noise", 16000, 16000, 0, 0.05, v * 0.35, 0.001, 7, 0, 0, 0, 0, 0, 0.005)],
        "o" => [new("noise", 16000, 16000, 0, 0.26, v * 0.35, 0.001, 4, 0, 0, 0, 0, 0, 0.02)],
        _ => [new("sine", 190, 90, 0, 0.3, v, 0.001, 5, 0, 0, 0, 0, 0, 0.02)],
    };
    /// 음 이름의 높이(Hz). 모르면 0
    static double Pitch(string name)
    {
        if (name.Length < 2) return 0;
        int step = "C D EF G A B".IndexOf(char.ToUpperInvariant(name[0]));
        if (step < 0 || name[0] == ' ') return 0;
        int i = 1;
        if (name[i] == '#') { step++; i++; } else if (name[i] == 'b') { step--; i++; }
        return int.TryParse(name[i..], NumberStyles.None, CultureInfo.InvariantCulture, out int octave) && octave <= 8 ? 440 * Math.Pow(2, (step - 9) / 12.0 + octave - 4) : 0;
    }

    // ---- 소리 내기 ----
    /// around면 끝을 넘은 울림이 처음으로 돌아온다. 되풀이할 때 이음매가 나지 않는다
    static void Play(Tone t, double[] mix, bool around, int seed)
    {
        int start = (int)(t.At * Rate), count = (int)((t.Length + (around ? t.Release : 0)) * Rate);
        var random = new Random(seed);
        double phase = 0, rough = 0, hold = 1, filtered = 0, body = t.Length * Rate;
        double[]? string_ = null;
        if (t.Wave == "pluck")
        {
            string_ = new double[Math.Max((int)(Rate / t.From), 2)];
            for (int i = 0; i < string_.Length; i++) string_[i] = random.NextDouble() * 2 - 1;
        }
        for (int i = 0; i < count; i++)
        {
            double k = Math.Min(i / body, 1), seconds = (double)i / Rate;
            double along = t.Steps > 0 ? Math.Min(Math.Floor(k * t.Steps) / Math.Max(t.Steps - 1, 1), 1) : k;
            double hz = Math.Max(t.From * Math.Pow(t.To / t.From, along) + Math.Sin(seconds * t.VibratoRate * Math.Tau) * t.Vibrato, 1);
            double step = hz / Rate, s;
            phase += step;
            double p = phase % 1;
            if (t.Wave == "noise")
            {
                hold += Math.Min(step * 2, 1);
                if (hold >= 1) { hold -= 1; rough = random.NextDouble() * 2 - 1; }
                s = rough;
            }
            else if (string_ != null)
            {
                int n = i % string_.Length;
                s = string_[n];
                string_[n] = (s + string_[(n + 1) % string_.Length]) * 0.4985;
            }
            else s = t.Wave switch
            {
                "sine" => Math.Sin(p * Math.Tau),
                "triangle" => 1 - 4 * Math.Abs(p - 0.5),
                "square" => (Square(p, 0.5, step)) * 0.6,
                "pulse" => (Square(p, 0.25, step)) * 0.6,
                "saw" => (2 * p - 1 - Smooth(p, step)) * 0.6,
                "bell" => Math.Sin(p * Math.Tau + Math.Sin(phase * 3.5 * Math.Tau) * 2.5 * Math.Exp(-seconds * 5)) * 0.8,
                _ => (Math.Sin(p * Math.Tau) + Math.Sin(p * 2 * Math.Tau) * 0.5 + Math.Sin(p * 3 * Math.Tau) * 0.3) * 0.55,
            };
            double low = t.Low <= 0 ? 0 : t.Low * Math.Pow(Math.Max(t.LowTo, 20) / t.Low, k);
            if (low > 0) { filtered += (s - filtered) * (1 - Math.Exp(-Math.Tau * low / Rate)); s = filtered; }
            double loud = Math.Min(seconds / t.Attack, 1) * Math.Exp(-t.Decay * k) * Math.Min((count - i) / (t.Release * Rate), 1);
            int at = start + i;
            if (at >= mix.Length) { if (!around) break; at %= mix.Length; }
            mix[at] += s * loud * t.Volume;
        }
    }
    static double Square(double p, double wide, double step) => (p < wide ? 1 : -1) + Smooth(p, step) - Smooth((p + 1 - wide) % 1, step);
    /// 파형이 꺾이는 곳을 다듬어 높은 음의 찢어지는 소리를 막는다
    static double Smooth(double p, double step)
    {
        if (p < step) { p /= step; return p + p - p * p - 1; }
        if (p > 1 - step) { p = (p - 1) / step; return p * p + p + p + 1; }
        return 0;
    }
    static short[] Finish(double[] mix, double loud)
    {
        double most = mix.Max(Math.Abs);
        if (most < 1e-4) throw new ToolError("아무 소리도 나지 않는 설계도예요. vol과 len을 확인하세요");
        return [.. mix.Select(s => (short)(s / most * loud * short.MaxValue))];
    }
    public static void Save(string path, short[] samples)
    {
        using var w = new BinaryWriter(File.Create(path));
        int size = samples.Length * 2;
        w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + size); w.Write(Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16);
        w.Write((short)1); w.Write((short)1); w.Write(Rate); w.Write(Rate * 2); w.Write((short)2); w.Write((short)16);
        w.Write(Encoding.ASCII.GetBytes("data")); w.Write(size);
        foreach (short s in samples) w.Write(s);
    }
    public static double Seconds(short[] samples) => (double)samples.Length / Rate;
    /// 크기를 막대로 그린다. 귀로 못 듣는 AI와 사람이 모양을 볼 수 있다
    public static string Shape(short[] samples, int wide)
    {
        const string bars = " ▁▂▃▄▅▆▇█";
        var s = new StringBuilder();
        for (int i = 0; i < wide; i++)
        {
            int from = (int)((long)samples.Length * i / wide), to = Math.Max((int)((long)samples.Length * (i + 1) / wide), from + 1);
            int most = 0;
            for (int n = from; n < to && n < samples.Length; n++) most = Math.Max(most, Math.Abs((int)samples[n]));
            s.Append(bars[(int)Math.Ceiling(most / (double)(short.MaxValue + 1) * 8)]);
        }
        return s.ToString();
    }
}
