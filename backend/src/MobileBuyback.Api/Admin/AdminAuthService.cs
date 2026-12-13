using Microsoft.EntityFrameworkCore;
using MobileBuyback.Api.Auth;
using MobileBuyback.Api.Common;
using MobileBuyback.Api.Data;
using MobileBuyback.Api.Dtos;

namespace MobileBuyback.Api.Admin;

public class AdminAuthService(AppDbContext db, AdminPasswordHasher hasher, JwtTokenService tokens, TimeProvider time,
    ILogger<AdminAuthService> logger)
{
    private static ApiException BadLogin() =>
        new(401, "Login failed", "Invalid email or password, or the account is temporarily locked.");

    public async Task<LoginResponse> LoginAsync(string email, string password, CancellationToken ct)
    {
        var now = time.GetUtcNow().UtcDateTime;
        var normalized = email.Trim().ToLowerInvariant();
        var admin = await db.AdminUsers.FirstOrDefaultAsync(a => a.NormalizedEmail == normalized && a.IsActive, ct);

        if (admin is null) { hasher.BurnTime(password); throw BadLogin(); }       // same timing as a real check
        if (LockoutPolicy.IsLocked(admin.LockedUntil, now)) { hasher.BurnTime(password); throw BadLogin(); }

        if (!hasher.Verify(admin, password))
        {
            (admin.FailedLoginCount, admin.LockedUntil) = LockoutPolicy.RegisterFailure(admin.FailedLoginCount, now);
            await db.SaveChangesAsync(ct);
            logger.LogWarning("Failed admin login for admin id {AdminId} (locked: {Locked})", admin.Id, admin.LockedUntil is not null);
            throw BadLogin();
        }

        admin.FailedLoginCount = 0;
        admin.LockedUntil = null;
        admin.LastLoginAt = now;
        await db.SaveChangesAsync(ct);

        var (token, expires) = tokens.CreateToken(admin);
        return new LoginResponse(token, expires, admin.Email, admin.DisplayName, admin.Role);
    }

    public async Task<AdminProfile> GetProfileAsync(int adminId, CancellationToken ct)
    {
        var admin = await db.AdminUsers.AsNoTracking().FirstOrDefaultAsync(a => a.Id == adminId && a.IsActive, ct)
            ?? throw new ApiException(401, "Unauthorized", "Please log in again.");
        return new AdminProfile(admin.Id, admin.Email, admin.DisplayName, admin.Role);
    }

    /// <summary>Real, server-side logout: all tokens issued so far for this admin stop working.</summary>
    public async Task LogoutAsync(int adminId, CancellationToken ct)
    {
        var admin = await db.AdminUsers.FirstOrDefaultAsync(a => a.Id == adminId, ct);
        if (admin is null) return;
        admin.TokenVersion++;
        await db.SaveChangesAsync(ct);
    }

    public async Task<LoginResponse> ChangePasswordAsync(int adminId, string current, string next, CancellationToken ct)
    {
        var admin = await db.AdminUsers.FirstOrDefaultAsync(a => a.Id == adminId && a.IsActive, ct)
            ?? throw new ApiException(401, "Unauthorized", "Please log in again.");
        if (!hasher.Verify(admin, current)) throw ApiException.Validation("currentPassword", "Current password is incorrect.");
        var problems = PasswordPolicy.Validate(next);
        if (current == next) problems.Add("New password must be different from the current one.");
        if (problems.Count > 0) throw ApiException.Validation("newPassword", problems.ToArray());
        admin.PasswordHash = hasher.Hash(admin, next);
        admin.TokenVersion++;                       // signs out every other session...
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Admin id {AdminId} changed their password", admin.Id);
        var (token, expires) = tokens.CreateToken(admin);   // ...and gives this one a fresh token
        return new LoginResponse(token, expires, admin.Email, admin.DisplayName, admin.Role);
    }

    /// <summary>
    /// Command-line password reset (<c>--reset-admin-password &lt;email&gt;</c> with env NEW_ADMIN_PASSWORD). There is deliberately no web endpoint.
    /// Sets the new password, unlocks the account and signs out every old session. Returns a plain message for the console.
    /// </summary>
    public async Task<(bool Ok, string Message)> ResetPasswordAsync(string email, string newPassword, CancellationToken ct)
    {
        var normalized = (email ?? "").Trim().ToLowerInvariant();
        if (normalized.Length == 0) return (false, "Usage: --reset-admin-password <email>   (set the new password in the NEW_ADMIN_PASSWORD environment variable)");
        var problems = PasswordPolicy.Validate(newPassword);
        if (problems.Count > 0) return (false, "The new password was not accepted: " + string.Join(" ", problems));

        var admin = await db.AdminUsers.FirstOrDefaultAsync(a => a.NormalizedEmail == normalized, ct);
        if (admin is null) return (false, "No account with that email address was found.");

        admin.PasswordHash = hasher.Hash(admin, newPassword);
        admin.FailedLoginCount = 0;
        admin.LockedUntil = null;
        admin.TokenVersion++;                       // every old session stops working
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Password reset from the command line for account id {AdminId}", admin.Id);
        return (true, $"Password changed for {admin.Email}. The account is unlocked and all old sessions were signed out." +
            (admin.IsActive ? "" : " Note: this account is switched off, so it still cannot log in."));
    }
}