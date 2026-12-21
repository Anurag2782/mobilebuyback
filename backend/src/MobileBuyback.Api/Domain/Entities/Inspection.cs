using MobileBuyback.Api.Domain.Enums;

namespace MobileBuyback.Api.Domain.Entities;

/// <summary>
/// The CURRENT answer(s) for a request: starts as a copy of what the customer chose, then the pickup agent or the owner may correct it.
/// The original customer answers always stay untouched in the QuoteSnapshot.
/// </summary>
public class RequestAnswer : BaseEntity
{
    public int BuybackRequestId { get; set; }
    public BuybackRequest? BuybackRequest { get; set; }
    public int ConditionQuestionId { get; set; }
    public int ConditionOptionId { get; set; }
    public string QuestionText { get; set; } = "";
    public string OptionLabel { get; set; } = "";
    public ChangeSource SetBy { get; set; }
    public int? SetByAdminId { get; set; }
    public string SetByName { get; set; } = "";
}

/// <summary>One row each time an answer is changed: what it was, who had set it, what it is now, who changed it and why. Never edited or deleted.</summary>
public class AnswerChangeLog : BaseEntity
{
    public int BuybackRequestId { get; set; }
    public BuybackRequest? BuybackRequest { get; set; }
    public int ConditionQuestionId { get; set; }
    public string QuestionText { get; set; } = "";
    public string PreviousAnswer { get; set; } = "";
    public ChangeSource? PreviousSetBy { get; set; }
    public string? PreviousSetByName { get; set; }
    public string NewAnswer { get; set; } = "";
    public ChangeSource ChangedBy { get; set; }
    public int ChangedByAdminId { get; set; }
    public string ChangedByName { get; set; } = "";
    public string? Reason { get; set; }
}

/// <summary>A photo taken at inspection: of the phone, or of the seller's ID proof. Stored privately like every other photo.</summary>
public class InspectionPhoto : BaseEntity
{
    public int BuybackRequestId { get; set; }
    public BuybackRequest? BuybackRequest { get; set; }
    public EvidenceKind Kind { get; set; }
    public string StoredFileName { get; set; } = "";
    public string OriginalFileName { get; set; } = "";
    public string ContentType { get; set; } = "";
    public long SizeBytes { get; set; }
    public ChangeSource UploadedBy { get; set; }
    public int UploadedByAdminId { get; set; }
    public string UploadedByName { get; set; } = "";
}

/// <summary>One row, edited by the owner: what an inspection must contain before it can be completed.</summary>
public class InspectionSettings : BaseEntity
{
    public bool RequirePhonePhotos { get; set; } = true;
    public int MinPhonePhotos { get; set; } = 2;
    public int MaxPhonePhotos { get; set; } = 8;
    public bool RequireIdType { get; set; } = true;
    public bool RequireIdNumber { get; set; } = true;
    public bool RequireIdPhoto { get; set; } = true;
    public int MaxIdPhotos { get; set; } = 2;
    /// <summary>true: the pickup agent can also make the offer, take the payment and complete the purchase at the door.</summary>
    public bool AgentCanBuy { get; set; } = true;
    /// <summary>The most an agent may offer on their own (null = no limit). Above it the agent must call the owner.</summary>
    public decimal? AgentMaxOffer { get; set; }
    /// <summary>How long after "customer said no" an agent may reopen the offer (0 = agents cannot; the owner always can).</summary>
    public int AgentReopenHours { get; set; } = 24;
    /// <summary>ID types the agent can choose, separated by "|".</summary>
    public string IdTypes { get; set; } = "Aadhaar|Driving licence|Voter ID|PAN|Passport|Other";
}
