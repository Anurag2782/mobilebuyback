using Microsoft.AspNetCore.Identity;
using MobileBuyback.Api.Domain.Entities;

namespace MobileBuyback.Api.Auth;

/// <summary>
/// Hashes passwords with ASP.NET Core's built-in PBKDF2 hasher (random salt per password, versioned format).
/// We never store or log plain-text passwords.
/// </summary>
public class AdminPasswordHasher
{
    private readonly PasswordHasher<AdminUser> _hasher = new();
    private readonly AdminUser _dummyUser = new();
    private readonly string _dummyHash;

    public AdminPasswordHasher() => _dummyHash = _hasher.HashPassword(_dummyUser, Guid.NewGuid().ToString("N"));

    /// <summary>
    /// Does the same amount of work as a real check. Used when the email does not exist, so response time
    /// does not reveal whether an account exists.
    /// </summary>
    public void BurnTime(string password) => _hasher.VerifyHashedPassword(_dummyUser, _dummyHash, password);

    public string Hash(AdminUser user, string password) => _hasher.HashPassword(user, password);

    public bool Verify(AdminUser user, string password)
    {
        var result = _hasher.VerifyHashedPassword(user, user.PasswordHash, password);
        return result is PasswordVerificationResult.Success or PasswordVerificationResult.SuccessRehashNeeded;
    }
}
