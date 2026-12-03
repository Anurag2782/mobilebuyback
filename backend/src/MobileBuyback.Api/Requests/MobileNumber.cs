using System.Text.RegularExpressions;

namespace MobileBuyback.Api.Requests;

/// <summary>Indian mobile numbers: 10 digits starting 6-9. Accepts +91 / 91 / 0 prefixes and spaces or dashes.</summary>
public static partial class MobileNumber
{
    public static bool TryNormalize(string? input, out string normalized)
    {
        normalized = "";
        if (string.IsNullOrWhiteSpace(input)) return false;
        var digits = NonDigits().Replace(input, "");
        if (digits.Length == 12 && digits.StartsWith("91")) digits = digits[2..];
        else if (digits.Length == 11 && digits.StartsWith('0')) digits = digits[1..];
        if (!IndianMobile().IsMatch(digits)) return false;
        normalized = digits;
        return true;
    }

    [GeneratedRegex("[^0-9]")] private static partial Regex NonDigits();
    [GeneratedRegex("^[6-9][0-9]{9}$")] private static partial Regex IndianMobile();
}
