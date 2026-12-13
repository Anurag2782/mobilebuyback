using System.Security.Cryptography;
using System.Text;

namespace MobileBuyback.Api.Notifications;

/// <summary>Rules and helpers for the 6-digit recovery code. Pure logic, easy to test.</summary>
public static class RecoveryRules
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);
    public static readonly TimeSpan Cooldown = TimeSpan.FromSeconds(60);
    public const int MaxCodesPerHour = 5;
    public const int MaxWrongAttempts = 5;

    public static string NewCode() => RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");

    /// <summary>The mobile number is part of the hash, so the same code for two numbers never looks the same in the database.</summary>
    public static string Hash(string mobile, string code) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{mobile}:{code}"))).ToLowerInvariant();

    public static bool Matches(string mobile, string code, string storedHash) =>
        CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(Hash(mobile, code.Trim())), Encoding.UTF8.GetBytes(storedHash));

    /// <summary>May we send another code to this mobile now? (Silent refusal: the caller always answers the same way.)</summary>
    public static bool CanSend(int codesInLastHour, DateTime? lastSentUtc, DateTime nowUtc) =>
        codesInLastHour < MaxCodesPerHour && (lastSentUtc is null || nowUtc - lastSentUtc.Value >= Cooldown);

    public static bool IsUsable(DateTime expiresAtUtc, DateTime? usedAtUtc, int attempts, DateTime nowUtc) =>
        usedAtUtc is null && attempts < MaxWrongAttempts && nowUtc < expiresAtUtc;
}
