using System.Text.Json;
using System.Text.Json.Nodes;

namespace MikaEngine.Cli;

/// 고를 수 있는 모델 하나. Efforts가 비어 있으면 생각하는 정도를 정할 수 없다
sealed record Brain(string Id, string Name, string About, string[] Efforts, bool Fast);
/// 요금제 한도 하나. 쓴 정도(%)와 다시 채워지는 때
sealed record Limit(double Percent, DateTimeOffset? Reset);

/// AI 하나의 사용량. AI마다 따로 하나씩 갖는다. 한도는 그 AI의 프로그램이 알려 주는 값이고, 토큰은 이 프로그램에서 쓴 것을 센 값이다
sealed class Usage(string file, string id)
{
    public Limit? FiveHour, Week;
    public string Plan = "", Why = "";      // Why는 한도를 알 수 없는 까닭
    readonly object gate = new();

    public void Spend(long read, long wrote)
    {
        if (read + wrote <= 0) return;
        lock (gate)
        {
            var all = Load();
            var mine = new JsonArray();
            long old = DateTimeOffset.UtcNow.AddDays(-7).ToUnixTimeSeconds();
            foreach (var n in all[id] as JsonArray ?? []) if ((long?)n?["at"] >= old) mine.Add(n!.DeepClone());
            mine.Add(new JsonObject { ["at"] = DateTimeOffset.UtcNow.ToUnixTimeSeconds(), ["read"] = read, ["wrote"] = wrote });
            all[id] = mine;
            Write(all);
        }
    }
    /// 대화 전체의 합계로 알려 주는 AI는 지난번 합계와의 차이만 센다
    public void SpendTotal(string talk, long read, long wrote)
    {
        long r = 0, w = 0;
        lock (gate)
        {
            var all = Load();
            if (all[id + " 합계"] is JsonObject o && (string?)o["talk"] == talk) (r, w) = ((long?)o["read"] ?? 0, (long?)o["wrote"] ?? 0);
            all[id + " 합계"] = new JsonObject { ["talk"] = talk, ["read"] = read, ["wrote"] = wrote };
            Write(all);
        }
        Spend(Math.Max(read - r, 0), Math.Max(wrote - w, 0));
    }
    void Write(JsonObject all) { try { File.WriteAllText(file, all.ToJsonString()); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } }
    /// 최근 몇 시간 동안 여기서 쓴 토큰
    public (long Read, long Wrote) Spent(double hours)
    {
        lock (gate)
        {
            long from = DateTimeOffset.UtcNow.AddHours(-hours).ToUnixTimeSeconds();
            var all = (Load()[id] as JsonArray ?? []).Where(n => (long?)n?["at"] >= from).ToList();
            return (all.Sum(n => (long?)n!["read"] ?? 0), all.Sum(n => (long?)n!["wrote"] ?? 0));
        }
    }
    JsonObject Load()
    {
        try { return JsonNode.Parse(File.ReadAllText(file)) as JsonObject ?? []; }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { return []; }
    }

    /// 입력 줄 옆에 붙는 짧은 글
    public string Short => string.Join(Screen.Dim(" · "), new[] { ("5시간", FiveHour), ("주간", Week) }.Where(l => l.Item2 != null).Select(l => $"{Screen.Dim(l.Item1)} {Screen.Gauge(l.Item2!.Percent, 10)} {Screen.Level(l.Item2.Percent, $"{l.Item2.Percent:0}%")}"));
    public static string Count(long n) => n < 10000 ? n.ToString("n0") : (n / 10000.0).ToString(n < 1000000 ? "0.#" : "n0") + "만";
    public IEnumerable<string> Rows(int width)
    {
        foreach (var (name, limit, hours) in new[] { ("5시간", FiveHour, 5.0), ("주간", Week, 168.0) })
        {
            var (read, wrote) = Spent(hours);
            string tokens = $"토큰 {Count(read + wrote)}";
            yield return Screen.Pad(name, 7) + (limit == null ? Screen.Dim(Screen.Pad("한도 모름", 28)) : Screen.Gauge(limit.Percent, Math.Clamp(width - 60, 6, 20)) + Screen.Level(limit.Percent, $" {limit.Percent,3:0}%") + "  " + Screen.Dim(Screen.Pad(When(limit.Reset), 25))) + Screen.Dim(tokens);
        }
        if (FiveHour == null && Week == null && Why != "") yield return Screen.Dim(Why);
    }
    static string When(DateTimeOffset? at)
    {
        if (at is not { } t) return "";
        var left = t - DateTimeOffset.Now;
        return left <= TimeSpan.Zero ? "곧 채워짐" : left.TotalHours < 24 ? (left.TotalHours >= 1 ? $"{(int)left.TotalHours}시간 " : "") + $"{left.Minutes}분 뒤 채워짐" : t.ToLocalTime().ToString("M월 d일 H시에 채워짐");
    }
}
