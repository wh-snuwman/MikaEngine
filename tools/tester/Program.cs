using System.IO;
using System.Text;
using System.Windows;

namespace MikaEngine.Tester;

/// Mika Engine 테스트 프로그램.  인자가 없으면 창, --cli면 글로만.
///   mikatest --cli [시험 이름 ...] [--jobs 수] [--repeat 수] [--shots 폴더]
///   mikatest --picture 파일.png 반복 초   화면 밖에서 전부 돌리며 그 시간의 창 모습을 저장하고, 다 돌면 끝난다
static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        string root;
        try { root = Case.FindRoot(); }
        catch (InvalidOperationException e)
        {
            if (args.Contains("--cli")) Console.Error.WriteLine(e.Message); else MessageBox.Show(e.Message, "Mika Engine Test");
            return 2;
        }
        if (args.Contains("--cli")) return Cli(root, args).GetAwaiter().GetResult();
        var window = new MainWindow(root);
        int at = Array.IndexOf(args, "--picture");
        if (at >= 0 && at + 3 < args.Length) window.Picture(Path.GetFullPath(args[at + 1]), int.Parse(args[at + 2]), int.Parse(args[at + 3]));
        return new Application().Run(window);
    }

    static async Task<int> Cli(string root, string[] args)
    {
        Console.OutputEncoding = new UTF8Encoding(false);
        var runner = new Runner(root);
        var want = new List<string>();
        int repeat = 1;
        for (int i = 0; i < args.Length; i++)
        {
            string next = i + 1 < args.Length ? args[i + 1] : "";
            if (args[i] == "--cli") continue;
            if (args[i] == "--jobs" && int.TryParse(next, out int jobs) && jobs > 0) { runner.Jobs = jobs; i++; }
            else if (args[i] == "--repeat" && int.TryParse(next, out int times) && times > 0) { repeat = times; i++; }
            else if (args[i] == "--shots" && next != "") { runner.Shots = Path.GetFullPath(next); i++; }
            else want.Add(args[i]);
        }
        var all = Case.All(root);
        var unknown = want.Where(w => all.All(c => c.Id != w)).ToList();
        if (unknown.Count > 0)
        {
            Console.WriteLine($"모르는 시험: {string.Join(", ", unknown)}\n있는 시험: {string.Join(", ", all.Select(c => c.Id))}");
            return 2;
        }
        var runs = Case.Repeat([.. all.Where(c => want.Count == 0 || want.Contains(c.Id))], repeat);
        using var stop = new CancellationTokenSource();
        Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop.Cancel(); };
        var clock = System.Diagnostics.Stopwatch.StartNew();
        await runner.Go(runs, run =>
        {
            if (run.State is State.Running or State.Waiting) return;
            string text = $"{(run.State == State.Passed ? "통과" : run.State == State.Failed ? "실패" : "멈춤")}  {run.Title} ({run.Clock.Elapsed.TotalSeconds:n0}초)";
            if (run.State == State.Failed)
            {
                var bad = run.Log.Where(l => !l.StartsWith("확인:")).ToList();
                text += string.Concat(bad.Take(12).Select(l => "\n      " + l)) + (bad.Count > 12 ? $"\n      ... {bad.Count - 12}줄 더" : "");
                text += $"\n      기록 {Path.Combine(runner.Results, run.FileName)}.txt" + (run.Picture == null ? "" : ", 화면 .png");
            }
            if (run.Late && !run.Retried) text += "\n      시간 초과라서 다른 시험이 끝난 뒤 혼자 한 번 더 돌립니다";
            lock (runs) Console.WriteLine(text);
        }, stop.Token);
        int failed = runs.Count(r => r.State != State.Passed);
        Console.WriteLine($"{runs.Count - failed}/{runs.Count} 통과, {clock.Elapsed.TotalSeconds:n0}초");
        return failed == 0 ? 0 : 1;
    }
}
