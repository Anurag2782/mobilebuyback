namespace MobileBuyback.Api.Domain.Entities;

public class AdminUser : BaseEntity
{
    public string Email { get; set; } = "";
    /// <summary>Lower-case email, used for the unique index and login lookup.</summary>
    public string NormalizedEmail { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public bool IsActive { get; set; } = true;
    /// <summary>Increased on logout and password change. Every login token carries the value it was issued with,
    /// so older tokens stop working immediately.</summary>
    public int TokenVersion { get; set; } = 1;
    public DateTime? LastLoginAt { get; set; }
    public int FailedLoginCount { get; set; }
    public DateTime? LockedUntil { get; set; }
}
