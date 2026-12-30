using MobileBuyback.Api.Domain.Enums;

namespace MobileBuyback.Api.Valuation;

/// <summary>
/// The buyback price calculator. Pure and deterministic: same inputs always give the same result.
///
/// Formula:  Estimate = max(0, Base - TotalDeductions + TotalBonuses)
///  - Percentage rules are always a % of the ORIGINAL base value (never compounded).
///  - Deductions that share an OverlapGroup do not stack: only the highest is charged.
///  - Total deductions and bonuses are limited by the configured caps.
///  - Any Ineligible rule makes the whole quote ineligible (no price). ManualReview rules add a warning.
/// No AI is used anywhere in this class.
/// </summary>
public static class ValuationEngine
{
    private const string DefaultManualReviewMessage =
        "This phone needs a physical inspection before the store can confirm a price.";
    private const string DefaultIneligibleMessage =
        "The store cannot buy this phone with the selected condition.";

    public static ValuationResult Calculate(
        ValuationRequest request,
        IReadOnlyCollection<RuleDefinition> rules,
        ValuationSettings settings)
    {
        Validate(request, settings);

        var at = request.CalculatedAtUtc;
        var baseValue = Round(request.BaseValue);
        var selectedIds = request.SelectedOptions.Select(o => o.OptionId).ToHashSet();

        // 1. Which rules are in force and triggered by the customer's answers?
        var applicable = rules
            .Where(r => r.IsActive
                        && r.EffectiveFrom <= at
                        && (r.EffectiveTo is null || at < r.EffectiveTo)          // EffectiveTo is exclusive
                        && (r.DeviceModelId is null || r.DeviceModelId == request.DeviceModelId)
                        && selectedIds.Contains(r.ConditionOptionId)
                        && (r.RequiresConditionOptionId is null || selectedIds.Contains(r.RequiresConditionOptionId.Value)))
            .OrderBy(r => r.Id)
            .ToList();

        var lines = new List<AppliedRuleLine>();
        var warnings = new List<string>();
        var reasons = new List<string>();

        // 2. Hard eligibility: any Ineligible rule ends the calculation. No price is produced.
        var ineligible = applicable.Where(r => r.Kind == RuleKind.Ineligible).ToList();
        if (ineligible.Count > 0)
        {
            foreach (var r in ineligible)
            {
                lines.Add(Line(r, 0m, true, null));
                reasons.Add(r.CustomerMessage ?? DefaultIneligibleMessage);
            }
            return new ValuationResult(QuoteOutcome.Ineligible, baseValue, 0m, 0m, null, lines, warnings,
                reasons.Distinct().ToList(), false, false, false, settings.PricingVersion, at, settings.Disclaimer);
        }

        // 3. Manual review rules: price is still calculated, but flagged.
        var manual = applicable.Where(r => r.Kind == RuleKind.ManualReview).ToList();
        foreach (var r in manual)
        {
            lines.Add(Line(r, 0m, true, null));
            warnings.Add(r.CustomerMessage ?? DefaultManualReviewMessage);
        }

        // 4. Deductions and bonuses (with overlap handling).
        var rawDeductions = SumWithOverlaps(
            applicable.Where(r => r.Kind == RuleKind.Deduction).ToList(), baseValue, true, "charged", lines);
        var rawBonuses = SumWithOverlaps(
            applicable.Where(r => r.Kind == RuleKind.Bonus).ToList(), baseValue, settings.PercentageBonusesEnabled, "added", lines);

        // 5. Caps.
        var deductionCap = Round(Math.Min(
            baseValue * settings.MaxDeductionPercent / 100m,
            settings.MaxDeductionAmount ?? decimal.MaxValue));
        var bonusCap = Round(Math.Min(
            baseValue * settings.MaxBonusPercent / 100m,
            settings.MaxBonusAmount ?? decimal.MaxValue));

        var deductionCapApplied = rawDeductions > deductionCap;
        var bonusCapApplied = rawBonuses > bonusCap;
        var totalDeductions = deductionCapApplied ? deductionCap : rawDeductions;
        var totalBonuses = bonusCapApplied ? bonusCap : rawBonuses;

        // 6. Estimate, never negative, with an optional minimum (which never exceeds the base value).
        var estimate = Round(Math.Max(0m, baseValue - totalDeductions + totalBonuses));
        var floorApplied = false;
        if (settings.MinimumEstimateAmount > 0)
        {
            var floor = Round(Math.Min(settings.MinimumEstimateAmount, baseValue));
            if (estimate < floor) { estimate = floor; floorApplied = true; }
        }

        var outcome = manual.Count > 0 ? QuoteOutcome.ManualReviewRequired : QuoteOutcome.Estimated;
        return new ValuationResult(outcome, baseValue, totalDeductions, totalBonuses, estimate,
            lines.OrderBy(l => l.RuleId).ToList(), warnings.Distinct().ToList(), reasons,
            deductionCapApplied, bonusCapApplied, floorApplied, settings.PricingVersion, at, settings.Disclaimer);
    }

    /// <summary>
    /// Computes each rule's amount, lets only the highest rule in each OverlapGroup count
    /// (ties: lowest rule Id wins, so results are deterministic), records a line for every rule, returns the sum.
    /// </summary>
    private static decimal SumWithOverlaps(
        List<RuleDefinition> rules, decimal baseValue, bool percentagesAllowed, string verb, List<AppliedRuleLine> lines)
    {
        decimal total = 0m;
        var candidates = new List<(RuleDefinition Rule, decimal Amount)>();

        foreach (var r in rules)
        {
            if (r.ValueKind == ValueKind.Percentage && !percentagesAllowed)
            {
                lines.Add(Line(r, 0m, false, "Percentage amounts are switched off in the pricing settings."));
                continue;
            }
            candidates.Add((r, AmountFor(r, baseValue)));
        }

        // Ungrouped rules always count.
        foreach (var c in candidates.Where(c => string.IsNullOrWhiteSpace(c.Rule.OverlapGroup)))
        {
            lines.Add(Line(c.Rule, c.Amount, true, null));
            total += c.Amount;
        }

        // Grouped rules: only the winner of each group counts.
        var groups = candidates
            .Where(c => !string.IsNullOrWhiteSpace(c.Rule.OverlapGroup))
            .GroupBy(c => c.Rule.OverlapGroup!.Trim(), StringComparer.OrdinalIgnoreCase);
        foreach (var g in groups)
        {
            var winner = g.OrderByDescending(c => c.Amount).ThenBy(c => c.Rule.Id).First();
            foreach (var c in g)
            {
                if (c.Rule.Id == winner.Rule.Id)
                {
                    lines.Add(Line(c.Rule, c.Amount, true, null));
                    total += c.Amount;
                }
                else
                {
                    lines.Add(Line(c.Rule, 0m, false,
                        $"Not {verb} separately: overlaps with \"{winner.Rule.Name}\" (only the highest applies)."));
                }
            }
        }
        return Round(total);
    }

    private static decimal AmountFor(RuleDefinition r, decimal baseValue) =>
        r.ValueKind == ValueKind.Fixed ? Round(r.Value) : Round(baseValue * r.Value / 100m);

    private static AppliedRuleLine Line(RuleDefinition r, decimal amount, bool applied, string? note) =>
        new(r.Id, r.Name, r.Kind, r.ValueKind, r.Value, amount, applied, note);

    private static decimal Round(decimal v) => Math.Round(v, 2, MidpointRounding.AwayFromZero);

    private static void Validate(ValuationRequest request, ValuationSettings s)
    {
        if (request.BaseValue < 0) throw new ArgumentOutOfRangeException(nameof(request), "Base value cannot be negative.");
        if (s.MaxDeductionPercent is < 0 or > 100) throw new ArgumentOutOfRangeException(nameof(s), "MaxDeductionPercent must be 0-100.");
        if (s.MaxBonusPercent is < 0 or > 100) throw new ArgumentOutOfRangeException(nameof(s), "MaxBonusPercent must be 0-100.");
        if (s.MinimumEstimateAmount < 0) throw new ArgumentOutOfRangeException(nameof(s), "MinimumEstimateAmount cannot be negative.");
    }
}
