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
        return new LoginResponse(token, expires, admin.Email, admin.DisplayName);
    }

    /// <summary>
    /// Forgotten password: sets a new password for an admin, unlocks the account and signs out every old session.
    /// Only reachable from the server command line (never from the website), so only someone with server access can use it.
    /// </summary>
    public async Task<(bool Ok, string Message)> ResetPasswordAsync(string email, string newPassword, CancellationToken ct)
    {
        var problems = PasswordPolicy.Validate(newPassword);
        if (problems.Count > 0) return (false, "ERROR: " + string.Join(" ", problems));
        var normalized = (email ?? "").Trim().ToLowerInvariant();
        var admin = await db.AdminUsers.FirstOrDefaultAsync(a => a.NormalizedEmail == normalized, ct);
        if (admin is null) return (false, $"ERROR: no admin with the email '{email}' exists.");
        admin.PasswordHash = hasher.Hash(admin, newPassword);
        admin.FailedLoginCount = 0; admin.LockedUntil = null; admin.IsActive = true; admin.TokenVersion++;
        await db.SaveChangesAsync(ct);
        logger.LogWarning("Password for admin id {AdminId} was reset from the server command line", admin.Id);
        return (true, $"OK: the password for {admin.Email} was changed. All old sessions were signed out.");
    }

    public async Task<AdminProfile> GetProfileAsync(int adminId, CancellationToken ct)
    {
        var admin = await db.AdminUsers.AsNoTracking().FirstOrDefaultAsync(a => a.Id == adminId && a.IsActive, ct)
            ?? throw new ApiException(401, "Unauthorized", "Please log in again.");
        return new AdminProfile(admin.Id, admin.Email, admin.DisplayName);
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
        return new LoginResponse(token, expires, admin.Email, admin.DisplayName);
    }
}
