using System.Globalization;
using System.Reflection;

namespace MobileBuyback.Api.Import;

public record StarterPhone(string Brand, string Model, int Year, int Month, int RamGb, int StorageGb, decimal LaunchPrice);

public enum StarterSegment { Apple, Flagship, Upper, Mid, Budget }

/// <summary>
/// A built-in starting list of popular phones (India) with their approximate launch prices, and a simple rule that turns
/// "launch price + age" into a ROUGH base buyback value. It exists only to avoid typing hundreds of rows by hand on day one.
/// The numbers are estimates, NOT market data: the owner must review them (and they are loaded hidden from customers).
/// Pure logic, no database.
/// </summary>
public static class StarterCatalogue
{
    public const string ResourceName = "MobileBuyback.Api.Import.StarterData.starter-phones.csv";

    /// <summary>What the shop pays, as a share of what the phone would typically sell for second-hand (the rest is the shop's margin).</summary>
    public const decimal ShopShare = 0.80m;
    public const decimal MinFactor = 0.5m, MaxFactor = 1.5m;

    // Share of the launch price a used phone typically still sells for, at age 0,1,2,...,8 years.
    private static readonly Dictionary<StarterSegment, double[]> Retention = new()
    {
        [StarterSegment.Apple]    = new[] { 0.90, 0.78, 0.66, 0.56, 0.48, 0.41, 0.35, 0.30, 0.26 },
        [StarterSegment.Flagship] = new[] { 0.82, 0.65, 0.52, 0.42, 0.34, 0.26, 0.20, 0.15, 0.12 },
        [StarterSegment.Upper]    = new[] { 0.74, 0.57, 0.45, 0.36, 0.28, 0.21, 0.16, 0.12, 0.09 },
        [StarterSegment.Mid]      = new[] { 0.70, 0.52, 0.40, 0.31, 0.24, 0.18, 0.13, 0.10, 0.07 },
        [StarterSegment.Budget]   = new[] { 0.62, 0.44, 0.32, 0.24, 0.18, 0.13, 0.09, 0.07, 0.05 },
    };

    public static StarterSegment SegmentOf(string brand, decimal launchPrice) =>
        brand.Equals("Apple", StringComparison.OrdinalIgnoreCase) ? StarterSegment.Apple
        : launchPrice >= 55_000 ? StarterSegment.Flagship
        : launchPrice >= 30_000 ? StarterSegment.Upper
        : launchPrice >= 15_000 ? StarterSegment.Mid
        : StarterSegment.Budget;

    /// <summary>Age in years (never negative) at a given date, counted from the 1st of the release month.</summary>
    public static double AgeYears(int year, int month, DateTime todayUtc)
    {
        var months = (todayUtc.Year - year) * 12 + (todayUtc.Month - month) + (todayUtc.Day - 1) / 30.0;
        return Math.Max(0, months / 12.0);
    }

    public static double RetentionAt(StarterSegment segment, double ageYears)
    {
        var curve = Retention[segment];
        var last = curve.Length - 1;
        if (ageYears >= last) return curve[last];
        var i = (int)Math.Floor(ageYears);
        return curve[i] + (curve[i + 1] - curve[i]) * (ageYears - i);
    }

    /// <summary>Tidy numbers like a shop would quote: nearest 50 under 10,000; nearest 100 under 30,000; nearest 500 above.</summary>
    public static decimal RoundPrice(decimal v)
    {
        var step = v < 10_000 ? 50m : v < 30_000 ? 100m : 500m;
        return Math.Round(v / step, MidpointRounding.AwayFromZero) * step;
    }

    /// <param name="factor">1.0 = as calculated. 0.9 = 10 % more cautious, 1.1 = 10 % more generous.</param>
    public static decimal BuybackValue(StarterPhone p, DateTime todayUtc, decimal factor)
    {
        var segment = SegmentOf(p.Brand, p.LaunchPrice);
        var retention = RetentionAt(segment, AgeYears(p.Year, p.Month, todayUtc));
        var raw = p.LaunchPrice * (decimal)retention * ShopShare * factor;
        var capped = Math.Min(raw, p.LaunchPrice * 0.95m);                  // never close to the new price
        return Math.Max(1_000m, RoundPrice(capped));                         // never below 1,000
    }

    // ---------------- reading the built-in file ----------------
    public static List<StarterPhone> Parse(TextReader reader, List<string> problems)
    {
        var phones = new List<StarterPhone>();
        var lineNo = 0;
        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            lineNo++;
            if (lineNo == 1 || string.IsNullOrWhiteSpace(line)) continue;       // header / blank
            var c = line.Split(',');
            if (c.Length != 6) { problems.Add($"Line {lineNo}: expected 6 columns."); continue; }
            var rel = c[2].Split('-');
            if (rel.Length != 2 || !int.TryParse(rel[0], NumberStyles.None, CultureInfo.InvariantCulture, out var y) || !int.TryParse(rel[1], NumberStyles.None, CultureInfo.InvariantCulture, out var m) || m is < 1 or > 12)
            { problems.Add($"Line {lineNo}: release must be YYYY-MM."); continue; }
            if (!int.TryParse(c[3], NumberStyles.None, CultureInfo.InvariantCulture, out var ram) || !int.TryParse(c[4], NumberStyles.None, CultureInfo.InvariantCulture, out var sto)
                || !decimal.TryParse(c[5], NumberStyles.None, CultureInfo.InvariantCulture, out var price))
            { problems.Add($"Line {lineNo}: RAM, storage and price must be numbers."); continue; }
            phones.Add(new StarterPhone(c[0].Trim(), c[1].Trim(), y, m, ram, sto, price));
        }
        return phones;
    }

    public static List<StarterPhone> LoadEmbedded()
    {
        var assembly = Assembly.GetExecutingAssembly();
        foreach (var resource in assembly.GetManifestResourceNames())
        {
            Console.WriteLine($"Embedded Resource: {resource}");
        }
        using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException("The starter catalogue file is missing from the application.");
        using var r = new StreamReader(s);
        var problems = new List<string>();
        var phones = Parse(r, problems);
        if (problems.Count > 0) throw new InvalidOperationException("The starter catalogue file is damaged: " + problems[0]);
        return phones;
    }

    /// <summary>
    /// The rows in the same shape as an uploaded price sheet, so they go through the SAME checks, preview and audit as an Excel import.
    /// Every row is "Active = No": nothing is shown to customers until the owner has reviewed the prices and chosen to show them.
    /// </summary>
    public static List<SheetRow> ToSheet(IEnumerable<StarterPhone> phones, DateTime todayUtc, decimal factor)
    {
        var rows = new List<SheetRow> { new(1, new[] { "Brand", "Model", "RAM (GB)", "Storage (GB)", "Base buyback value (₹)", "Release year", "Active" }) };
        var n = 2;
        foreach (var p in phones.OrderBy(p => p.Brand).ThenBy(p => p.Year).ThenBy(p => p.Month).ThenBy(p => p.Model).ThenBy(p => p.RamGb).ThenBy(p => p.StorageGb))
            rows.Add(new SheetRow(n++, new[]
            {
                p.Brand, p.Model, p.RamGb.ToString(CultureInfo.InvariantCulture), p.StorageGb.ToString(CultureInfo.InvariantCulture),
                BuybackValue(p, todayUtc, factor).ToString("0.##", CultureInfo.InvariantCulture), p.Year.ToString(CultureInfo.InvariantCulture), "No",
            }));
        return rows;
    }
}
