using System.Net.Mail;

namespace MobileBuyback.Api.Notifications;

public static class EmailAddress
{
    /// <summary>Trims, lower-cases and checks the basic shape (name@domain.tld). Display names like "A &lt;a@b.c&gt;" are refused.</summary>
    public static bool TryNormalize(string? input, out string email)
    {
        email = "";
        var s = (input ?? "").Trim();
        if (s.Length is < 6 or > 200 || s.Contains(' ') || s.Contains(',') || s.Contains(';')) return false;
        if (!MailAddress.TryCreate(s, out var m) || m.Address != s || m.DisplayName.Length > 0) return false;
        var at = s.LastIndexOf('@');
        var domain = s[(at + 1)..];
        if (at < 1 || !domain.Contains('.') || domain.StartsWith('.') || domain.EndsWith('.')) return false;
        email = s.ToLowerInvariant();
        return true;
    }
}
