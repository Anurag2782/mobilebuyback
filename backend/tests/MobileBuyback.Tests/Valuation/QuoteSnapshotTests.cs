using System.Text.Json;
using MobileBuyback.Api.Domain.Enums;
using MobileBuyback.Api.Valuation;
using Xunit;
using static MobileBuyback.Tests.Valuation.Fx;

namespace MobileBuyback.Tests.Valuation;

public class QuoteSnapshotTests
{
    private static (ValuationRequest, ValuationResult) Sample(RuleDefinition[] rules, decimal baseValue = 18000m)
    {
        var req = Request(baseValue, new[] { 1, 2 });
        return (req, ValuationEngine.Calculate(req, rules, Settings()));
    }

    [Fact]
    public void Snapshot_copies_device_prices_outcome_and_version()
    {
        var (req, res) = Sample(new[] { Ded(1, 1, 5), Ded(2, 2, 3) });
        var s = QuoteSnapshotBuilder.Build("Apple", "iPhone 13", 4, 128, req, res);

        Assert.Equal("Apple", s.BrandName);
        Assert.Equal("iPhone 13", s.ModelName);
        Assert.Equal(4, s.RamGb);
        Assert.Equal(128, s.StorageGb);
        Assert.Equal(18000m, s.BaseValue);
        Assert.Equal(1440m, s.TotalDeductions);
        Assert.Equal(16560m, s.FinalEstimate);
        Assert.Equal(QuoteOutcome.Estimated, s.Outcome);
        Assert.Equal(7, s.PricingVersion);
        Assert.Equal(Now, s.CalculatedAt);
    }

    [Fact]
    public void Snapshot_stores_every_answer_and_every_rule_as_json()
    {
        var (req, res) = Sample(new[] { Ded(1, 1, 5), Ded(2, 2, 3) });
        var s = QuoteSnapshotBuilder.Build("Apple", "iPhone 13", 4, 128, req, res);

        using var answers = JsonDocument.Parse(s.AnswersJson);
        using var rules = JsonDocument.Parse(s.AppliedRulesJson);
        Assert.Equal(2, answers.RootElement.GetArrayLength());
        Assert.Equal(2, rules.RootElement.GetArrayLength());
        Assert.Contains("Option 1", s.AnswersJson);
        Assert.Contains("Rule 1", s.AppliedRulesJson);
    }

    [Fact]
    public void Snapshot_rule_amounts_add_up_to_the_stored_total()
    {
        var (req, res) = Sample(new[] { Ded(1, 1, 5), Ded(2, 2, 3) });
        var s = QuoteSnapshotBuilder.Build("Apple", "iPhone 13", 4, 128, req, res);

        using var rules = JsonDocument.Parse(s.AppliedRulesJson);
        var sum = rules.RootElement.EnumerateArray()
            .Where(e => e.GetProperty("applied").GetBoolean() && e.GetProperty("kind").GetString() == "Deduction")
            .Sum(e => e.GetProperty("amount").GetDecimal());
        Assert.Equal(s.TotalDeductions, sum);
    }

    [Fact]
    public void Editing_pricing_rules_later_never_changes_a_saved_snapshot()
    {
        var (req, res) = Sample(new[] { Ded(1, 1, 5), Ded(2, 2, 3) });
        var saved = QuoteSnapshotBuilder.Build("Apple", "iPhone 13", 4, 128, req, res);
        var savedEstimate = saved.FinalEstimate;
        var savedRulesJson = saved.AppliedRulesJson;

        // The admin doubles the deductions and the base price changes. A new calculation is different...
        var (req2, res2) = Sample(new[] { Ded(1, 1, 10), Ded(2, 2, 6) }, baseValue: 20000m);
        Assert.Equal(16800m, res2.FinalEstimate);
        Assert.True(res2.FinalEstimate != savedEstimate);

        // ...but the stored snapshot is untouched.
        Assert.Equal(16560m, saved.FinalEstimate);
        Assert.Equal(18000m, saved.BaseValue);
        Assert.Equal(savedRulesJson, saved.AppliedRulesJson);
    }

    [Fact]
    public void Ineligible_snapshot_is_marked_and_keeps_the_reason()
    {
        var req = Request(10000m, new[] { 1 });
        var res = ValuationEngine.Calculate(req,
            new[] { Rule(1, 1, RuleKind.Ineligible, message: "FRP lock is on.") }, Settings());
        var s = QuoteSnapshotBuilder.Build("Samsung", "Galaxy S23", 8, 128, req, res);

        Assert.Equal(QuoteOutcome.Ineligible, s.Outcome);
        Assert.Contains("FRP lock is on.", s.WarningsJson);
    }
}
