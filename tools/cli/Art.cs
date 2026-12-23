using System.Runtime.InteropServices;
using System.Text;

namespace MikaEngine.Cli;

/// 이미지를 글자 그림으로 바꾼다. 아이콘은 src\assets\cli.png 를 켤 때마다 바꿔 그리므로 파일만 갈아 끼우면 된다.
///   mikaengine --art 그림 [--size 칸수] [--style ascii|braille|block]
sealed class Art
{
    public readonly record struct Rgb(int R, int G, int B)
    {
        public Rgb To(Rgb o, double t) => new((int)(R + (o.R - R) * t), (int)(G + (o.G - G) * t), (int)(B + (o.B - B) * t));
    }
    /// 그림의 왼쪽과 오른쪽 대표색
    public Rgb Left { get; }
    public Rgb Right { get; }
    readonly int width, height;
    readonly double[] ink;      // 0 배경 ~ 1 그림
    readonly byte[] pixels;     // BGRA

    /// whole이면 배경을 빼지 않고 그림 전체를 쓴다. 게임 화면처럼 배경도 그림인 것
    public Art(string path, bool whole = false)
    {
        (byte[] all, int w, int h) = Load(path);
        // 네 귀퉁이가 불투명하고 색이 비슷하면 그 색을 배경으로 본다. 투명한 그림은 투명도를 쓴다
        int[] corners = [0, (w - 1) * 4, (h - 1) * w * 4, (h * w - 1) * 4];
        bool solid = corners.All(c => all[c + 3] > 200 && Far(all, c, all[0], all[1], all[2]) < 40);
        var cover = new double[w * h];
        for (int i = 0; i < cover.Length; i++) cover[i] = whole ? 1 : all[i * 4 + 3] / 255.0 * (solid ? Math.Min(Far(all, i * 4, all[0], all[1], all[2]) / 120.0, 1) : 1);
        // 둘레의 빈 곳은 잘라 낸다
        int x0 = w, x1 = -1, y0 = h, y1 = -1;
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) if (cover[y * w + x] > 0.3) { x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y); }
        if (x1 < 0) (x0, y0, x1, y1) = (0, 0, w - 1, h - 1);
        (width, height) = (x1 - x0 + 1, y1 - y0 + 1);
        (ink, pixels) = (new double[width * height], new byte[width * height * 4]);
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                int from = (y + y0) * w + x + x0, to = y * width + x;
                ink[to] = cover[from];
                Buffer.BlockCopy(all, from * 4, pixels, to * 4, 4);
            }
        (Left, Right) = (Mean(0, 0, width * 0.2, height).Color, Mean(width * 0.8, 0, width, height).Color);
    }
    static double Far(byte[] p, int i, int b, int g, int r) => Math.Sqrt((p[i] - b) * (p[i] - b) + (p[i + 1] - g) * (p[i + 1] - g) + (p[i + 2] - r) * (p[i + 2] - r));

    (double Ink, Rgb Color) Mean(double x0, double y0, double x1, double y1)
    {
        double sum = 0, r = 0, g = 0, b = 0;
        int n = 0, right = Math.Min((int)Math.Ceiling(x1), width), low = Math.Min((int)Math.Ceiling(y1), height);
        for (int y = (int)y0; y < low; y++)
            for (int x = (int)x0; x < right; x++)
            {
                int i = y * width + x;
                double k = ink[i];
                sum += k; r += pixels[i * 4 + 2] * k; g += pixels[i * 4 + 1] * k; b += pixels[i * 4] * k;
                n++;
            }
        return n == 0 || sum == 0 ? (0, default) : (sum / n, new((int)(r / sum), (int)(g / sum), (int)(b / sum)));
    }

    // 글자마다 칸의 여섯 곳(위, 가운데, 아래의 왼쪽과 오른쪽)이 얼마나 차 보이는지
    static readonly (char Char, double[] Ink)[] glyphs =
    [
        (' ', [0, 0, 0, 0, 0, 0]), ('.', [0, 0, 0, 0, .3, .3]), ('\'', [.35, .35, 0, 0, 0, 0]), ('-', [0, 0, .5, .5, 0, 0]), ('_', [0, 0, 0, 0, .55, .55]), ('"', [.7, .7, 0, 0, 0, 0]),
        ('/', [0, .8, .4, .4, .8, 0]), ('\\', [.8, 0, .4, .4, 0, .8]), ('(', [.2, .7, .8, 0, .2, .7]), (')', [.7, .2, 0, .8, .7, .2]), (',', [0, 0, 0, 0, .7, .2]), ('`', [.7, .2, 0, 0, 0, 0]),
        ('o', [0, 0, .8, .8, .8, .8]), ('a', [0, 0, .7, 1, .9, 1]), ('Y', [1, 1, .6, .6, .3, .3]), ('P', [1, 1, 1, .8, 1, 0]), ('F', [1, .9, 1, .3, 1, 0]), ('7', [.9, 1, 0, 1, .4, .3]),
        ('L', [1, 0, 1, 0, 1, .9]), ('J', [0, 1, 0, 1, .9, 1]), ('d', [0, 1, 1, 1, 1, 1]), ('b', [1, 0, 1, 1, 1, 1]), ('q', [1, 1, 1, 1, 0, 1]), ('9', [1, 1, .9, 1, .2, 1]),
        ('[', [1, .3, 1, 0, 1, .3]), (']', [.3, 1, 0, 1, .3, 1]), ('8', [.9, .9, .9, .9, .9, .9]), ('@', [1, 1, 1, 1, 1, 1]),
    ];
    /// 가로 칸 수에 맞춘 그림. 글자는 세로가 가로의 두 배라고 본다
    public List<string> Draw(int columns, string style)
    {
        int rows = Math.Max(1, (int)Math.Round(columns * (double)height / width / 2));
        double w = (double)width / columns, h = (double)height / rows;
        var lines = new List<string>();
        for (int y = 0; y < rows; y++)
        {
            var s = new StringBuilder();
            for (int x = 0; x < columns; x++)
            {
                if (style == "photo")
                {
                    // 한 칸에 위아래 두 점을 색으로 찍는다
                    var (a, b) = (Mean(x * w, y * h, (x + 1) * w, (y + 0.5) * h).Color, Mean(x * w, (y + 0.5) * h, (x + 1) * w, (y + 1) * h).Color);
                    s.Append(Screen.Paint($"38;2;{a.R};{a.G};{a.B};48;2;{b.R};{b.G};{b.B}", "▀"));
                    continue;
                }
                double Part(int i, int j, int across, int down) => Mean((x + (double)i / across) * w, (y + (double)j / down) * h, (x + (i + 1.0) / across) * w, (y + (j + 1.0) / down) * h).Ink;
                var (_, color) = Mean(x * w, y * h, (x + 1) * w, (y + 1) * h);
                char c;
                if (style == "braille")
                {
                    int[] dots = [0x01, 0x08, 0x02, 0x10, 0x04, 0x20, 0x40, 0x80];
                    int bits = 0;
                    for (int k = 0; k < 8; k++) if (Part(k % 2, k / 2, 2, 4) > 0.5) bits |= dots[k];
                    c = bits == 0 ? ' ' : (char)(0x2800 + bits);
                }
                else if (style == "block")
                {
                    int bits = 0;
                    for (int k = 0; k < 4; k++) if (Part(k % 2, k / 2, 2, 2) > 0.5) bits |= 1 << k;
                    c = " ▘▝▀▖▌▞▛▗▚▐▜▄▙▟█"[bits];
                }
                else
                {
                    var part = new double[6];
                    for (int k = 0; k < 6; k++) part[k] = Part(k % 2, k / 2, 2, 3);
                    c = glyphs.MinBy(g => g.Ink.Zip(part, (a, b) => (a - b) * (a - b)).Sum()).Char;
                }
                s.Append(c == ' ' ? " " : Screen.Paint(color, c.ToString()));
            }
            lines.Add(s.ToString());
        }
        return lines;
    }

    // ---- 그림 파일 읽기. 윈도우에 있는 GDI+가 PNG, JPG, BMP, GIF를 읽는다 ----
    /// name은 문제를 알릴 때 쓰는 이름
    public static (byte[], int, int) Load(string path, string name = "")
    {
        if (name == "") name = path;
        var start = new Startup { Version = 1 };
        if (GdiplusStartup(out var token, ref start, 0) != 0) throw new InvalidOperationException("그림을 읽을 수 없어요");
        IntPtr image = 0;
        try
        {
            if (GdipCreateBitmapFromFile(Path.GetFullPath(path), out image) != 0) throw new InvalidOperationException("그림을 읽을 수 없어요: " + name);
            GdipGetImageWidth(image, out int w);
            GdipGetImageHeight(image, out int h);
            if ((long)w * h is 0 or > 64_000_000) throw new InvalidOperationException("그림이 너무 커요: " + name);
            var area = new Area { W = w, H = h };
            if (GdipBitmapLockBits(image, ref area, 1, 0x26200A, out var data) != 0) throw new InvalidOperationException("그림을 읽을 수 없어요: " + name);
            var all = new byte[w * h * 4];
            for (int y = 0; y < h; y++) Marshal.Copy(data.Scan + y * data.Stride, all, y * w * 4, w * 4);
            GdipBitmapUnlockBits(image, ref data);
            return (all, w, h);
        }
        finally
        {
            if (image != 0) GdipDisposeImage(image);
            GdiplusShutdown(token);
        }
    }
    /// BGRA 점들을 PNG로 저장한다
    public static unsafe void Save(string path, byte[] all, int w, int h)
    {
        var start = new Startup { Version = 1 };
        if (GdiplusStartup(out var token, ref start, 0) != 0) throw new InvalidOperationException("그림을 저장할 수 없어요");
        IntPtr image = 0;
        try
        {
            var png = new Guid("557CF406-1A04-11D3-9A73-0000F81EF32E");
            fixed (byte* p = all)
                if (GdipCreateBitmapFromScan0(w, h, w * 4, 0x26200A, (IntPtr)p, out image) != 0 || GdipSaveImageToFile(image, Path.GetFullPath(path), ref png, 0) != 0) throw new InvalidOperationException("그림을 저장할 수 없어요: " + path);
        }
        finally
        {
            if (image != 0) GdipDisposeImage(image);
            GdiplusShutdown(token);
        }
    }
    /// 긴 쪽을 most에 맞춰 줄인다. 키우지는 않는다. trim이면 둘레의 투명한 곳을 먼저 잘라 낸다
    public static (byte[], int, int) Shrink(byte[] all, int w, int h, int most, bool trim)
    {
        int x0 = 0, y0 = 0, x1 = w - 1, y1 = h - 1;
        if (trim)
        {
            // 만든 그림의 투명한 곳에는 거의 안 보이는 얼룩이 남기도 한다
            all = [.. all];
            (x0, y0, x1, y1) = (w, h, -1, -1);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = (y * w + x) * 4 + 3;
                    if (all[i] < 26) { all[i] = 0; continue; }
                    (x0, x1, y0, y1) = (Math.Min(x0, x), Math.Max(x1, x), Math.Min(y0, y), Math.Max(y1, y));
                }
            if (x1 < 0) throw new InvalidOperationException("그림에 보이는 것이 없어요");
        }
        int cw = x1 - x0 + 1, ch = y1 - y0 + 1;
        double k = Math.Max(1, (double)Math.Max(cw, ch) / most);
        int nw = Math.Max(1, (int)Math.Round(cw / k)), nh = Math.Max(1, (int)Math.Round(ch / k));
        var to = new byte[nw * nh * 4];
        for (int y = 0; y < nh; y++)
            for (int x = 0; x < nw; x++)
            {
                // 한 점에 들어갈 원래 점들의 평균. 투명한 점의 색은 섞지 않는다
                int l = x0 + (int)((long)x * cw / nw), r = Math.Max(l + 1, x0 + (int)((long)(x + 1) * cw / nw)), t = y0 + (int)((long)y * ch / nh), b = Math.Max(t + 1, y0 + (int)((long)(y + 1) * ch / nh));
                long sa = 0, s0 = 0, s1 = 0, s2 = 0;
                for (int v = t; v < b; v++)
                    for (int u = l; u < r; u++)
                    {
                        int i = (v * w + u) * 4, a = all[i + 3];
                        sa += a; s0 += all[i] * a; s1 += all[i + 1] * a; s2 += all[i + 2] * a;
                    }
                int o = (y * nw + x) * 4;
                if (sa == 0) continue;
                (to[o], to[o + 1], to[o + 2], to[o + 3]) = ((byte)(s0 / sa), (byte)(s1 / sa), (byte)(s2 / sa), (byte)(sa / ((long)(r - l) * (b - t))));
            }
        return (to, nw, nh);
    }
    struct Startup { public int Version; public IntPtr Callback; public int NoThread, NoCodecs; }
    struct Area { public int X, Y, W, H; }
    struct Data { public int W, H, Stride, Format; public IntPtr Scan, Reserved; }
    [DllImport("gdiplus")] static extern int GdiplusStartup(out IntPtr token, ref Startup input, IntPtr output);
    [DllImport("gdiplus")] static extern void GdiplusShutdown(IntPtr token);
    [DllImport("gdiplus", CharSet = CharSet.Unicode)] static extern int GdipCreateBitmapFromFile(string file, out IntPtr bitmap);
    [DllImport("gdiplus")] static extern int GdipGetImageWidth(IntPtr image, out int w);
    [DllImport("gdiplus")] static extern int GdipGetImageHeight(IntPtr image, out int h);
    [DllImport("gdiplus")] static extern int GdipBitmapLockBits(IntPtr bitmap, ref Area area, int flags, int format, out Data data);
    [DllImport("gdiplus")] static extern int GdipBitmapUnlockBits(IntPtr bitmap, ref Data data);
    [DllImport("gdiplus")] static extern int GdipCreateBitmapFromScan0(int w, int h, int stride, int format, IntPtr scan, out IntPtr bitmap);
    [DllImport("gdiplus", CharSet = CharSet.Unicode)] static extern int GdipSaveImageToFile(IntPtr image, string file, ref Guid kind, IntPtr parameters);
    [DllImport("gdiplus")] static extern int GdipDisposeImage(IntPtr image);
}
