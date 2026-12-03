using System.Globalization;
using System.Text.RegularExpressions;
using MobileBuyback.Api.Admin;

namespace MobileBuyback.Api.Import;

public record ParsedRow(int RowNumber, string Brand, string Model, int? RamGb, int? StorageGb, decimal? Value, int? ReleaseYear, bool? Active, IReadOnlyList<string> Errors);
public record ParseResult(IReadOnlyList<ParsedRow> Rows, IReadOnlyList<string> FileErrors);

/// <summary>
/// Turns the rows of an Excel/CSV price sheet into checked rows. Column titles are matched loosely
/// ("Base buyback value (₹)", "Price", "base price" all work). Pure logic, no database.
/// Columns: Brand, Model, RAM (GB), Storage (GB), Base buyback value; optional: Release year, Active.
/// </summary>
public static partial class ImportParser
{
    private static readonly Dictionary<string, string[]> Aliases = new()
    {
        ["brand"] = new[] { "brand", "company", "make", "brandname" },
        ["model"] = new[] { "model", "modelname", "phone", "phonemodel", "device", "devicemodel" },
        ["ram"] = new[] { "ram", "ramgb", "memory" },
        ["storage"] = new[] { "storage", "storagegb", "rom", "romgb", "internalstorage" },
        ["value"] = new[] { "basebuybackvalue", "buybackvalue", "baseprice", "basevalue", "price", "buybackprice", "buyback", "value", "baseprice" },
        ["year"] = new[] { "releaseyear", "year" },
        ["active"] = new[] { "active", "isactive", "visible", "showtocustomers", "status" },
    };

    [GeneratedRegex("[^a-z0-9]")] private static partial Regex NonAlnum();
    private static string Norm(string s) => NonAlnum().Replace(s.ToLowerInvariant(), "");

    public static ParseResult Parse(IReadOnlyList<SheetRow> sheet, int currentYear)
    {
        var header = sheet.FirstOrDefault(r => r.Cells.Any(c => !string.IsNullOrWhiteSpace(c)));
        if (header is null) return new ParseResult(Array.Empty<ParsedRow>(), new[] { "The file is empty." });

        var cols = new Dictionary<string, int>();
        for (var i = 0; i < header.Cells.Length; i++)
        {
            var n = Norm(header.Cells[i]);
            foreach (var (key, names) in Aliases) if (!cols.ContainsKey(key) && names.Contains(n)) cols[key] = i;
        }
        var missing = new[] { ("brand", "Brand"), ("model", "Model"), ("ram", "RAM (GB)"), ("storage", "Storage (GB)"), ("value", "Base buyback value") }
            .Where(x => !cols.ContainsKey(x.Item1)).Select(x => x.Item2).ToList();
        if (missing.Count > 0)
            return new ParseResult(Array.Empty<ParsedRow>(), new[] { "The first row must contain these column titles. Missing: " + string.Join(", ", missing) + "." });

        string Cell(SheetRow r, string key) => cols.TryGetValue(key, out var i) && i < r.Cells.Length ? r.Cells[i].Trim() : "";

        var rows = new List<ParsedRow>(); var seen = new Dictionary<string, int>();
        foreach (var r in sheet.Where(r => r.Number > header.Number && r.Cells.Any(c => !string.IsNullOrWhiteSpace(c))))
        {
            var errors = new List<string>();
            var brand = Cell(r, "brand"); var model = Cell(r, "model");
            errors.AddRange(CatalogueRules.ValidateName(brand, 100, "Brand"));
            errors.AddRange(CatalogueRules.ValidateName(model, 150, "Model"));

            var ram = ParseGb(Cell(r, "ram"), allowTb: false);
            var storage = ParseGb(Cell(r, "storage"), allowTb: true);
            var value = ParseMoney(Cell(r, "value"));
            if (ram is null) errors.Add("RAM must be a number of GB, e.g. 8 or 8GB.");
            if (storage is null) errors.Add("Storage must be a number of GB, e.g. 128, 128GB or 1TB.");
            if (value is null) errors.Add("The base buyback value must be a number, e.g. 18000.");
            if (ram is not null && storage is not null && value is not null)
                foreach (var e in CatalogueRules.ValidateVariant(ram.Value, storage.Value, value.Value)) errors.Add(e);

            int? year = null; var yearText = Cell(r, "year");
            if (yearText.Length > 0)
            {
                if (int.TryParse(yearText, NumberStyles.None, CultureInfo.InvariantCulture, out var y)) { year = y; errors.AddRange(CatalogueRules.ValidateReleaseYear(y, currentYear)); }
                else errors.Add("Release year must be a number like 2023.");
            }
            bool? active = null; var activeText = Cell(r, "active");
            if (activeText.Length > 0)
            {
                active = ParseYesNo(activeText);
                if (active is null) errors.Add("Active must be Yes or No.");
            }

            if (ram is not null && storage is not null && brand.Length > 0 && model.Length > 0)
            {
                var key = $"{brand.ToLowerInvariant()}|{model.ToLowerInvariant()}|{ram}|{storage}";
                if (seen.TryGetValue(key, out var first)) errors.Add($"Duplicate of row {first}: the same phone, RAM and storage appears twice.");
                else seen[key] = r.Number;
            }
            rows.Add(new ParsedRow(r.Number, brand, model, ram, storage, value, year, active, errors));
        }
        if (rows.Count == 0) return new ParseResult(rows, new[] { "There are no data rows under the column titles." });
        return new ParseResult(rows, Array.Empty<string>());
    }

    [GeneratedRegex(@"^(\d+(?:\.\d+)?)\s*(gb|tb)?$", RegexOptions.IgnoreCase)] private static partial Regex GbPattern();
    public static int? ParseGb(string text, bool allowTb)
    {
        var m = GbPattern().Match(text.Trim());
        if (!m.Success) return null;
        if (!decimal.TryParse(m.Groups[1].Value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var n)) return null;
        var unit = m.Groups[2].Value.ToLowerInvariant();
        if (unit == "tb") { if (!allowTb) return null; n *= 1024; }
        return n == Math.Floor(n) && n is > 0 and < 100000 ? (int)n : null;
    }

    /// <summary>"₹18,000", "Rs. 18000", "18000.00" -> 18000. Excel's tiny rounding noise (28999.999999999996) is rounded to 2 decimals.</summary>
    public static decimal? ParseMoney(string text)
    {
        var t = Regex.Replace(text, @"(₹|rs\.?|inr|,|\s)", "", RegexOptions.IgnoreCase);
        if (t.Length == 0) return null;
        return decimal.TryParse(t, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var v) && v >= 0 && v <= CatalogueRules.MaxMoney
            ? Math.Round(v, 2, MidpointRounding.AwayFromZero) : null;
    }

    public static bool? ParseYesNo(string text) => text.Trim().ToLowerInvariant() switch
    {
        "yes" or "y" or "true" or "1" or "active" or "visible" or "on" => true,
        "no" or "n" or "false" or "0" or "inactive" or "hidden" or "off" => false,
        _ => null,
    };
}

public enum ImportAction { Create, UpdatePrice, UpdateOther, Unchanged, Error }
public record ExistingVariant(string Brand, string Model, int RamGb, int StorageGb, decimal Value, bool IsActive);
public record ExistingCatalogue(IReadOnlyCollection<string> Brands, IReadOnlyCollection<(string Brand, string Model)> Models, IReadOnlyCollection<ExistingVariant> Variants);
public record PlannedRow(ParsedRow Row, ImportAction Action, decimal? OldValue, bool NewBrand, bool NewModel);
public record ImportSummary(int Total, int Created, int Updated, int Unchanged, int Errors, int NewBrands, int NewModels);

/// <summary>Compares the file with what is in the database and says exactly what an import would do. Pure logic.</summary>
public static class ImportPlanner
{
    public static (List<PlannedRow> Rows, ImportSummary Summary) Plan(IEnumerable<ParsedRow> rows, ExistingCatalogue existing)
    {
        var ci = StringComparer.OrdinalIgnoreCase;
        var brands = new HashSet<string>(existing.Brands, ci);
        var models = new HashSet<string>(existing.Models.Select(m => m.Brand + "\u0001" + m.Model), ci);
        var variants = existing.Variants.ToDictionary(v => $"{v.Brand.ToLowerInvariant()}|{v.Model.ToLowerInvariant()}|{v.RamGb}|{v.StorageGb}");

        var planned = new List<PlannedRow>(); int created = 0, updated = 0, unchanged = 0, errors = 0, newBrands = 0, newModels = 0;
        foreach (var r in rows)
        {
            if (r.Errors.Count > 0) { planned.Add(new PlannedRow(r, ImportAction.Error, null, false, false)); errors++; continue; }
            var key = $"{r.Brand.ToLowerInvariant()}|{r.Model.ToLowerInvariant()}|{r.RamGb}|{r.StorageGb}";
            if (variants.TryGetValue(key, out var v))
            {
                if (v.Value != r.Value) { planned.Add(new PlannedRow(r, ImportAction.UpdatePrice, v.Value, false, false)); updated++; }
                else if (r.Active is { } a && a != v.IsActive) { planned.Add(new PlannedRow(r, ImportAction.UpdateOther, v.Value, false, false)); updated++; }
                else { planned.Add(new PlannedRow(r, ImportAction.Unchanged, v.Value, false, false)); unchanged++; }
                continue;
            }
            var newBrand = brands.Add(r.Brand);
            var newModel = models.Add(r.Brand + "\u0001" + r.Model);
            if (newBrand) newBrands++;
            if (newModel) newModels++;
            planned.Add(new PlannedRow(r, ImportAction.Create, null, newBrand, newModel)); created++;
        }
        return (planned, new ImportSummary(planned.Count, created, updated, unchanged, errors, newBrands, newModels));
    }
}
