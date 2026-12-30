using MobileBuyback.Api.Domain.Enums;

namespace MobileBuyback.Api.Domain.Entities;

/// <summary>One pricing consequence attached to one condition option.</summary>
public class PricingRule : BaseEntity
{
    public int ConditionOptionId { get; set; }
    public ConditionOption? ConditionOption { get; set; }
    /// <summary>Null = applies to every model. Set = only this model.</summary>
    public int? DeviceModelId { get; set; }
    public DeviceModel? DeviceModel { get; set; }

    public string Name { get; set; } = "";
    public RuleKind Kind { get; set; }
    /// <summary>Fixed rupee amount or percentage of the ORIGINAL base price. Ignored for ManualReview/Ineligible.</summary>
    public ValueKind ValueKind { get; set; }
    public decimal Value { get; set; }

    /// <summary>
    /// Deductions that share a group (e.g. "display") do not stack: only the highest one applies.
    /// This prevents double-charging the same damage.
    /// </summary>
    public string? OverlapGroup { get; set; }
    /// <summary>Bonus only applies if this other option is ALSO selected (e.g. warranty proof available).</summary>
    public int? RequiresConditionOptionId { get; set; }
    public ConditionOption? RequiresConditionOption { get; set; }

    /// <summary>Text shown to the customer for manual-review / ineligible outcomes.</summary>
    public string? CustomerMessage { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime EffectiveFrom { get; set; }
    public DateTime? EffectiveTo { get; set; }
}

/// <summary>Single-row table with global limits. PricingVersion increases on every pricing change.</summary>
public class PricingSettings : BaseEntity
{
    /// <summary>Total deductions never exceed this % of base price.</summary>
    public decimal MaxDeductionPercent { get; set; } = 70m;
    /// <summary>Optional absolute cap on total deductions (INR).</summary>
    public decimal? MaxDeductionAmount { get; set; }
    public decimal MaxBonusPercent { get; set; } = 10m;
    public decimal? MaxBonusAmount { get; set; }
    /// <summary>Estimate is never lower than this (INR), unless the outcome is ineligible.</summary>
    public decimal MinimumEstimateAmount { get; set; }
    public bool PercentageBonusesEnabled { get; set; } = true;
    public int PricingVersion { get; set; } = 1;
    public string Disclaimer { get; set; } =
        "This is an indicative estimate only. The final price is decided by the store after physical inspection.";
}

/// <summary>Audit trail so the admin can see who changed which rule and when.</summary>
public class PricingRuleAudit : BaseEntity
{
    public int? PricingRuleId { get; set; }
    public string Action { get; set; } = "";   // Created / Updated / Deleted / SettingsChanged
    public int? ChangedByAdminId { get; set; }
    public string? BeforeJson { get; set; }
    public string? AfterJson { get; set; }
    public int PricingVersionAfter { get; set; }
}
