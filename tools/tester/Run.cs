using System.Diagnostics;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MikaEngine.Tester;

enum State { Waiting, Running, Passed, Failed, Stopped }

/// 시험 하나를 한 번 돌린 기록
sealed class Run(Case test, int round)
{
    public Case Test => test;
    public string Title => round > 1 ? $"{test.Name} {round}" : test.Name;
    public string FileName => round > 1 ? $"{test.Id}-{round}" : test.Id;
    public volatile State State = State.Waiting;
    public readonly Stopwatch Clock = new();
    /// 확인할 것의 수. 화면 시험만 안다
    public readonly int Steps = test.Script == null ? 0 : test.Then.Prepend(test.Script).SelectMany(File.ReadLines).Count(l => l.StartsWith("expect "));
    public volatile int Done;
    public bool Late, Retried;              // 시간을 넘겨서 끝냈다. 이미 한 번 더 돌렸다
    public string? Picture;

    readonly List<string> log = [];
    readonly Lock gate = new();
    byte[] pixels = [];
    int width, height;
    int stamp;

    public void Add(string line)
    {
        lock (gate) if (log.Count < 5000) log.Add(line);
        if (line.StartsWith("확인:") || line.StartsWith("실패:")) Done++;
    }
    /// 처음부터 다시 돌리기 전에 지난 기록을 비운다
    public void Again()
    {
        lock (gate) { log.Clear(); (width, height, stamp) = (0, 0, 0); }
        (Done, Late, Retried, Picture) = (0, false, true, null);
        State = State.Waiting;
        Clock.Reset();
    }
    public string[] Log { get { lock (gate) return [.. log]; } }
    public int Stamp { get { lock (gate) return stamp; } }

    /// 편집기가 새 그림을 내놓았으면 가져온다 (src/editor/view.mika)
    public void Pull(string folder)
    {
        try
        {
            string note = Path.Combine(folder, @".mika\view.txt");
            if (!File.Exists(note)) return;
            using var small = new StreamReader(Open(note));
            var parts = small.ReadToEnd().Split(' ');
            if (parts.Length < 3 || !int.TryParse(parts[0], out int w) || !int.TryParse(parts[1], out int h) || !int.TryParse(parts[2], out int now) || now == stamp) return;
            var got = new byte[w * h * 4];
            using (var raw = Open(Path.Combine(folder, @".mika\view.raw"))) raw.ReadExactly(got);
            // OpenGL은 아래 줄부터 준다
            var fresh = new byte[got.Length];
            for (int y = 0; y < h; y++) Buffer.BlockCopy(got, (h - 1 - y) * w * 4, fresh, y * w * 4, w * 4);
            lock (gate) (pixels, width, height, stamp) = (fresh, w, h, now);
        }
        catch (IOException) { }     // 쓰는 중이면 다음 번에 다시 본다
    }
    static FileStream Open(string path) => new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);

    /// 지금 화면. shrink가 3이면 가로세로 1/3로 줄인다
    public BitmapSource? Image(int shrink)
    {
        lock (gate)
        {
            if (width == 0) return null;
            int w = width / shrink, h = height / shrink;
            byte[] small = pixels;
            if (shrink > 1)
            {
                small = new byte[w * h * 4];
                int area = shrink * shrink;
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                        for (int c = 0; c < 3; c++)
                        {
                            int sum = 0;
                            for (int j = 0; j < shrink; j++)
                                for (int i = 0; i < shrink; i++) sum += pixels[((y * shrink + j) * width + x * shrink + i) * 4 + c];
                            small[(y * w + x) * 4 + c] = (byte)(sum / area);
                        }
            }
            var image = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgr32, null, small, w * 4);
            image.Freeze();
            return image;
        }
    }
    public void Save(string path)
    {
        if (Image(1) is not { } image) return;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(image));
        using var file = File.Create(path);
        png.Save(file);
        Picture = path;
    }
}
