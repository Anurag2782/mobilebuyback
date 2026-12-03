using System.Security.Cryptography;
using System.Text;

namespace MobileBuyback.Api.Requests;

/// <summary>Cryptographically random references and tokens (never use System.Random for these).</summary>
public static class SecureTokens
{
    // No 0/O/1/I/L so references are easy to read out over the phone.
    private const string Alphabet = "23456789ABCDEFGHJKMNPQRSTUVWXYZ";

    /// <summary>e.g. MB-2026-7KQ4XD</summary>
    public static string NewReference(DateTime utcNow)
    {
        var chars = new char[6];
        for (var i = 0; i < chars.Length; i++) chars[i] = Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)];
        return $"MB-{utcNow.Year}-{new string(chars)}";
    }

    /// <summary>Random token given to the customer once (URL-safe, 192 bits).</summary>
    public static string NewStatusToken() =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(24)).Replace('+', '-').Replace('/', '_').TrimEnd('=');

    /// <summary>We store only the SHA-256 hash (64 hex chars) of the token.</summary>
    public static string Hash(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token))).ToLowerInvariant();

    public static bool HashMatches(string token, string storedHash) =>
        CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(Hash(token)), Encoding.UTF8.GetBytes(storedHash));
}
