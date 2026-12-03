using System.Text.RegularExpressions;

namespace MobileBuyback.Api.Logistics;

public static class PincodeRules
{
    /// <summary>Indian pincodes are 6 digits and never start with 0.</summary>
    public static bool IsValid(string? pincode) => pincode is { Length: 6 } && pincode.All(char.IsAsciiDigit) && pincode[0] != '0';

    /// <summary>Removes spaces, so "244 901" works. Returns null if the result is not a valid pincode.</summary>
    public static string? Normalize(string? input)
    {
        var t = new string((input ?? "").Where(c => !char.IsWhiteSpace(c)).ToArray());
        return IsValid(t) ? t : null;
    }

    /// <summary>Splits pasted text ("244901, 244902\n110001") into valid (distinct) and invalid pieces.</summary>
    public static (List<string> Valid, List<string> Invalid) ParseList(string? text)
    {
        var valid = new List<string>(); var invalid = new List<string>(); var seen = new HashSet<string>();
        foreach (var token in Regex.Split(text ?? "", @"[\s,;]+").Where(t => t.Length > 0).Take(10000))
        {
            if (IsValid(token)) { if (seen.Add(token)) valid.Add(token); }
            else invalid.Add(token);
        }
        return (valid, invalid);
    }
}

public record PincodeEntry(string Pincode, string? Area);
public record PincodeFileResult(List<PincodeEntry> Entries, List<string> Invalid, List<string> FileErrors);

/// <summary>Reads a pincode list from the rows of an Excel/CSV file: a "Pincode" column (and an optional "Area"/"City" column).</summary>
public static class PincodeFileParser
{
    private static readonly string[] PinTitles = { "pincode", "pincodes", "pin", "pinno", "postalcode", "zipcode", "zip" };
    private static readonly string[] AreaTitles = { "area", "city", "locality", "location", "place", "name" };
    private static string Norm(string s) => new string(s.ToLowerInvariant().Where(char.IsAsciiLetterOrDigit).ToArray());

    public static PincodeFileResult Parse(IReadOnlyList<MobileBuyback.Api.Import.SheetRow> rows)
    {
        var result = new PincodeFileResult(new List<PincodeEntry>(), new List<string>(), new List<string>());
        var first = rows.FirstOrDefault(r => r.Cells.Any(c => !string.IsNullOrWhiteSpace(c)));
        if (first is null) { result.FileErrors.Add("The file is empty."); return result; }

        int pinCol = Array.FindIndex(first.Cells, c => PinTitles.Contains(Norm(c)));
        int areaCol = Array.FindIndex(first.Cells, c => AreaTitles.Contains(Norm(c)));
        var hasHeader = pinCol >= 0;
        if (!hasHeader) { pinCol = 0; areaCol = first.Cells.Length > 1 ? 1 : -1; }   // no titles: first column is the pincode

        var seen = new HashSet<string>();
        foreach (var r in rows.Where(r => hasHeader ? r.Number > first.Number : true))
        {
            var raw = pinCol < r.Cells.Length ? r.Cells[pinCol].Trim() : "";
            if (raw.Length == 0) continue;
            if (raw.EndsWith(".0", StringComparison.Ordinal)) raw = raw[..^2];           // Excel numbers sometimes arrive as "244901.0"
            var pin = PincodeRules.Normalize(raw);
            if (pin is null) { result.Invalid.Add(raw); continue; }
            if (!seen.Add(pin)) continue;
            var area = areaCol >= 0 && areaCol < r.Cells.Length ? r.Cells[areaCol].Trim() : "";
            result.Entries.Add(new PincodeEntry(pin, area.Length == 0 ? null : (area.Length > 100 ? area[..100] : area)));
            if (result.Entries.Count > 20000) { result.FileErrors.Add("Too many pincodes in one file (maximum 20,000)."); break; }
        }
        if (result.Entries.Count == 0 && result.FileErrors.Count == 0 && result.Invalid.Count == 0) result.FileErrors.Add("No pincodes were found in the file.");
        return result;
    }
}
