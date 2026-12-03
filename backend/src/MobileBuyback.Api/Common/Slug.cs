using System.Text.RegularExpressions;

namespace MobileBuyback.Api.Common;

public static class Slug
{
    /// <summary>"Galaxy S23 Ultra" -> "galaxy-s23-ultra". Text with no latin letters/digits becomes "item".</summary>
    public static string Make(string text)
    {
        var s = Regex.Replace((text ?? "").Trim().ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-');
        return s.Length == 0 ? "item" : s;
    }

    /// <summary>Same idea with underscores, used for machine codes such as question/option codes.</summary>
    public static string Code(string text) => Make(text).Replace('-', '_');
}
