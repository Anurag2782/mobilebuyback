using MobileBuyback.Api.Admin;
using MobileBuyback.Api.Common;
using MobileBuyback.Api.Domain.Enums;
using Xunit;

namespace MobileBuyback.Tests.Admin;

public class SlugTests
{
    [Fact] public void Makes_url_safe_slugs() => Assert.Equal("galaxy-s23-ultra", Slug.Make(" Galaxy S23 Ultra! "));
    [Fact] public void Makes_underscore_codes() => Assert.Equal("front_camera", Slug.Code("Front camera"));
    [Fact] public void Text_without_latin_letters_gets_a_safe_fallback() => Assert.Equal("item", Slug.Make("स्क्रीन"));
}

public class CatalogueRulesTests
{
    [Fact] public void Name_is_required_and_limited() { Assert.Equal(1, CatalogueRules.ValidateName("  ", 100, "Brand name").Count); Assert.Equal(1, CatalogueRules.ValidateName(new string('x', 101), 100, "Brand name").Count); Assert.Empty(CatalogueRules.ValidateName("Apple", 100, "Brand name")); }
    [Fact] public void Release_year_must_be_plausible() { Assert.Empty(CatalogueRules.ValidateReleaseYear(null, 2026)); Assert.Empty(CatalogueRules.ValidateReleaseYear(2027, 2026)); Assert.Equal(1, CatalogueRules.ValidateReleaseYear(1999, 2026).Count); Assert.Equal(1, CatalogueRules.ValidateReleaseYear(2030, 2026).Count); }
    [Fact] public void Valid_variant_passes() => Assert.Empty(CatalogueRules.ValidateVariant(8, 256, 18000m));
    [Fact] public void Zero_base_value_is_allowed_meaning_not_buying_yet() => Assert.Empty(CatalogueRules.ValidateVariant(8, 256, 0m));
    [Fact] public void Impossible_ram_storage_and_price_are_refused()
    {
        Assert.Equal(1, CatalogueRules.ValidateVariant(0, 128, 1000m).Count);
        Assert.Equal(1, CatalogueRules.ValidateVariant(8, 2, 1000m).Count);
        Assert.Equal(1, CatalogueRules.ValidateVariant(8, 128, -1m).Count);
        Assert.Equal(1, CatalogueRules.ValidateVariant(8, 128, 1000.555m).Count);
    }
}

public class PricingManagementRulesTests
{
    private static readonly DateTime From = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    private static List<string> Rule(RuleKind k, ValueKind vk, decimal v, string? msg = null, string? name = "Rule", DateTime? to = null, string? group = null) =>
        PricingManagementRules.ValidateRule(name, k, vk, v, group, msg, From, to);

    [Fact] public void Good_percentage_deduction_passes() => Assert.Empty(Rule(RuleKind.Deduction, ValueKind.Percentage, 5));
    [Fact] public void Good_fixed_bonus_passes() => Assert.Empty(Rule(RuleKind.Bonus, ValueKind.Fixed, 500));
    [Fact] public void Deductions_and_bonuses_need_a_positive_value() { Assert.True(Rule(RuleKind.Deduction, ValueKind.Fixed, 0).Count >= 1); Assert.True(Rule(RuleKind.Bonus, ValueKind.Fixed, -5).Count >= 1); }
    [Fact] public void Percentage_cannot_exceed_100() => Assert.Equal(1, Rule(RuleKind.Deduction, ValueKind.Percentage, 101).Count);
    [Fact] public void Values_have_at_most_two_decimals() => Assert.Equal(1, Rule(RuleKind.Deduction, ValueKind.Percentage, 2.555m).Count);
    [Fact] public void Name_is_required() => Assert.Equal(1, Rule(RuleKind.Deduction, ValueKind.Percentage, 5, name: " ").Count);
    [Fact] public void Manual_review_and_ineligible_need_a_customer_message()
    {
        Assert.Equal(1, Rule(RuleKind.ManualReview, ValueKind.Fixed, 0).Count);
        Assert.Equal(1, Rule(RuleKind.Ineligible, ValueKind.Fixed, 0, " ").Count);
        Assert.Empty(Rule(RuleKind.Ineligible, ValueKind.Fixed, 0, "iCloud lock must be removed."));
    }
    [Fact] public void End_date_must_be_after_start_date() { Assert.Equal(1, Rule(RuleKind.Deduction, ValueKind.Percentage, 5, to: From).Count); Assert.Empty(Rule(RuleKind.Deduction, ValueKind.Percentage, 5, to: From.AddDays(30))); }

    [Fact] public void Manual_review_rules_lose_any_amount_or_group()
    {
        var n = PricingManagementRules.Normalize(RuleKind.ManualReview, ValueKind.Percentage, 40m, "display");
        Assert.Equal(ValueKind.Fixed, n.ValueKind); Assert.Equal(0m, n.Value); Assert.Null(n.OverlapGroup);
    }
    [Fact] public void Deductions_keep_their_value_and_trimmed_group()
    {
        var n = PricingManagementRules.Normalize(RuleKind.Deduction, ValueKind.Percentage, 20m, "  display ");
        Assert.Equal(20m, n.Value); Assert.Equal("display", n.OverlapGroup);
        Assert.Null(PricingManagementRules.Normalize(RuleKind.Deduction, ValueKind.Fixed, 5m, "  ").OverlapGroup);
    }

    [Fact] public void Good_settings_pass() => Assert.Empty(PricingManagementRules.ValidateSettings(70m, null, 10m, 1000m, 500m, "Indicative only."));
    [Fact] public void Bad_settings_are_refused()
    {
        Assert.Equal(1, PricingManagementRules.ValidateSettings(101m, null, 10m, null, 0m, "x").Count);
        Assert.Equal(1, PricingManagementRules.ValidateSettings(70m, null, -1m, null, 0m, "x").Count);
        Assert.Equal(1, PricingManagementRules.ValidateSettings(70m, -5m, 10m, null, 0m, "x").Count);
        Assert.Equal(1, PricingManagementRules.ValidateSettings(70m, null, 10m, null, -1m, "x").Count);
        Assert.Equal(1, PricingManagementRules.ValidateSettings(70m, null, 10m, null, 0m, " ").Count);
    }

    [Fact] public void Questionnaire_text_is_validated()
    {
        Assert.Empty(PricingManagementRules.ValidateQuestion("Screen?", null, 1));
        Assert.Equal(1, PricingManagementRules.ValidateQuestion("", null, 1).Count);
        Assert.Equal(1, PricingManagementRules.ValidateOption("", null, 1).Count);
        Assert.Equal(1, PricingManagementRules.ValidateOption("OK", null, -1).Count);
    }

    [Fact] public void Dates_are_stored_as_utc()
    {
        var u = new DateTime(2026, 6, 1, 9, 0, 0, DateTimeKind.Unspecified);
        Assert.Equal(DateTimeKind.Utc, PricingManagementRules.ToUtc(u).Kind);
        Assert.Equal(u.Ticks, PricingManagementRules.ToUtc(u).Ticks);
    }
}
