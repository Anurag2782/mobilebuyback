using MobileBuyback.Api.Domain.Enums;
using MobileBuyback.Api.Valuation;
using Xunit;
using static MobileBuyback.Tests.Valuation.Fx;

namespace MobileBuyback.Tests.Valuation;

public class ValuationEngineTests
{
    // ---------- The worked example from the business brief ----------
    [Fact]
    public void BriefExample_18000_gives_16160()
    {
        // option 1 screen scratches 5%, 2 body dents 3%, 3 battery 5%, 4 warranty active (bonus 500, needs 5 = proof)
        var rules = new[]
        {
            Ded(1, 1, 5), Ded(2, 2, 3), Ded(3, 3, 5),
            Rule(4, 4, RuleKind.Bonus, ValueKind.Fixed, 500, requires: 5)
        };
        var r = Calc(18000m, new[] { 1, 2, 3, 4, 5 }, rules);

        Assert.Equal(2340m, r.TotalDeductions);   // 900 + 540 + 900
        Assert.Equal(500m, r.TotalBonuses);
        Assert.Equal(16160m, r.FinalEstimate);
        Assert.Equal(QuoteOutcome.Estimated, r.Outcome);
    }

    // ---------- Percentage and fixed deductions ----------
    [Fact]
    public void Percentage_deductions_use_original_base_not_compounded()
    {
        var r = Calc(10000m, new[] { 1, 2 }, new[] { Ded(1, 1, 10), Ded(2, 2, 10) });
        Assert.Equal(2000m, r.TotalDeductions);   // not 1900
        Assert.Equal(8000m, r.FinalEstimate);
    }

    [Fact]
    public void Fixed_deduction_subtracts_exact_amount()
    {
        var r = Calc(10000m, new[] { 1 }, new[] { FixedDed(1, 1, 750m) });
        Assert.Equal(750m, r.TotalDeductions);
        Assert.Equal(9250m, r.FinalEstimate);
    }

    [Fact]
    public void Fixed_and_percentage_deductions_combine()
    {
        var r = Calc(20000m, new[] { 1, 2 }, new[] { Ded(1, 1, 5), FixedDed(2, 2, 400m) });
        Assert.Equal(1400m, r.TotalDeductions);
        Assert.Equal(18600m, r.FinalEstimate);
    }

    [Fact]
    public void No_selected_rules_returns_base_value()
    {
        var r = Calc(15000m, new[] { 9 }, new[] { Ded(1, 1, 5) });
        Assert.Equal(15000m, r.FinalEstimate);
        Assert.Equal(0m, r.TotalDeductions);
    }

    [Fact]
    public void Results_are_rounded_to_two_decimals()
    {
        var r = Calc(999.99m, new[] { 1 }, new[] { Ded(1, 1, 3) });   // 29.9997 -> 30.00
        Assert.Equal(30.00m, r.TotalDeductions);
        Assert.Equal(969.99m, r.FinalEstimate);
    }

    [Fact]
    public void Same_option_selected_twice_is_counted_once()
    {
        var request = new ValuationRequest(10000m, 1, new[] { Opt(1), Opt(1) }, Now);
        var r = ValuationEngine.Calculate(request, new[] { Ded(1, 1, 10) }, Settings());
        Assert.Equal(1000m, r.TotalDeductions);
    }

    // ---------- Bonuses ----------
    [Fact]
    public void Bonus_applies_only_when_required_option_is_also_selected()
    {
        var rules = new[] { Rule(1, 4, RuleKind.Bonus, ValueKind.Fixed, 500, requires: 5) };
        var without = Calc(10000m, new[] { 4 }, rules);
        var with = Calc(10000m, new[] { 4, 5 }, rules);
        Assert.Equal(0m, without.TotalBonuses);
        Assert.Equal(500m, with.TotalBonuses);
    }

    [Fact]
    public void Percentage_bonus_is_added_when_enabled()
    {
        var r = Calc(10000m, new[] { 1 }, new[] { Rule(1, 1, RuleKind.Bonus, ValueKind.Percentage, 2) });
        Assert.Equal(200m, r.TotalBonuses);
        Assert.Equal(10200m, r.FinalEstimate);
    }

    [Fact]
    public void Percentage_bonus_is_ignored_when_disabled_in_settings()
    {
        var r = Calc(10000m, new[] { 1 }, new[] { Rule(1, 1, RuleKind.Bonus, ValueKind.Percentage, 2) },
            Settings(pctBonus: false));
        Assert.Equal(0m, r.TotalBonuses);
        Assert.Equal(10000m, r.FinalEstimate);
        Assert.False(r.Lines.Single().Applied);
    }

    // ---------- Caps and floor ----------
    [Fact]
    public void Deductions_are_capped_by_max_percent()
    {
        var r = Calc(10000m, new[] { 1, 2 }, new[] { Ded(1, 1, 50), Ded(2, 2, 40) }, Settings(maxDedPct: 70m));
        Assert.True(r.DeductionCapApplied);
        Assert.Equal(7000m, r.TotalDeductions);   // raw 9000 -> capped
        Assert.Equal(3000m, r.FinalEstimate);
    }

    [Fact]
    public void Deductions_are_capped_by_max_amount_when_lower()
    {
        var r = Calc(10000m, new[] { 1 }, new[] { Ded(1, 1, 20) }, Settings(maxDedAmt: 1500m));
        Assert.True(r.DeductionCapApplied);
        Assert.Equal(1500m, r.TotalDeductions);
    }

    [Fact]
    public void Deductions_below_cap_are_not_flagged()
    {
        var r = Calc(10000m, new[] { 1 }, new[] { Ded(1, 1, 20) });
        Assert.False(r.DeductionCapApplied);
    }

    [Fact]
    public void Bonuses_are_capped_by_max_percent()
    {
        var rules = new[]
        {
            Rule(1, 1, RuleKind.Bonus, ValueKind.Fixed, 800), Rule(2, 2, RuleKind.Bonus, ValueKind.Fixed, 600)
        };
        var r = Calc(10000m, new[] { 1, 2 }, rules, Settings(maxBonusPct: 10m));
        Assert.True(r.BonusCapApplied);
        Assert.Equal(1000m, r.TotalBonuses);      // raw 1400 -> 10% of 10000
        Assert.Equal(11000m, r.FinalEstimate);
    }

    [Fact]
    public void Bonuses_are_capped_by_max_amount_when_lower()
    {
        var r = Calc(10000m, new[] { 1 }, new[] { Rule(1, 1, RuleKind.Bonus, ValueKind.Fixed, 800) },
            Settings(maxBonusAmt: 300m));
        Assert.Equal(300m, r.TotalBonuses);
    }

    [Fact]
    public void Estimate_is_never_negative()
    {
        var r = Calc(1000m, new[] { 1 }, new[] { FixedDed(1, 1, 5000m) }, Settings(maxDedPct: 100m));
        Assert.Equal(0m, r.FinalEstimate);
    }

    [Fact]
    public void Minimum_estimate_floor_lifts_a_low_estimate()
    {
        var r = Calc(10000m, new[] { 1 }, new[] { Ded(1, 1, 70) }, Settings(minEstimate: 4000m));
        Assert.True(r.MinimumFloorApplied);
        Assert.Equal(4000m, r.FinalEstimate);
    }

    [Fact]
    public void Minimum_estimate_floor_never_exceeds_base_value()
    {
        var r = Calc(3000m, new[] { 1 }, new[] { Ded(1, 1, 50) }, Settings(minEstimate: 5000m));
        Assert.Equal(3000m, r.FinalEstimate);
    }

    // ---------- Overlapping / duplicate deductions ----------
    [Fact]
    public void Overlapping_group_charges_only_the_highest_deduction()
    {
        // 1 = cracked glass 20%, 2 = display not working 40% (same "display" group), 3 = body 2% (separate)
        var rules = new[] { Ded(1, 1, 20, "display"), Ded(2, 2, 40, "display"), Ded(3, 3, 2) };
        var r = Calc(20000m, new[] { 1, 2, 3 }, rules);
        Assert.Equal(8400m, r.TotalDeductions);   // 8000 + 400, NOT 12400
        var skipped = r.Lines.Where(l => !l.Applied).Single();
        Assert.Equal(1, skipped.RuleId);
        Assert.Equal(0m, skipped.Amount);
    }

    [Fact]
    public void Overlap_tie_is_resolved_by_lowest_rule_id()
    {
        var rules = new[] { Ded(5, 1, 10, "display"), Ded(3, 2, 10, "display") };
        var r = Calc(10000m, new[] { 1, 2 }, rules);
        Assert.Equal(1000m, r.TotalDeductions);
        Assert.True(r.Lines.Single(l => l.RuleId == 3).Applied);
        Assert.False(r.Lines.Single(l => l.RuleId == 5).Applied);
    }

    [Fact]
    public void Overlap_group_names_are_case_insensitive()
    {
        var r = Calc(10000m, new[] { 1, 2 }, new[] { Ded(1, 1, 10, "Display"), Ded(2, 2, 20, "display") });
        Assert.Equal(2000m, r.TotalDeductions);
    }

    [Fact]
    public void Different_groups_still_stack()
    {
        var r = Calc(10000m, new[] { 1, 2 }, new[] { Ded(1, 1, 5, "a"), Ded(2, 2, 5, "b") });
        Assert.Equal(1000m, r.TotalDeductions);
    }

    // ---------- Ineligible and manual review ----------
    [Fact]
    public void Ineligible_option_gives_no_price_and_a_reason_not_zero_rupees()
    {
        var rules = new[]
        {
            Rule(1, 1, RuleKind.Ineligible, message: "iCloud lock must be removed."), Ded(2, 2, 10)
        };
        var r = Calc(10000m, new[] { 1, 2 }, rules);
        Assert.Equal(QuoteOutcome.Ineligible, r.Outcome);
        Assert.Null(r.FinalEstimate);
        Assert.Equal(0m, r.TotalDeductions);
        Assert.Contains("iCloud lock must be removed.", r.IneligibleReasons);
    }

    [Fact]
    public void Ineligible_takes_precedence_over_manual_review()
    {
        var rules = new[] { Rule(1, 1, RuleKind.ManualReview), Rule(2, 2, RuleKind.Ineligible) };
        var r = Calc(10000m, new[] { 1, 2 }, rules);
        Assert.Equal(QuoteOutcome.Ineligible, r.Outcome);
    }

    [Fact]
    public void Manual_review_still_gives_an_estimate_with_a_warning()
    {
        var rules = new[] { Rule(1, 1, RuleKind.ManualReview), Ded(2, 2, 5) };
        var r = Calc(10000m, new[] { 1, 2 }, rules);
        Assert.Equal(QuoteOutcome.ManualReviewRequired, r.Outcome);
        Assert.Equal(9500m, r.FinalEstimate);
        Assert.Equal(1, r.Warnings.Count);
    }

    [Fact]
    public void Manual_review_uses_the_configured_customer_message()
    {
        var r = Calc(10000m, new[] { 1 }, new[] { Rule(1, 1, RuleKind.ManualReview, message: "Check battery in person.") });
        Assert.Contains("Check battery in person.", r.Warnings);
    }

    // ---------- Rule validity (active flag, dates, model scope) ----------
    [Fact]
    public void Inactive_rules_are_ignored()
    {
        var r = Calc(10000m, new[] { 1 }, new[] { Rule(1, 1, RuleKind.Deduction, value: 10, active: false) });
        Assert.Equal(10000m, r.FinalEstimate);
    }

    [Fact]
    public void Rules_not_yet_effective_are_ignored()
    {
        var future = Now.AddDays(10);
        var r = Calc(10000m, new[] { 1 }, new[] { Rule(1, 1, RuleKind.Deduction, value: 10, from: future) });
        Assert.Equal(10000m, r.FinalEstimate);
    }

    [Fact]
    public void Expired_rules_are_ignored_and_end_date_is_exclusive()
    {
        var expiredAtNow = Rule(1, 1, RuleKind.Deduction, value: 10, to: Now);
        var stillValid = Rule(2, 1, RuleKind.Deduction, value: 10, to: Now.AddDays(1));
        Assert.Equal(10000m, Calc(10000m, new[] { 1 }, new[] { expiredAtNow }).FinalEstimate);
        Assert.Equal(9000m, Calc(10000m, new[] { 1 }, new[] { stillValid }).FinalEstimate);
    }

    [Fact]
    public void Model_specific_rule_applies_only_to_that_model()
    {
        var rules = new[] { Rule(1, 1, RuleKind.Deduction, value: 10, model: 2) };
        Assert.Equal(10000m, Calc(10000m, new[] { 1 }, rules, model: 1).FinalEstimate);
        Assert.Equal(9000m, Calc(10000m, new[] { 1 }, rules, model: 2).FinalEstimate);
    }

    // ---------- Determinism and input validation ----------
    [Fact]
    public void Rule_order_does_not_change_the_result()
    {
        var rules = new[] { Ded(1, 1, 20, "display"), Ded(2, 2, 40, "display"), Ded(3, 3, 2) };
        var a = Calc(20000m, new[] { 1, 2, 3 }, rules);
        var b = Calc(20000m, new[] { 3, 2, 1 }, rules.Reverse().ToArray());
        Assert.Equal(a.FinalEstimate, b.FinalEstimate);
        Assert.Equal(string.Join(",", a.Lines.Select(l => $"{l.RuleId}:{l.Amount}")),
                     string.Join(",", b.Lines.Select(l => $"{l.RuleId}:{l.Amount}")));
    }

    [Fact]
    public void Negative_base_value_is_rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Calc(-1m, new int[0], new RuleDefinition[0]));
    }

    [Fact]
    public void Invalid_cap_setting_is_rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Calc(1000m, new int[0], new RuleDefinition[0], Settings(maxDedPct: 150m)));
    }

    [Fact]
    public void Result_carries_pricing_version_and_timestamp()
    {
        var r = Calc(1000m, new int[0], new RuleDefinition[0]);
        Assert.Equal(7, r.PricingVersion);
        Assert.Equal(Now, r.CalculatedAtUtc);
    }
}
