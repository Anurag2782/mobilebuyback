using System.ComponentModel.DataAnnotations;
using MobileBuyback.Api.Domain.Enums;

namespace MobileBuyback.Api.Dtos;

public record InspectionOptionDto(int Id, string Label);

public record InspectionQuestionDto(
    int Id, string Text, string? HelpText, SelectionType SelectionType, bool IsRequired,
    IReadOnlyList<InspectionOptionDto> Options,
    IReadOnlyList<int> SelectedOptionIds, ChangeSource? SetBy, string? SetByName,
    IReadOnlyList<int> CustomerOptionIds, int? ShowWhenOptionId);

public record AnswerChangeDto(int Id, string Question, string PreviousAnswer, ChangeSource? PreviousSetBy, string? PreviousSetByName,
    string NewAnswer, ChangeSource ChangedBy, string ChangedByName, string? Reason, DateTime At);

/// <summary>Only filled for the owner. Pickup agents never see prices.</summary>
public record InspectionPreviewDto(decimal? Estimate, QuoteOutcome Outcome, decimal BaseValue, decimal TotalDeductions, decimal TotalBonuses,
    decimal OriginalEstimate, IReadOnlyList<string> Warnings);

/// <summary>What the owner requires before an inspection can be completed (also sent to the agent so the screen can say what is missing).</summary>
public record InspectionRequirementsDto(bool PhonePhotosRequired, int MinPhonePhotos, int MaxPhonePhotos,
    bool IdTypeRequired, bool IdNumberRequired, bool IdPhotoRequired, int MaxIdPhotos, IReadOnlyList<string> IdTypes,
    bool AgentCanBuy, decimal? AgentMaxOffer, int AgentReopenHours);

public record EvidencePhotoDto(int Id, EvidenceKind Kind, string FileName, long SizeBytes, ChangeSource UploadedBy, string UploadedByName, DateTime At);

public record InspectionEvidenceDto(InspectionRequirementsDto Requirements, IReadOnlyList<EvidencePhotoDto> PhonePhotos, IReadOnlyList<EvidencePhotoDto> IdPhotos,
    string? IdType, string? IdNumber, string? IdRecordedByName, DateTime? IdRecordedAt);

public record InspectionDto(int RequestId, string Reference, RequestStatus RequestStatus, bool CanEdit,
    IReadOnlyList<InspectionQuestionDto> Questions, IReadOnlyList<string> MissingRequired,
    DateTime? CompletedAt, string? CompletedByName, IReadOnlyList<AnswerChangeDto> Changes, InspectionPreviewDto? Preview,
    InspectionEvidenceDto Evidence, bool CanEditId);

public class AnswerInput
{
    [Range(1, int.MaxValue)] public int QuestionId { get; set; }
    /// <summary>The full set of chosen options for this question. Empty = no answer.</summary>
    [Required] public List<int> OptionIds { get; set; } = new();
}

public class SaveInspectionRequest
{
    [Required] public List<AnswerInput> Answers { get; set; } = new();
    [MaxLength(500)] public string? Reason { get; set; }
}

public class SaveIdentityRequest
{
    [MaxLength(40)] public string? IdType { get; set; }
    [MaxLength(40)] public string? IdNumber { get; set; }
}

public class SaveInspectionSettingsRequest
{
    public bool PhonePhotosRequired { get; set; }
    [Range(0, 12)] public int MinPhonePhotos { get; set; }
    [Range(1, 12)] public int MaxPhonePhotos { get; set; }
    public bool IdTypeRequired { get; set; }
    public bool IdNumberRequired { get; set; }
    public bool IdPhotoRequired { get; set; }
    [Range(1, 4)] public int MaxIdPhotos { get; set; }
    [Required] public List<string> IdTypes { get; set; } = new();
    public bool AgentCanBuy { get; set; } = true;
    [Range(0, 10000000)] public decimal? AgentMaxOffer { get; set; }
    [Range(0, 720)] public int AgentReopenHours { get; set; } = 24;
}
