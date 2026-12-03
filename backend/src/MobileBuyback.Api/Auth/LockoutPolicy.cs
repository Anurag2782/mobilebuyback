namespace MobileBuyback.Api.Auth;

/// <summary>Brute-force protection: 5 wrong passwords lock the account for 15 minutes.</summary>
public static class LockoutPolicy
{
    public const int MaxFailures = 5;
    public static readonly TimeSpan LockDuration = TimeSpan.FromMinutes(15);

    public static bool IsLocked(DateTime? lockedUntil, DateTime nowUtc) => lockedUntil is not null && lockedUntil > nowUtc;

    /// <summary>Returns the new failure count and lock time after one more wrong password.</summary>
    public static (int Failures, DateTime? LockedUntil) RegisterFailure(int currentFailures, DateTime nowUtc)
    {
        var failures = currentFailures + 1;
        return failures >= MaxFailures ? (0, nowUtc + LockDuration) : (failures, null);
    }
}
