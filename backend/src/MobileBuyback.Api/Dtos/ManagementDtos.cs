using System.ComponentModel.DataAnnotations;
using MobileBuyback.Api.Domain.Enums;

namespace MobileBuyback.Api.Dtos;

// ----- Catalogue -----
public record BrandAdminDto(int Id, string Name, string Slug, bool IsActive, int SortOrder, int ModelCount, string? ImageUrl);
public class SaveBrandRequest
{
    [Required, MaxLength(100)] public string Name { get; set; } = "";
    public bool IsActive { get; set; } = true;
    [Range(0, 10000)] public int SortOrder { get; set; }
}

public record DeviceAdminDto(int Id, int BrandId, string BrandName, string Name, string Slug, int? ReleaseYear, string? Description, bool IsActive, int VariantCount, string? ImageUrl);
public class SaveDeviceRequest
{
    [Range(1, int.MaxValue)] public int BrandId { get; set; }
    [Required, MaxLength(150)] public string Name { get; set; } = "";
    public int? ReleaseYear { get; set; }
    [MaxLength(1000)] public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
}

public record VariantAdminDto(int Id, int DeviceModelId, string ModelName, string BrandName, int RamGb, int StorageGb,
    decimal BaseBuybackValue, DateTime BaseValueUpdatedAt, bool IsActive);
public class SaveVariantRequest
{
    [Range(1, int.MaxValue)] public int DeviceModelId { get; set; }
    public int RamGb { get; set; }
    public int StorageGb { get; set; }
    public decimal BaseBuybackValue { get; set; }
    public bool IsActive { get; set; } = true;
}

// ----- Questionnaire -----
public record OptionAdminDto(int Id, int QuestionId, string Code, string Label, string? Description, bool IsActive, int SortOrder, int RuleCount);
public record QuestionAdminDto(int Id, string Code, string Text, string? HelpText, QuestionCategory Category, SelectionType SelectionType,
    bool IsRequired, bool IsActive, int SortOrder, IReadOnlyList<OptionAdminDto> Options, int? ShowWhenOptionId, string? ModelKeywords);
public class SaveQuestionRequest
{
    [Required, MaxLength(300)] public string Text { get; set; } = "";
    [MaxLength(500)] public string? HelpText { get; set; }
    public QuestionCategory Category { get; set; } = QuestionCategory.Other;
    public SelectionType SelectionType { get; set; } = SelectionType.Single;
    public bool IsRequired { get; set; } = true;
    public int? ShowWhenOptionId { get; set; }
    [System.ComponentModel.DataAnnotations.MaxLength(200)] public string? ModelKeywords { get; set; }
    public bool IsActive { get; set; } = true;
    [Range(0, 10000)] public int SortOrder { get; set; }
}
public class SaveOptionRequest
{
    [Required, MaxLength(200)] public string Label { get; set; } = "";
    [MaxLength(500)] public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
    [Range(0, 10000)] public int SortOrder { get; set; }
}

// ----- Pricing -----
public record PricingRuleAdminDto(int Id, int ConditionOptionId, string OptionLabel, string QuestionText, int? DeviceModelId, string? DeviceModelName,
    string Name, RuleKind Kind, ValueKind ValueKind, decimal Value, string? OverlapGroup, int? RequiresConditionOptionId, string? RequiresLabel,
    string? CustomerMessage, bool IsActive, DateTime EffectiveFrom, DateTime? EffectiveTo, DateTime UpdatedAt);

public class SavePricingRuleRequest
{
    [Range(1, int.MaxValue)] public int ConditionOptionId { get; set; }
    public int? DeviceModelId { get; set; }
    [Required, MaxLength(150)] public string Name { get; set; } = "";
    public RuleKind Kind { get; set; }
    public ValueKind ValueKind { get; set; }
    public decimal Value { get; set; }
    [MaxLength(50)] public string? OverlapGroup { get; set; }
    public int? RequiresConditionOptionId { get; set; }
    [MaxLength(500)] public string? CustomerMessage { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime? EffectiveFrom { get; set; }
    public DateTime? EffectiveTo { get; set; }
}

public record PricingSettingsDto(decimal MaxDeductionPercent, decimal? MaxDeductionAmount, decimal MaxBonusPercent, decimal? MaxBonusAmount,
    decimal MinimumEstimateAmount, bool PercentageBonusesEnabled, int PricingVersion, string Disclaimer);
public class SavePricingSettingsRequest
{
    public decimal MaxDeductionPercent { get; set; }
    public decimal? MaxDeductionAmount { get; set; }
    public decimal MaxBonusPercent { get; set; }
    public decimal? MaxBonusAmount { get; set; }
    public decimal MinimumEstimateAmount { get; set; }
    public bool PercentageBonusesEnabled { get; set; }
    [Required, MaxLength(1000)] public string Disclaimer { get; set; } = "";
}

public record PricingAuditDto(int Id, int? PricingRuleId, string Action, int? ChangedByAdminId, DateTime At,
    string? BeforeJson, string? AfterJson, int PricingVersionAfter);
