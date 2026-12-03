namespace MobileBuyback.Api.Auth;

public class JwtOptions
{
    public const string SectionName = "Jwt";
    public string Issuer { get; set; } = "mobilebuyback";
    public string Audience { get; set; } = "mobilebuyback-admin";
    /// <summary>Secret key. MUST come from an environment variable (Jwt__SigningKey) in production.</summary>
    public string SigningKey { get; set; } = "";
    public int ExpiryMinutes { get; set; } = 60;
}
