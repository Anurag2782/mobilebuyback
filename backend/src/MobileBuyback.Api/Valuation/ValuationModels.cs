using MobileBuyback.Api.Domain.Enums;

namespace MobileBuyback.Api.Valuation;

// Plain, immutable data types used by the calculator. They contain NO database or web types,
// so the calculator is deterministic and easy to test.

/// <summary>One answer the customer selected (labels are kept so snapshots stay readable later).</summary>
public record SelectedOption(int OptionId, string QuestionCode, string QuestionText, string OptionCode, string OptionLabel);

/// <summary>A pricing rule as the calculator sees it (copied from the PricingRules table).</summary>
public record RuleDefinition(
    int Id,
    int ConditionOptionId,
    int? DeviceModelId,
    string Name,
    RuleKind Kind,
    ValueKind ValueKind,
    decimal Value,
    string? OverlapGroup,
    int? RequiresConditionOptionId,
    string? CustomerMessage,
    bool IsActive,
    DateTime EffectiveFrom,
    DateTime? EffectiveTo);

/// <summary>Global limits (copied from the PricingSettings row).</summary>
public record ValuationSettings(
    decimal MaxDeductionPercent,
    decimal? MaxDeductionAmount,
    decimal MaxBonusPercent,
    decimal? MaxBonusAmount,
    decimal MinimumEstimateAmount,
    bool PercentageBonusesEnabled,
    int PricingVersion,
    string Disclaimer);

public record ValuationRequest(
    decimal BaseValue,
    int DeviceModelId,
    IReadOnlyCollection<SelectedOption> SelectedOptions,
    DateTime CalculatedAtUtc);

/// <summary>One rule's effect. Applied=false means the rule matched but was not charged (e.g. overlap).</summary>
public record AppliedRuleLine(
    int RuleId,
    string RuleName,
    RuleKind Kind,
    ValueKind ValueKind,
    decimal RuleValue,
    decimal Amount,
    bool Applied,
    string? Note);

public record ValuationResult(
    QuoteOutcome Outcome,
    decimal BaseValue,
    decimal TotalDeductions,
    decimal TotalBonuses,
    /// <summary>Null when the device is ineligible (we never show an ineligible phone as a Rs 0 quote).</summary>
    decimal? FinalEstimate,
    IReadOnlyList<AppliedRuleLine> Lines,
    IReadOnlyList<string> Warnings,
    IReadOnlyList<string> IneligibleReasons,
    bool DeductionCapApplied,
    bool BonusCapApplied,
    bool MinimumFloorApplied,
    int PricingVersion,
    DateTime CalculatedAtUtc,
    string Disclaimer);
