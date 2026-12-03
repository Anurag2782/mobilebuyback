using MobileBuyback.Api.Domain.Enums;

namespace MobileBuyback.Api.Admin;

/// <summary>Validation for catalogue edits (brands, models, variants, base buyback values).</summary>
public static class CatalogueRules
{
    public const decimal MaxMoney = 10_000_000m;

    public static List<string> ValidateName(string? name, int maxLength, string label)
    {
        var errors = new List<string>();
        var t = name?.Trim() ?? "";
        if (t.Length == 0) errors.Add($"{label} is required.");
        else if (t.Length > maxLength) errors.Add($"{label} must be at most {maxLength} characters.");
        return errors;
    }

    public static List<string> ValidateReleaseYear(int? year, int currentYear)
    {
        var errors = new List<string>();
        if (year is { } y && (y < 2000 || y > currentYear + 1)) errors.Add($"Release year must be between 2000 and {currentYear + 1}.");
        return errors;
    }

    public static List<string> ValidateVariant(int ramGb, int storageGb, decimal baseValue)
    {
        var errors = new List<string>();
        if (ramGb is < 1 or > 64) errors.Add("RAM must be between 1 and 64 GB.");
        if (storageGb is < 4 or > 4096) errors.Add("Storage must be between 4 and 4096 GB.");
        if (baseValue < 0 || baseValue > MaxMoney) errors.Add("The base buyback value must be between 0 and 1,00,00,000.");
        if (decimal.Round(baseValue, 2) != baseValue) errors.Add("The base buyback value can have at most 2 decimal places.");
        return errors;
    }
}

public record NormalizedRule(ValueKind ValueKind, decimal Value, string? OverlapGroup);

/// <summary>Validation for pricing rules, limits and questionnaire text.</summary>
public static class PricingManagementRules
{
    public static List<string> ValidateRule(string? name, RuleKind kind, ValueKind valueKind, decimal value, string? overlapGroup,
        string? customerMessage, DateTime effectiveFrom, DateTime? effectiveTo)
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(name)) errors.Add("A rule name is required.");
        else if (name.Trim().Length > 150) errors.Add("The rule name must be at most 150 characters.");

        if (kind is RuleKind.Deduction or RuleKind.Bonus)
        {
            if (value <= 0) errors.Add("The value must be more than zero.");
            if (valueKind == ValueKind.Percentage && value > 100) errors.Add("A percentage cannot be more than 100.");
            if (valueKind == ValueKind.Fixed && value > CatalogueRules.MaxMoney) errors.Add("The amount is too large.");
            if (decimal.Round(value, 2) != value) errors.Add("The value can have at most 2 decimal places.");
            if (overlapGroup is { Length: > 50 }) errors.Add("The overlap group name must be at most 50 characters.");
        }
        else if (string.IsNullOrWhiteSpace(customerMessage))
        {
            errors.Add("A message for the customer is required for manual-review and ineligible rules.");
        }
        if (customerMessage is { Length: > 500 }) errors.Add("The customer message must be at most 500 characters.");
        if (effectiveTo is not null && effectiveTo <= effectiveFrom) errors.Add("The end date must be after the start date.");
        return errors;
    }

    /// <summary>Manual-review and ineligible rules carry no amount and no overlap group.</summary>
    public static NormalizedRule Normalize(RuleKind kind, ValueKind valueKind, decimal value, string? overlapGroup) =>
        kind is RuleKind.Deduction or RuleKind.Bonus
            ? new NormalizedRule(valueKind, value, string.IsNullOrWhiteSpace(overlapGroup) ? null : overlapGroup.Trim())
            : new NormalizedRule(ValueKind.Fixed, 0m, null);

    public static List<string> ValidateSettings(decimal maxDeductionPercent, decimal? maxDeductionAmount, decimal maxBonusPercent,
        decimal? maxBonusAmount, decimal minimumEstimate, string? disclaimer)
    {
        var errors = new List<string>();
        if (maxDeductionPercent is < 0 or > 100) errors.Add("Maximum deduction % must be between 0 and 100.");
        if (maxBonusPercent is < 0 or > 100) errors.Add("Maximum bonus % must be between 0 and 100.");
        if (maxDeductionAmount is < 0) errors.Add("Maximum deduction amount cannot be negative.");
        if (maxBonusAmount is < 0) errors.Add("Maximum bonus amount cannot be negative.");
        if (minimumEstimate < 0) errors.Add("The minimum estimate cannot be negative.");
        if (string.IsNullOrWhiteSpace(disclaimer)) errors.Add("The disclaimer shown to customers is required.");
        else if (disclaimer.Length > 1000) errors.Add("The disclaimer must be at most 1000 characters.");
        return errors;
    }

    public static List<string> ValidateQuestion(string? text, string? helpText, int sortOrder)
    {
        var errors = CatalogueRules.ValidateName(text, 300, "The question text");
        if (helpText is { Length: > 500 }) errors.Add("The help text must be at most 500 characters.");
        if (sortOrder is < 0 or > 10000) errors.Add("The display order must be between 0 and 10000.");
        return errors;
    }

    public static List<string> ValidateOption(string? label, string? description, int sortOrder)
    {
        var errors = CatalogueRules.ValidateName(label, 200, "The answer label");
        if (description is { Length: > 500 }) errors.Add("The description must be at most 500 characters.");
        if (sortOrder is < 0 or > 10000) errors.Add("The display order must be between 0 and 10000.");
        return errors;
    }

    /// <summary>Dates entered in the admin screen are always stored as UTC.</summary>
    public static DateTime ToUtc(DateTime v) => v.Kind switch
    {
        DateTimeKind.Utc => v,
        DateTimeKind.Local => v.ToUniversalTime(),
        _ => DateTime.SpecifyKind(v, DateTimeKind.Utc),
    };
}
