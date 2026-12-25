using System.Collections.Concurrent;
using System.Text.Json;

namespace MobileBuyback.Api.Import;

/// <summary>
/// Finds phones in TechAPI (https://gettechapi.github.io/TechAPI, free, no token). Its list has only names, so we search the list by
/// the words the owner types and then read each matching phone's detail file. The list is large, so it is downloaded once and kept for 12 hours.
/// </summary>
public class TechApiClient
{
    private const string Root = "https://gettechapi.github.io/TechAPI/v1/smartphones/";
    private const int PerTerm = 40, MaxTerms = 10, Parallel = 6;
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(60) };
    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static List<(string Slug, string Name)>? index;
    private static DateTime indexAt;

    private static async Task<List<(string Slug, string Name)>> GetIndexAsync(CancellationToken ct)
    {
        if (index is not null && DateTime.UtcNow - indexAt < TimeSpan.FromHours(12)) return index;
        await Gate.WaitAsync(ct);
        try
        {
            if (index is not null && DateTime.UtcNow - indexAt < TimeSpan.FromHours(12)) return index;
            using var res = await Http.GetAsync(Root + "index.json", HttpCompletionOption.ResponseHeadersRead, ct);
            res.EnsureSuccessStatusCode();
            await using var stream = await res.Content.ReadAsStreamAsync(ct);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
            index = doc.RootElement.GetProperty("results").EnumerateArray()
                .Select(e => (Slug: e.GetProperty("slug").GetString() ?? "", Name: e.GetProperty("name").GetString() ?? ""))
                .Where(e => e.Slug.Length > 0 && e.Name.Length > 0).ToList();
            indexAt = DateTime.UtcNow;
            return index;
        }
        finally { Gate.Release(); }
    }

    /// <summary>Phones whose name or slug contains every word of the term. Regional duplicates and carrier codes are left out.</summary>
    public static List<string> Match(IReadOnlyList<(string Slug, string Name)> all, string term)
    {
        var words = term.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0) return new();
        return all.Where(e => !e.Slug.Contains("-sady36-") && !e.Slug.Contains("aitoolbuzz") && e.Name.Length <= 40
                              && words.All(w => (e.Name + " " + e.Slug.Replace('-', ' ')).Contains(w, StringComparison.OrdinalIgnoreCase)))
            .OrderBy(e => e.Name.Length).ThenBy(e => e.Slug.Length).Select(e => e.Slug).Take(PerTerm).ToList();
    }

    public static ApiDevice? ParseDetail(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var r = doc.RootElement;
        string? Str(JsonElement e, string n) => e.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
        decimal? Num(JsonElement e, string n) => e.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetDecimal(out var d) ? d : null;
        var brand = r.TryGetProperty("brand", out var b) && b.ValueKind == JsonValueKind.Object ? Str(b, "name") : null;
        var storage = r.TryGetProperty("storage_options_gb", out var s) && s.ValueKind == JsonValueKind.Array
            ? s.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.Number && x.TryGetInt32(out _)).Select(x => x.GetInt32()).ToList() : new List<int>();
        var name = Str(r, "name");
        return brand is null || name is null ? null : new ApiDevice(brand, name, Str(r, "release_date"), Num(r, "msrp_usd"), (int?)Num(r, "ram_gb"), storage);
    }

    public async Task<ApiMapResult> FindPhonesAsync(IReadOnlyList<string> terms, int currentYear, CancellationToken ct)
    {
        var all = await GetIndexAsync(ct);
        var slugs = terms.Where(t => !string.IsNullOrWhiteSpace(t)).Select(t => t.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Take(MaxTerms)
            .SelectMany(t => Match(all, t)).Distinct().ToList();
        var devices = new ConcurrentBag<ApiDevice>(); var problems = new ConcurrentBag<string>();
        using var limit = new SemaphoreSlim(Parallel);
        await Task.WhenAll(slugs.Select(async slug =>
        {
            await limit.WaitAsync(ct);
            try
            {
                var d = ParseDetail(await Http.GetStringAsync(Root + Uri.EscapeDataString(slug), ct));
                if (d is null) problems.Add($"{slug}: unreadable record."); else devices.Add(d);
            }
            catch (Exception e) when (e is HttpRequestException or JsonException or TaskCanceledException && !ct.IsCancellationRequested) { problems.Add($"{slug}: {e.Message}"); }
            finally { limit.Release(); }
        }));
        var mapped = ApiCatalogue.Map(devices.OrderBy(d => d.Brand).ThenBy(d => d.Name), currentYear, minYear: currentYear - 7);
        mapped.Skipped.AddRange(problems);
        if (slugs.Count == 0) mapped.Skipped.Add("No phone matched those words. Try the model name, for example “Galaxy S25”.");
        return mapped;
    }
}
