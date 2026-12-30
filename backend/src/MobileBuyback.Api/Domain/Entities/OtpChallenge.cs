using MobileBuyback.Api.Domain.Enums;

namespace MobileBuyback.Api.Domain.Entities;

/// <summary>A one-time code sent to the customer. Only its hash is stored.</summary>
public class OtpChallenge : BaseEntity
{
    public int BuybackRequestId { get; set; }
    public OtpPurpose Purpose { get; set; }
    public string CodeHash { get; set; } = "";
    public DateTime ExpiresAt { get; set; }
    public int Attempts { get; set; }
    public DateTime? VerifiedAt { get; set; }
    /// <summary>For payment codes: the amount the customer confirmed.</summary>
    public decimal? Amount { get; set; }
    public int SentByAdminId { get; set; }
}
