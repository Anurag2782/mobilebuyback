namespace MobileBuyback.Api.Domain.Entities;

/// <summary>
/// The purchase bill / buyback receipt, issued once when a request is Completed. All values are copied into DataJson at that moment,
/// so later edits to prices, names or answers never change a bill that was already given to the customer.
/// </summary>
public class Invoice : BaseEntity
{
    public int BuybackRequestId { get; set; }
    public BuybackRequest? BuybackRequest { get; set; }
    /// <summary>e.g. MB/2026-27/00001. Sequential inside each Indian financial year (April to March).</summary>
    public string Number { get; set; } = "";
    public string FinancialYear { get; set; } = "";
    public int Sequence { get; set; }
    public DateTime IssuedAt { get; set; }
    public decimal Amount { get; set; }
    public string DataJson { get; set; } = "{}";
    /// <summary>SHA-256 of the secret in the link emailed to the customer. Re-sending the bill makes a new link and invalidates the old one.</summary>
    public string AccessTokenHash { get; set; } = "";
    public DateTime? EmailedAt { get; set; }
    public string? EmailedTo { get; set; }
    public string? EmailError { get; set; }
}

/// <summary>A short-lived 6-digit code sent by email so a customer can find a forgotten reference number.</summary>
public class RecoveryCode : BaseEntity
{
    public string Mobile { get; set; } = "";
    /// <summary>The address this code was emailed to. It only shows requests that were made with this address.</summary>
    public string Email { get; set; } = "";
    public string CodeHash { get; set; } = "";
    public DateTime ExpiresAt { get; set; }
    public int Attempts { get; set; }
    public DateTime? UsedAt { get; set; }
}
