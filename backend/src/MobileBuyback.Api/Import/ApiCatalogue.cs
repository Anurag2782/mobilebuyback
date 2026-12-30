namespace MobileBuyback.Api.Import;

/// <summary>One phone as read from the phone-data service (TechAPI): only the fields we need.</summary>
public record ApiDevice(string Brand, string Name, string? ReleaseDate, decimal? MsrpUsd, int? RamGb, IReadOnlyList<int> StorageGb);

public record ApiMapResult(List<StarterPhone> Phones, List<string> Skipped, int WithoutPrice = 0);

/// <summary>
/// Turns TechAPI phones into <see cref="StarterPhone"/> rows, so they go through the same price rule, checks, preview and audit
/// as the built-in starter list. Pure logic: no network, no database.
/// </summary>
public static class ApiCatalogue
{
    /// <summary>The service gives launch prices in US dollars. This is only a rough conversion for the starting estimate.</summary>
    public const decimal UsdToInr = 85m;

    /// <summary>The service gives one price per model; each storage size above the smallest adds this much.</summary>
    public const decimal StorageStepUplift = 0.12m;

    public static (int Year, int Month)? ParseDate(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var parts = text.Trim().Split('-');
        if (!int.TryParse(parts[0], out var y) || y < 1990 || y > 2100) return null;
        var m = parts.Length > 1 && int.TryParse(parts[1], out var mm) && mm is >= 1 and <= 12 ? mm : 6;
        return (y, m);
    }

    /// <summary>The service often repeats the brand inside the name ("Oppo A5"). The store shows brand and model separately, so remove it.</summary>
    public static string CleanName(string brand, string name)
    {
        var n = name.Trim();
        return n.StartsWith(brand.Trim() + " ", StringComparison.OrdinalIgnoreCase) ? n[(brand.Trim().Length + 1)..].Trim() : n;
    }

    /// <param name="minYear">Phones released before this year are left out (old phones are rarely bought back).</param>
    public static ApiMapResult Map(IEnumerable<ApiDevice> devices, int currentYear, int? minYear = null, decimal usdToInr = UsdToInr)
    {
        var phones = new List<StarterPhone>(); var skipped = new List<string>(); var tooOld = 0; var noPrice = 0;
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var d in devices)
        {
            var label = $"{d.Brand} {d.Name}".Trim();
            if (string.IsNullOrWhiteSpace(d.Brand) || string.IsNullOrWhiteSpace(d.Name)) { skipped.Add("A phone had no brand or name."); continue; }
            var date = ParseDate(d.ReleaseDate);
            var storages = d.StorageGb.Where(s => s > 0).Distinct().OrderBy(s => s).ToList();
            if (date is null || date.Value.Year > currentYear) { skipped.Add($"{label}: no release date."); continue; }
            if (d.RamGb is not > 0) { skipped.Add($"{label}: no RAM."); continue; }
            if (storages.Count == 0) { skipped.Add($"{label}: no storage sizes."); continue; }
            if (minYear is { } min && date.Value.Year < min) { tooOld++; continue; }

            // No launch price in the service: still add the phone (hidden) with price 0, so the owner only has to type the price.
            var hasPrice = d.MsrpUsd is > 0;
            if (!hasPrice) noPrice++;
            var price = hasPrice ? d.MsrpUsd!.Value * usdToInr : 0m;
            var model = CleanName(d.Brand, d.Name);
            for (var i = 0; i < storages.Count; i++)
            {
                if (!seen.Add($"{d.Brand}|{model}|{d.RamGb}|{storages[i]}")) continue;      // the import rejects duplicates, so never send any
                var launch = Math.Round(price * (1 + StorageStepUplift * i), 0);
                phones.Add(new StarterPhone(d.Brand.Trim(), model, date.Value.Year, date.Value.Month, d.RamGb.Value, storages[i], launch));
            }
        }
        if (tooOld > 0) skipped.Add($"{tooOld} phone(s) released before {minYear} were left out.");
        return new ApiMapResult(phones, skipped, noPrice);
    }
}
