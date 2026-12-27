using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace MikaEngine.Tester;

/// 모든 시험의 화면을 한 창에 바둑판으로 보여 준다
sealed class MainWindow : Window
{
    static Brush Ink(string hex) { var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)); b.Freeze(); return b; }
    static readonly Brush bg = Ink("#0d0f14"), panel = Ink("#13161d"), soft = Ink("#222734"), line = Ink("#262b36"), ink = Ink("#e6e9ef"), dim = Ink("#8b93a3"),
        go = Ink("#22b07d"), main = Ink("#2563ff"), red = Ink("#e0525e"), dark = Ink("#080a0e");

    readonly string root;
    readonly Runner runner;
    readonly List<Tile> tiles = [];
    readonly UniformGrid grid = new();
    readonly TextBlock summary = Text("", 13, dim), load = Text("", 13, dim);
    readonly Button start, again, halt;
    readonly TextBlock jobsText = Text("", 13, ink), repeatText = Text("", 13, ink);
    readonly Border side = new() { Background = panel, BorderBrush = line, BorderThickness = new(1, 0, 0, 0), Width = 560, Visibility = Visibility.Collapsed };
    readonly TextBlock sideTitle = Text("", 15, ink);
    readonly Image sideImage = new() { Stretch = Stretch.Uniform, MaxHeight = 360 };
    readonly TextBox sideLog = new() { Background = dark, Foreground = ink, BorderThickness = new(0), IsReadOnly = true, FontFamily = new("Cascadia Mono, Consolas, Malgun Gothic"), FontSize = 12, Padding = new(10), VerticalScrollBarVisibility = ScrollBarVisibility.Auto, TextWrapping = TextWrapping.Wrap };
    readonly Stopwatch clock = new();
    CancellationTokenSource? stop;
    Tile? picked;
    int repeat = 1;

    public MainWindow(string root)
    {
        this.root = root;
        runner = new Runner(root);
        Title = "Mika Engine Test";
        (Width, Height, MinWidth, MinHeight) = (1440, 900, 900, 560);
        (Background, Foreground, FontFamily) = (bg, ink, new("Malgun Gothic, Segoe UI"));
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        UseLayoutRounding = true;

        start = Push("전체 실행", go, () => _ = Begin(Fresh(Case.All(root))));
        again = Push("실패만 다시", soft, () => _ = Begin(Fresh(tiles.Where(t => t.Run.State is State.Failed or State.Stopped).Select(t => t.Run.Test).Distinct().ToList(), 1)));
        halt = Push("정지", red, () => stop?.Cancel());
        var bar = new DockPanel { Margin = new(14, 10, 14, 10), LastChildFill = false };
        foreach (var e in new UIElement[] { start, again, halt, Stepper("동시에", jobsText, d => runner.Jobs = Math.Clamp(runner.Jobs + d * 4, 4, 128)), Stepper("반복", repeatText, d => { repeat = Math.Clamp(repeat + d, 1, 8); if (stop == null) Show(Fresh(Case.All(root))); }), summary })
        {
            if (e is TextBlock t) (t.Margin, t.VerticalAlignment) = (new(10, 0, 0, 0), VerticalAlignment.Center);
            bar.Children.Add(e);
        }
        DockPanel.SetDock(load, Dock.Right);
        load.VerticalAlignment = VerticalAlignment.Center;
        bar.Children.Add(load);

        var close = Push("닫기", soft, () => Pick(null));
        var head = new DockPanel { Margin = new(14, 10, 14, 10) };
        DockPanel.SetDock(close, Dock.Right);
        head.Children.Add(close);
        sideTitle.VerticalAlignment = VerticalAlignment.Center;
        head.Children.Add(sideTitle);
        var detail = new DockPanel();
        DockPanel.SetDock(head, Dock.Top);
        DockPanel.SetDock(sideImage, Dock.Top);
        foreach (var e in new UIElement[] { head, sideImage, sideLog }) detail.Children.Add(e);
        side.Child = detail;

        var top = new Border { Child = bar, BorderBrush = line, BorderThickness = new(0, 0, 0, 1) };
        var all = new DockPanel { Background = bg };
        DockPanel.SetDock(top, Dock.Top);
        DockPanel.SetDock(side, Dock.Right);
        grid.Margin = new(8);
        foreach (var e in new UIElement[] { top, side, grid }) all.Children.Add(e);
        Content = all;

        grid.SizeChanged += (_, _) => Fit();
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) Pick(null); };
        Closing += (_, _) => stop?.Cancel();
        // 화면은 1초에 한 번만 새로 그린다
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        timer.Tick += (_, _) => Draw();
        timer.Start();
        Show(Fresh(Case.All(root)));
    }

    List<Run> Fresh(List<Case> cases, int times = 0) => Case.Repeat(cases, times > 0 ? times : repeat);

    void Show(List<Run> runs)
    {
        Pick(null);
        tiles.Clear();
        grid.Children.Clear();
        foreach (var run in runs)
        {
            var tile = new Tile(run);
            tile.MouseLeftButtonDown += (_, _) => Pick(picked == tile ? null : tile);
            tiles.Add(tile);
            grid.Children.Add(tile);
        }
        Fit();
        Draw();
    }

    /// 화면 밖에서 돌리며 창의 모습을 저장한다. 고른 칸이 있는 모습도 -pick으로 하나 더
    public void Picture(string path, int times, int seconds)
    {
        (repeat, runner.Jobs) = (times, 128);
        (WindowStartupLocation, Left, Top, ShowActivated, ShowInTaskbar) = (WindowStartupLocation.Manual, -4000, 0, false, false);
        ContentRendered += async (_, _) =>
        {
            var all = Begin(Fresh(Case.All(root)));
            await Task.Delay(seconds * 1000);
            Snap(path);
            Pick(tiles.Find(t => t.Run.Test.Id == "value"));
            await Task.Delay(1500);
            Snap(Path.ChangeExtension(path, null) + "-pick.png");
            Pick(null);
            await all;
            await Task.Delay(1500);
            Snap(Path.ChangeExtension(path, null) + "-end.png");
            Console.WriteLine($"{summary.Text}   {string.Join(", ", tiles.Where(t => t.Run.State != State.Passed).Select(t => t.Run.Title))}");
            Application.Current.Shutdown(tiles.All(t => t.Run.State == State.Passed) ? 0 : 1);
        };
    }
    void Snap(string path)
    {
        var view = (FrameworkElement)Content;
        var image = new RenderTargetBitmap((int)view.ActualWidth, (int)view.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        image.Render(view);
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(image));
        using var file = File.Create(path);
        png.Save(file);
    }

    async Task Begin(List<Run> runs)
    {
        if (stop != null || runs.Count == 0) return;
        if (!File.Exists(Path.Combine(root, @"bin\engine_test.exe")) || !File.Exists(Path.Combine(root, @"bin\editor.exe")))
        {
            MessageBox.Show(this, "먼저 tools\\build.ps1 -Test 로 편집기를 만들어 주세요.", Title);
            return;
        }
        stop = new();
        Show(runs);
        clock.Restart();
        Draw();
        try { await Task.Run(() => runner.Go(runs, _ => { }, stop.Token)); }
        catch (Exception e) { MessageBox.Show(this, e.Message, Title); }
        clock.Stop();
        stop.Dispose();
        stop = null;
        Draw();
    }

    // 타일이 화면 비율에 가장 가깝게 들어가는 칸 수를 고른다
    void Fit()
    {
        if (tiles.Count == 0 || grid.ActualWidth < 1) return;
        double best = 0;
        for (int c = 1; c <= tiles.Count; c++)
        {
            int rows = (tiles.Count + c - 1) / c;
            double w = Math.Min(grid.ActualWidth / c, (grid.ActualHeight / rows - 40) * 1460 / 880);
            if (w > best) (best, grid.Columns, grid.Rows) = (w, c, rows);
        }
    }

    void Pick(Tile? tile)
    {
        picked?.Mark(false);
        picked = tile;
        picked?.Mark(true);
        side.Visibility = tile == null ? Visibility.Collapsed : Visibility.Visible;
        sideLog.Text = "";
        Detail();
    }
    void Detail()
    {
        if (picked == null) return;
        var run = picked.Run;
        sideTitle.Text = $"{run.Title}  ·  {Tile.Word(run)}";
        sideImage.Source = run.Image(1);
        string text = string.Join("\n", run.Log);
        if (text == sideLog.Text) return;
        sideLog.Text = text;
        sideLog.ScrollToEnd();
    }

    void Draw()
    {
        foreach (var t in tiles) t.Draw();
        Detail();
        int Count(State s) => tiles.Count(t => t.Run.State == s);
        summary.Text = $"실행 중 {Count(State.Running)}   대기 {Count(State.Waiting)}   통과 {Count(State.Passed)}   실패 {Count(State.Failed)}   {clock.Elapsed:m\\:ss}";
        (jobsText.Text, repeatText.Text) = ($"{runner.Jobs}", $"{repeat}");
        start.IsEnabled = stop == null;
        again.IsEnabled = stop == null && Count(State.Failed) + Count(State.Stopped) > 0;
        halt.IsEnabled = stop != null;
        foreach (var b in new[] { start, again, halt }) b.Opacity = b.IsEnabled ? 1 : 0.35;
        load.Text = Machine.Load();
    }

    static TextBlock Text(string s, double size, Brush color) => new() { Text = s, FontSize = size, Foreground = color, TextTrimming = TextTrimming.CharacterEllipsis };

    static Button Push(string label, Brush fill, Action act)
    {
        var border = new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.BackgroundProperty, fill);
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(7));
        border.SetValue(Border.PaddingProperty, new Thickness(14, 6, 14, 6));
        border.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter)));
        var b = new Button { Content = Text(label, 13, Brushes.White), Margin = new(0, 0, 8, 0), Cursor = Cursors.Hand, Template = new ControlTemplate(typeof(Button)) { VisualTree = border } };
        b.Click += (_, _) => act();
        return b;
    }
    StackPanel Stepper(string label, TextBlock value, Action<int> move)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new(12, 0, 0, 0) };
        var name = Text(label, 13, dim);
        name.VerticalAlignment = value.VerticalAlignment = VerticalAlignment.Center;
        name.Margin = new(0, 0, 8, 0);
        (value.Width, value.TextAlignment, value.Margin) = (28, TextAlignment.Center, new(0, 0, 8, 0));
        foreach (var e in new UIElement[] { name, Push("-", soft, () => { move(-1); Draw(); }), value, Push("+", soft, () => { move(1); Draw(); }) }) row.Children.Add(e);
        return row;
    }

    /// 시험 하나의 칸: 화면, 이름, 상태, 진행 막대
    sealed class Tile : Border
    {
        public readonly Run Run;
        readonly Image image = new() { Stretch = Stretch.Uniform };
        readonly TextBlock text = Text("", 10, dim), state = Text("", 12, dim);
        readonly Border fill = new() { HorizontalAlignment = HorizontalAlignment.Left, Height = 3 };
        readonly Border track = new() { Background = soft, Height = 3 };
        int shown;
        bool chosen;

        public Tile(Run run)
        {
            Run = run;
            (Margin, CornerRadius, Background, BorderThickness, Cursor, ClipToBounds) = (new(4), new(6), panel, new(1.5), Cursors.Hand, true);
            var name = Text(run.Title, 12, ink);
            var foot = new DockPanel { Margin = new(8, 5, 8, 6) };
            DockPanel.SetDock(state, Dock.Right);
            foot.Children.Add(state);
            foot.Children.Add(name);
            track.Child = fill;
            (text.FontFamily, text.Margin, text.TextWrapping) = (new("Cascadia Mono, Consolas, Malgun Gothic"), new(8), TextWrapping.Wrap);
            var screen = new Grid { Background = dark, ClipToBounds = true };
            screen.Children.Add(text);
            screen.Children.Add(image);
            var all = new DockPanel();
            DockPanel.SetDock(foot, Dock.Bottom);
            DockPanel.SetDock(track, Dock.Bottom);
            foreach (var e in new UIElement[] { foot, track, screen }) all.Children.Add(e);
            Child = all;
        }
        public void Mark(bool on) { chosen = on; Draw(); }
        static Brush Tint(State s) => s switch { State.Running => main, State.Passed => go, State.Failed => red, _ => line };
        public static string Word(Run run) => run.State switch
        {
            State.Waiting => "대기",
            State.Running => $"{run.Clock.Elapsed.TotalSeconds:n0}초",
            State.Passed => $"통과 {run.Clock.Elapsed.TotalSeconds:n0}초",
            State.Failed => $"실패 {run.Clock.Elapsed.TotalSeconds:n0}초",
            _ => "멈춤",
        };
        public void Draw()
        {
            BorderBrush = chosen ? Brushes.White : Tint(Run.State);
            state.Text = Word(Run);
            state.Foreground = Run.State is State.Passed or State.Failed ? Tint(Run.State) : dim;
            fill.Background = Tint(Run.State);
            fill.Width = track.ActualWidth * (Run.State == State.Passed ? 1 : Run.Steps == 0 ? 0 : Math.Min(1.0, (double)Run.Done / Run.Steps));
            if (Run.Test.Script == null) text.Text = string.Join("\n", Run.Log.TakeLast(14));
            image.Opacity = Run.State == State.Running ? 1 : 0.55;
            if (Run.Stamp == shown) return;
            shown = Run.Stamp;
            image.Source = Run.Image(3);
        }
    }
}

/// 컴퓨터 전체의 CPU와 메모리 사용량
static class Machine
{
    static long idle, busy;
    [System.Runtime.InteropServices.DllImport("kernel32")] static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
    [System.Runtime.InteropServices.DllImport("kernel32")] static extern bool GlobalMemoryStatusEx(ref Memory m);
    struct Memory { public int Size, Percent; public ulong Total, Free, A, B, C, D, E; }
    /// 메모리를 얼마나 쓰는지 (%)
    public static int Used()
    {
        var m = new Memory { Size = 64 };
        GlobalMemoryStatusEx(ref m);
        return m.Percent;
    }
    public static string Load()
    {
        GetSystemTimes(out long i, out long k, out long u);
        long all = k + u - busy, rest = i - idle;
        (busy, idle) = (k + u, i);
        return $"CPU {(all > 0 ? 100 - rest * 100 / all : 0)}%   메모리 {Used()}%";
    }
}
