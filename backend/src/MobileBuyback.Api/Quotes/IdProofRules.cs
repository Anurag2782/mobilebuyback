using System.Text.RegularExpressions;
using MobileBuyback.Api.Dtos;

namespace MobileBuyback.Api.Quotes;

/// <summary>
/// Rules for the seller's identity proof recorded at inspection: which ID types exist, whether a number looks right for its type,
/// how it is stored (Aadhaar numbers are NEVER stored in full: only the last 4 digits), and what is still missing for an inspection to be complete.
/// Pure logic, no database.
/// </summary>
public static class IdProofRules
{
    public const string DefaultTypes = "Aadhaar|Driving licence|Voter ID|PAN|Passport|Other";

    public static List<string> ParseTypes(string? joined) =>
        (joined ?? "").Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

    public static string JoinTypes(IEnumerable<string> types) => string.Join('|', types.Select(t => t.Trim()).Where(t => t.Length > 0));

    public static bool IsAadhaar(string type) => type.Contains("aadhaar", StringComparison.OrdinalIgnoreCase) || type.Contains("aadhar", StringComparison.OrdinalIgnoreCase);

    // ---------------- Verhoeff checksum (used by Aadhaar numbers) ----------------
    private static readonly int[,] D =
    {
        {0,1,2,3,4,5,6,7,8,9},{1,2,3,4,0,6,7,8,9,5},{2,3,4,0,1,7,8,9,5,6},{3,4,0,1,2,8,9,5,6,7},{4,0,1,2,3,9,5,6,7,8},
        {5,9,8,7,6,0,4,3,2,1},{6,5,9,8,7,1,0,4,3,2},{7,6,5,9,8,2,1,0,4,3},{8,7,6,5,9,3,2,1,0,4},{9,8,7,6,5,4,3,2,1,0},
    };
    private static readonly int[,] P =
    {
        {0,1,2,3,4,5,6,7,8,9},{1,5,7,6,2,8,3,0,9,4},{5,8,0,3,7,9,6,1,4,2},{8,9,1,6,0,4,3,5,2,7},
        {9,4,5,3,1,2,6,8,7,0},{4,2,8,6,5,7,3,9,0,1},{2,7,9,3,8,0,6,4,1,5},{7,0,4,6,9,1,3,2,5,8},
    };
    private static readonly int[] Inv = { 0, 4, 3, 2, 1, 5, 6, 7, 8, 9 };

    public static bool VerhoeffValid(string digits)
    {
        if (digits.Length == 0 || !digits.All(char.IsAsciiDigit)) return false;
        var c = 0;
        for (var i = 0; i < digits.Length; i++) c = D[c, P[i % 8, digits[digits.Length - 1 - i] - '0']];
        return c == 0;
    }

    /// <summary>The check digit to append to a number (used by tests to build valid examples).</summary>
    public static int VerhoeffCheckDigit(string digits)
    {
        var c = 0;
        for (var i = 0; i < digits.Length; i++) c = D[c, P[(i + 1) % 8, digits[digits.Length - 1 - i] - '0']];
        return Inv[c];
    }

    // ---------------- the number itself ----------------
    private static string Compact(string number) => Regex.Replace(number.Trim(), @"[\s\-]", "").ToUpperInvariant();

    /// <summary>null = the number looks right for this type; otherwise a message for the agent.</summary>
    public static string? NumberProblem(string type, string number)
    {
        var n = Compact(number);
        if (IsAadhaar(type))
            return n.Length == 12 && n.All(char.IsAsciiDigit) && n[0] is >= '2' and <= '9' && VerhoeffValid(n) ? null : "That is not a valid Aadhaar number (12 digits). Check the digits.";
        if (type.Equals("PAN", StringComparison.OrdinalIgnoreCase))
            return Regex.IsMatch(n, @"^[A-Z]{5}[0-9]{4}[A-Z]$") ? null : "A PAN looks like ABCDE1234F.";
        if (type.Equals("Voter ID", StringComparison.OrdinalIgnoreCase))
            return Regex.IsMatch(n, @"^[A-Z]{3}[0-9]{7}$") ? null : "A Voter ID looks like ABC1234567.";
        if (type.Equals("Passport", StringComparison.OrdinalIgnoreCase))
            return Regex.IsMatch(n, @"^[A-Z][0-9]{7}$") ? null : "A passport number looks like A1234567.";
        if (type.Contains("driving", StringComparison.OrdinalIgnoreCase))
            return Regex.IsMatch(n, @"^[A-Z0-9]{9,20}$") ? null : "Enter the driving licence number (9 to 20 letters and digits).";
        return Regex.IsMatch(number.Trim(), @"^[A-Za-z0-9][A-Za-z0-9 /\-]{3,29}$") ? null : "Enter the ID number (4 to 30 letters and digits).";
    }

    /// <summary>What is saved in the database. Aadhaar: only the last 4 digits. Everything else: upper case, single spaces.</summary>
    public static string Store(string type, string number)
    {
        var n = Compact(number);
        return IsAadhaar(type) ? "XXXX XXXX " + n[^4..] : Regex.Replace(number.Trim().ToUpperInvariant(), @"\s+", " ");
    }

    /// <summary>Checks what the agent typed. Both empty is allowed (it clears the record); completeness is checked separately.</summary>
    public static List<string> ValidateIdentity(string? type, string? number, IReadOnlyList<string> allowedTypes)
    {
        var errors = new List<string>();
        var t = (type ?? "").Trim(); var n = (number ?? "").Trim();
        if (t.Length == 0 && n.Length == 0) return errors;
        if (t.Length == 0) { errors.Add("Choose the ID type."); return errors; }
        if (!allowedTypes.Contains(t, StringComparer.OrdinalIgnoreCase)) { errors.Add("This ID type is not accepted by the store."); return errors; }
        if (n.Length > 0) { var p = NumberProblem(t, n); if (p is not null) errors.Add(p); }
        return errors;
    }

    // ---------------- what is still missing ----------------
    public static List<string> MissingEvidence(InspectionRequirementsDto r, int phonePhotos, int idPhotos, string? idType, string? idNumber)
    {
        var missing = new List<string>();
        if (r.PhonePhotosRequired && phonePhotos < Math.Max(1, r.MinPhonePhotos))
            missing.Add($"Photos of the phone: add at least {Math.Max(1, r.MinPhonePhotos)} (you have {phonePhotos}).");
        if (r.IdTypeRequired && string.IsNullOrWhiteSpace(idType)) missing.Add("ID proof: choose the ID type.");
        if (r.IdNumberRequired && string.IsNullOrWhiteSpace(idNumber)) missing.Add("ID proof: enter the ID number.");
        if (r.IdPhotoRequired && idPhotos < 1) missing.Add("ID proof: add a photo of the ID.");
        return missing;
    }

    // ---------------- the owner's settings ----------------
    public static List<string> ValidateSettings(SaveInspectionSettingsRequest s)
    {
        var errors = new List<string>();
        if (s.MaxPhonePhotos is < 1 or > 12) errors.Add("The most photos of the phone must be between 1 and 12.");
        if (s.MinPhonePhotos < 0 || s.MinPhonePhotos > s.MaxPhonePhotos) errors.Add("The least photos of the phone cannot be more than the most.");
        if (s.PhonePhotosRequired && s.MinPhonePhotos < 1) errors.Add("If phone photos are required, ask for at least 1.");
        if (s.MaxIdPhotos is < 1 or > 4) errors.Add("The most photos of the ID must be between 1 and 4.");
        if (s.IdNumberRequired && !s.IdTypeRequired) errors.Add("An ID number needs an ID type: switch on 'ID type required' too.");
        var types = s.IdTypes.Select(t => (t ?? "").Trim()).Where(t => t.Length > 0).ToList();
        if (types.Count == 0) errors.Add("Add at least one ID type.");
        if (types.Count > 12) errors.Add("At most 12 ID types.");
        if (types.Any(t => t.Length is < 2 or > 30 || t.Contains('|'))) errors.Add("Each ID type must be 2 to 30 characters and cannot contain |.");
        if (types.Distinct(StringComparer.OrdinalIgnoreCase).Count() != types.Count) errors.Add("An ID type is listed twice.");
        if (s.AgentReopenHours is < 0 or > 720) errors.Add("The reopen time for agents must be between 0 and 720 hours (0 = agents cannot reopen).");
        if (s.AgentMaxOffer is { } cap && (cap < 0 || cap > 10_000_000)) errors.Add("The agent offer limit must be between 0 and 1,00,00,000 (leave it empty for no limit).");
        return errors;
    }
}
