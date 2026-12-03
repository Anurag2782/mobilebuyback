using MobileBuyback.Api.Domain.Entities;
using MobileBuyback.Api.Domain.Enums;
using MobileBuyback.Api.Valuation;
using MobileBuyback.Tests.Valuation;
using Xunit;
using static MobileBuyback.Tests.Valuation.Fx;

namespace MobileBuyback.Tests.Admin;

public class QuoteSnapshotReaderTests
{
    [Fact]
    public void Reading_a_built_snapshot_returns_the_same_numbers_answers_and_rules()
    {
        var req = Request(18000m, new[] { 1, 2 });
        var res = ValuationEngine.Calculate(req, new[] { Ded(1, 1, 5), Ded(2, 2, 3) }, Settings());
        var snapshot = QuoteSnapshotBuilder.Build("Apple", "iPhone 13", 4, 128, req, res);

        var view = QuoteSnapshotReader.Read(snapshot);

        Assert.Equal("Apple", view.BrandName);
        Assert.Equal(1440m, view.TotalDeductions);
        Assert.Equal(16560m, view.FinalEstimate);
        Assert.Equal(2, view.Answers.Count);
        Assert.Equal("Option 1", view.Answers[0].OptionLabel);
        Assert.Equal(2, view.Rules.Count);
        Assert.Equal(900m, view.Rules.Single(r => r.RuleId == 1).Amount);
        Assert.Equal(RuleKind.Deduction, view.Rules[0].Kind);
    }

    [Fact]
    public void A_damaged_snapshot_does_not_crash_the_admin_page()
    {
        var broken = new QuoteSnapshot { BrandName = "X", ModelName = "Y", AnswersJson = "not json", AppliedRulesJson = "{", WarningsJson = "" };
        var view = QuoteSnapshotReader.Read(broken);
        Assert.Empty(view.Answers);
        Assert.Empty(view.Rules);
        Assert.Empty(view.Warnings);
    }
}
