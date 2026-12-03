using MobileBuyback.Api.Domain.Enums;

namespace MobileBuyback.Api.Domain.Entities;

public class BuybackRequest : BaseEntity
{
    public string Reference { get; set; } = "";          // e.g. MB-2026-7KQ4XD
    public string CustomerName { get; set; } = "";
    public string CustomerMobile { get; set; } = "";
    public string City { get; set; } = "";
    public int DeviceVariantId { get; set; }
    public DeviceVariant? DeviceVariant { get; set; }

    /// <summary>Indicative estimate shown to the customer. Copied from the quote snapshot; never edited.</summary>
    public decimal EstimatedAmount { get; set; }
    public RequestStatus Status { get; set; } = RequestStatus.New;

    public DateTime ConsentAcceptedAt { get; set; }
    public string ConsentVersion { get; set; } = "";
    /// <summary>SHA-256 of the random token given to the customer for status checks.</summary>
    public string StatusTokenHash { get; set; } = "";

    public string? InternalNotes { get; set; }
    public decimal? FinalOfferAmount { get; set; }
    public string? FinalOfferReason { get; set; }
    public DateTime? FinalOfferAt { get; set; }
    public int? FinalOfferByAdminId { get; set; }

    public QuoteSnapshot? QuoteSnapshot { get; set; }
    public PickupBooking? PickupBooking { get; set; }
    public List<RequestPhoto> Photos { get; set; } = new();
    public List<RequestStatusHistory> StatusHistory { get; set; } = new();
    public List<PaymentRecord> Payments { get; set; } = new();
}

/// <summary>Frozen copy of everything the calculator used. Never updated after creation.</summary>
public class QuoteSnapshot : BaseEntity
{
    public int BuybackRequestId { get; set; }
    public BuybackRequest? BuybackRequest { get; set; }

    public string BrandName { get; set; } = "";
    public string ModelName { get; set; } = "";
    public int RamGb { get; set; }
    public int StorageGb { get; set; }

    public decimal BaseValue { get; set; }
    public decimal TotalDeductions { get; set; }
    public decimal TotalBonuses { get; set; }
    public decimal FinalEstimate { get; set; }
    public QuoteOutcome Outcome { get; set; }
    public int PricingVersion { get; set; }
    public DateTime CalculatedAt { get; set; }

    /// <summary>JSON (jsonb): every question/option the customer selected, with labels as shown at the time.</summary>
    public string AnswersJson { get; set; } = "[]";
    /// <summary>JSON (jsonb): every applied rule with its computed amount.</summary>
    public string AppliedRulesJson { get; set; } = "[]";
    /// <summary>JSON (jsonb): warnings such as "manual inspection required".</summary>
    public string WarningsJson { get; set; } = "[]";
}

public class RequestPhoto : BaseEntity
{
    public int BuybackRequestId { get; set; }
    public BuybackRequest? BuybackRequest { get; set; }
    /// <summary>Random file name on disk (never the customer's original name).</summary>
    public string StoredFileName { get; set; } = "";
    public string OriginalFileName { get; set; } = "";
    public string ContentType { get; set; } = "";
    public long SizeBytes { get; set; }
}

public class RequestStatusHistory : BaseEntity
{
    public int BuybackRequestId { get; set; }
    public BuybackRequest? BuybackRequest { get; set; }
    public RequestStatus? FromStatus { get; set; }
    public RequestStatus ToStatus { get; set; }
    public string? Note { get; set; }
    /// <summary>Null when the change was made by the system (e.g. request created).</summary>
    public int? ChangedByAdminId { get; set; }
}

public class PaymentRecord : BaseEntity
{
    public int BuybackRequestId { get; set; }
    public BuybackRequest? BuybackRequest { get; set; }
    public decimal Amount { get; set; }
    public PaymentMethod Method { get; set; }
    public string? PaymentReference { get; set; }   // UPI ref / bank UTR / receipt no.
    public DateTime PaidAt { get; set; }
    public string? Notes { get; set; }
    public int RecordedByAdminId { get; set; }
}
