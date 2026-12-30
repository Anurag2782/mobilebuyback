using System.ComponentModel.DataAnnotations;
using MobileBuyback.Api.Domain.Enums;

namespace MobileBuyback.Api.Dtos;

public record BrandDto(int Id, string Name, string Slug, string? ImageUrl);
public record DeviceDto(int Id, int BrandId, string BrandName, string Name, string Slug, int? ReleaseYear, string? Description, string? ImageUrl);
public record VariantDto(int Id, int RamGb, int StorageGb, string Label);
public record OptionDto(int Id, string Code, string Label, string? Description);
public record QuestionDto(int Id, string Code, string Text, string? HelpText, QuestionCategory Category,
    SelectionType SelectionType, bool IsRequired, IReadOnlyList<OptionDto> Options, int? ShowWhenOptionId, string? ModelKeywords);

public class CalculateQuoteRequest
{
    [Range(1, int.MaxValue)] public int VariantId { get; set; }
    [Required, MaxLength(60)] public List<int> OptionIds { get; set; } = new();
}

public record QuoteLineDto(string Question, string Label, decimal Amount);

public record QuoteResponse(
    int VariantId, string Brand, string Model, int RamGb, int StorageGb,
    QuoteOutcome Outcome, decimal BaseValue,
    IReadOnlyList<QuoteLineDto> Deductions, IReadOnlyList<QuoteLineDto> Bonuses,
    decimal TotalDeductions, decimal TotalBonuses, decimal? EstimatedValue,
    IReadOnlyList<string> Warnings, IReadOnlyList<string> IneligibleReasons,
    bool DeductionCapApplied, bool BonusCapApplied, string Disclaimer);

/// <summary>JSON sent in the "payload" part of the multipart submission.</summary>
public class SubmitRequestPayload
{
    [Required, StringLength(100, MinimumLength = 2)] public string CustomerName { get; set; } = "";
    [Required, StringLength(20)] public string Mobile { get; set; } = "";
    [Required, StringLength(100, MinimumLength = 2)] public string City { get; set; } = "";
    /// <summary>Optional. When given, the reference number and the bill are emailed here.</summary>
    [StringLength(200)] public string? Email { get; set; }
    /// <summary>Optional: how the customer would like to be paid.</summary>
    public SavePayeeRequest? Payee { get; set; }
    [Range(1, int.MaxValue)] public int VariantId { get; set; }
    [Required, MaxLength(60)] public List<int> OptionIds { get; set; } = new();
    /// <summary>The estimate the customer saw. If the server now calculates something else we ask them to review it.</summary>
    public decimal? ExpectedEstimate { get; set; }
    public bool ConsentAccepted { get; set; }
    /// <summary>Only when the customer chooses home pickup instead of visiting the store.</summary>
    public PickupRequestDto? Pickup { get; set; }
}

public record SubmissionResponse(
    string Reference, string StatusToken, string Device, decimal EstimatedValue, QuoteOutcome Outcome,
    IReadOnlyList<string> Warnings, string Disclaimer, string NextSteps,
    string ShopName, string ShopPhone, string ShopAddress, PickupSummaryDto? Pickup);

public class TrackRequest
{
    [Required, StringLength(20)] public string Reference { get; set; } = "";
    [Required, StringLength(20)] public string Mobile { get; set; } = "";
}

public record PickupTrackingDto(PickupStatus Status, string When, string AddressLine, string Pincode);

/// <summary>Everything the customer may see about their own request. No internal notes, no admin details.</summary>
public record TrackingResponse(
    string Reference, string Device, RequestStatus Status, string StatusTitle, string StatusMessage,
    decimal EstimatedAmount, decimal? FinalOfferAmount, string? FinalOfferReason, decimal TotalPaid, DateTime CreatedAt,
    IReadOnlyList<MobileBuyback.Api.Requests.TrackingStep> Steps, PickupTrackingDto? Pickup,
    string ShopName, string ShopPhone, string ShopAddress, IReadOnlyList<StaffProfileDto> People);

public record RequestStatusResponse(string Reference, string Device, RequestStatus Status, decimal EstimatedValue, decimal? FinalOfferAmount);

public record SiteConfigDto(MobileBuyback.Api.Domain.Enums.CatalogueImageMode ImageMode);
public record SiteSettingsDto(MobileBuyback.Api.Domain.Enums.CatalogueImageMode ImageMode);
public record CatalogueImageDto(string? ImageUrl);
