using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;

namespace MikaEngine.Cli;

/// 사용자가 말에 함께 쓴 그림. Name은 AI가 부르는 이름(첨부1), File은 PNG로 바꿔 둔 사본
sealed record Shown(string Name, string File, string From, int Width, int Height);

/// 말 속에 적힌 경로와 링크를 찾아 연다. 사람이 입력 줄에 직접 쓴 말에만 쓴다
sealed class Attach(string work) : IDisposable
{
    const int most = 40_000_000;
    const string kinds = "png|jpe?g|gif|bmp|webp", words = "txt|md|csv";
    // 따옴표로 싼 것, 드라이브로 시작하는 것, 링크, 그리고 폴더 안의 파일 이름
    static readonly Regex places = new($"""["'](?<q>[^"'\n]+\.(?:{kinds}|{words}))["']|(?<u>https?://[\x21-\x7e-["'<>]]+)|(?<![A-Za-z0-9])(?<d>[A-Za-z]:[\\/][^"'<>|?*:\n]*?\.(?:{kinds}|{words}))(?![A-Za-z0-9_])|(?<r>[\w./\\-]+\.(?:{kinds}))(?![A-Za-z0-9_])""", RegexOptions.IgnoreCase);
    static readonly HttpClient web = new(new SocketsHttpHandler { UseCookies = false, MaxAutomaticRedirections = 5, ConnectTimeout = TimeSpan.FromSeconds(10) }) { Timeout = TimeSpan.FromSeconds(40) };
    readonly string folder = Path.Combine(work, $"attach-{Environment.ProcessId}");
    public readonly List<Shown> All = [];
    int made;

    public void Dispose() { if (Directory.Exists(folder)) try { Directory.Delete(folder, true); } catch (IOException) { } }
    public Shown? Find(string name) => All.Find(a => a.Name == name.Trim().Replace(" ", ""));

    /// 그림은 PNG로 바꿔 두고, 글 파일은 내용을 돌려준다
    public async Task<(List<Shown> Pictures, string Words)> Look(string text, string[] homes, CancellationToken stop)
    {
        var found = new List<Shown>();
        var said = new StringBuilder();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (Match m in places.Matches(text))
        {
            if (m.Groups["u"].Success)
            {
                string link = m.Value.TrimEnd('.', ',', ')', ']', '!', '?', ';');
                if (seen.Add(link) && await Fetch(link, stop) is { } got) found.Add(got);
                continue;
            }
            bool loose = m.Groups["r"].Success;
            string path = loose ? m.Value : m.Groups["q"].Success ? m.Groups["q"].Value : m.Groups["d"].Value;
            if (Uri.TryCreate(path, UriKind.Absolute, out var uri) && uri.Scheme.StartsWith("http"))
            {
                if (seen.Add(path) && await Fetch(path, stop) is { } got) found.Add(got);
                continue;
            }
            // 다른 컴퓨터의 공유 폴더는 열지 않는다. 여는 것만으로 로그인 정보가 나갈 수 있다
            if (path.StartsWith(@"\\") || path.StartsWith("//")) throw new InvalidOperationException("공유 폴더의 파일은 열 수 없어요. 이 컴퓨터로 복사한 뒤 다시 적어 주세요: " + path);
            string? at = Path.IsPathFullyQualified(path) ? path : homes.Select(h => Path.Combine(h, path)).FirstOrDefault(File.Exists);
            if (at == null || !File.Exists(at)) { if (loose) continue; throw new InvalidOperationException("파일이 없어요: " + path); }
            at = Path.GetFullPath(at);
            if (!seen.Add(at)) continue;
            if (new FileInfo(at).Length > most) throw new InvalidOperationException("파일이 너무 커요 (40MB까지): " + path);
            if (Regex.IsMatch(at, $@"\.(?:{words})$", RegexOptions.IgnoreCase))
            {
                string all = await File.ReadAllTextAsync(at, stop);
                said.Append($"<첨부 파일 이름=\"{Path.GetFileName(at)}\">\n{(all.Length > 60_000 ? all[..60_000] + "\n... (뒤는 잘렸습니다)" : all)}\n</첨부 파일>\n");
            }
            else found.Add(await Keep(await File.ReadAllBytesAsync(at, stop), Path.GetFileName(at), stop));
        }
        return (found, said.ToString());
    }
    /// 그림이 아닌 링크는 null. 그런 링크는 말에 적힌 그대로 AI에게 간다
    async Task<Shown?> Fetch(string link, CancellationToken stop)
    {
        bool sure = Regex.IsMatch(link, $@"\.(?:{kinds})(?:$|[?#])", RegexOptions.IgnoreCase);
        try
        {
            using var ask = new HttpRequestMessage(HttpMethod.Get, link);
            ask.Headers.TryAddWithoutValidation("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64)");
            ask.Headers.TryAddWithoutValidation("Accept", "image/png,image/jpeg,image/gif,image/webp,*/*;q=0.5");
            using var got = await web.SendAsync(ask, HttpCompletionOption.ResponseHeadersRead, stop);
            if (!got.IsSuccessStatusCode) return sure ? throw new InvalidOperationException($"링크를 열 수 없어요 ({(int)got.StatusCode}): {link}") : null;
            if (got.Content.Headers.ContentType?.MediaType?.StartsWith("image/") != true)
                return sure ? throw new InvalidOperationException("그림이 아니라 웹 페이지로 이어지는 링크예요. 그림을 오른쪽 클릭해서 '이미지 주소 복사'로 다시 넣어 주세요: " + link) : null;
            using var body = await got.Content.ReadAsStreamAsync(stop);
            using var all = new MemoryStream();
            var part = new byte[81920];
            for (int n; (n = await body.ReadAsync(part, stop)) > 0;)
            {
                all.Write(part, 0, n);
                if (all.Length > most) throw new InvalidOperationException("그림이 너무 커요 (40MB까지): " + link);
            }
            return await Keep(all.ToArray(), link, stop);
        }
        catch (Exception e) when (e is HttpRequestException or UriFormatException or IOException || e is TaskCanceledException && !stop.IsCancellationRequested)
        {
            return sure ? throw new InvalidOperationException("링크를 열 수 없어요: " + link) : null;
        }
    }
    async Task<Shown> Keep(byte[] data, string from, CancellationToken stop)
    {
        Directory.CreateDirectory(folder);
        int n = ++made;
        string raw = Path.Combine(folder, $"{n}.src"), png = Path.Combine(folder, $"{n}.png");
        await File.WriteAllBytesAsync(raw, data, stop);
        try
        {
            // 윈도우의 GDI+는 webp를 모른다. 파워셸에 있는 WPF로 PNG로 바꾼다
            if (data.Length > 12 && Encoding.ASCII.GetString(data, 0, 4) == "RIFF" && Encoding.ASCII.GetString(data, 8, 4) == "WEBP")
            {
                string Quote(string s) => "'" + s.Replace("'", "''") + "'";
                string script = $"$ErrorActionPreference='Stop'; Add-Type -AssemblyName PresentationCore; $i=[IO.File]::OpenRead({Quote(raw)}); $e=New-Object Windows.Media.Imaging.PngBitmapEncoder; $e.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($i)); $o=[IO.File]::Create({Quote(png)}); $e.Save($o); $o.Close(); $i.Close()";
                var (code, _) = await Engine.Run("powershell.exe", folder, 30, stop, null, "-NoProfile", "-NonInteractive", "-EncodedCommand", Convert.ToBase64String(Encoding.Unicode.GetBytes(script)));
                if (code != 0) throw new InvalidOperationException("webp 그림을 열 수 없어요. PNG나 JPG로 저장해서 다시 적어 주세요: " + from);
                File.Move(png, raw, true);
            }
            (byte[] p, int w, int h) = Art.Load(raw, from);
            (p, w, h) = Art.Shrink(p, w, h, 1568, false);
            Art.Save(png, p, w, h);
            var one = new Shown($"첨부{All.Count + 1}", png, from, w, h);
            All.Add(one);
            return one;
        }
        finally { File.Delete(raw); }
    }
}
