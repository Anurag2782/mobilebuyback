using System.Net;
using System.Text.RegularExpressions;
using Xunit;

namespace MobileBuyback.Tests.Integration;

[Collection("api")]
public class PublicApiTests(ApiFixture fx)
{
    [DatabaseFact]
    public async Task Health_endpoints_work_and_the_database_is_reachable()
    {
        var api = fx.NewClient();
        Assert.Equal(HttpStatusCode.OK, (await api.GetAsync("/api/health")).Status);
        Assert.Equal(HttpStatusCode.OK, (await api.GetAsync("/api/health/ready")).Status);   // proves migrations + connection work
    }

    [DatabaseFact]
    public async Task Responses_carry_defensive_headers()
    {
        var r = await fx.NewClient().GetAsync("/api/brands");
        Assert.Equal("nosniff", r.Raw.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", r.Raw.Headers.GetValues("X-Frame-Options").Single());
        Assert.Contains("default-src 'none'", r.Raw.Headers.GetValues("Content-Security-Policy").Single());
    }

    [DatabaseFact]
    public async Task Admin_responses_are_never_cached()
    {
        var token = await fx.SeedAdminTokenAsync();
        var r = await fx.NewClient().GetAsync("/api/admin/dashboard", token);
        Assert.Equal(HttpStatusCode.OK, r.Status);
        Assert.Contains("no-store", r.Raw.Headers.GetValues("Cache-Control").Single());
    }

    [DatabaseFact]
    public async Task Seeded_catalogue_is_visible_and_never_exposes_buyback_prices()
    {
        var api = fx.NewClient();
        var brands = await api.GetAsync("/api/brands");
        var names = brands.Json.EnumerateArray().Select(b => b.GetProperty("name").GetString()).ToList();
        Assert.Contains("Apple", names); Assert.Contains("Samsung", names); Assert.Contains("Xiaomi", names);

        var phone = await Flow.FindPhoneAsync(api, "Apple", "iPhone 13", 4, 128);
        var variants = await api.GetAsync($"/api/devices/{phone.ModelId}/variants");
        Assert.Equal(2, variants.Json.GetArrayLength());
        Assert.DoesNotContain("baseBuybackValue", variants.Text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("30000", variants.Text);
    }

    [DatabaseFact]
    public async Task Questions_come_with_their_answer_options()
    {
        var q = await fx.NewClient().GetAsync("/api/condition-questions");
        Assert.True(q.Json.GetArrayLength() >= 10);
        Assert.All(q.Json.EnumerateArray(), x => Assert.True(x.GetProperty("options").GetArrayLength() >= 2));
    }

    [DatabaseFact]
    public async Task Minor_screen_scratches_cost_three_percent()
    {
        var api = fx.NewClient();
        var phone = await Flow.FindPhoneAsync(api, "Apple", "iPhone 13", 4, 128);     // seeded base value: 30000
        var r = await Flow.CalculateAsync(api, phone, Flow.With(("screen", new[] { "minor_scratches" })));
        Assert.Equal(HttpStatusCode.OK, r.Status);
        Assert.Equal("Estimated", r["outcome"].GetString());
        Assert.Equal(30000m, r["baseValue"].GetDecimal());
        Assert.Equal(900m, r["totalDeductions"].GetDecimal());
        Assert.Equal(29100m, r["estimatedValue"].GetDecimal());
        Assert.Equal(1, r["deductions"].GetArrayLength());
    }

    [DatabaseFact]
    public async Task A_perfect_phone_gets_the_full_base_value()
    {
        var api = fx.NewClient();
        var phone = await Flow.FindPhoneAsync(api, "Samsung", "Galaxy S23", 8, 128);  // seeded base value: 28000
        var r = await Flow.CalculateAsync(api, phone, Flow.Perfect);
        Assert.Equal(28000m, r["estimatedValue"].GetDecimal());
        Assert.Equal(0, r["deductions"].GetArrayLength());
    }

    [DatabaseFact]
    public async Task Warranty_bonus_is_only_added_when_proof_is_available()
    {
        var api = fx.NewClient();
        var phone = await Flow.FindPhoneAsync(api, "Apple", "iPhone 13", 4, 128);
        var withProof = await Flow.CalculateAsync(api, phone, Flow.With(("warranty_status", new[] { "active" }), ("warranty_proof", new[] { "available" })));
        var noProof = await Flow.CalculateAsync(api, phone, Flow.With(("warranty_status", new[] { "active" }), ("warranty_proof", new[] { "not_available" })));
        Assert.Equal(30500m, withProof["estimatedValue"].GetDecimal());
        Assert.Equal(1, withProof["bonuses"].GetArrayLength());
        Assert.Equal(30000m, noProof["estimatedValue"].GetDecimal());
    }

    [DatabaseFact]
    public async Task Overlapping_display_problems_are_charged_once_using_the_highest()
    {
        var api = fx.NewClient();
        var phone = await Flow.FindPhoneAsync(api, "Apple", "iPhone 13", 4, 128);
        // cracked glass = 20% and touchscreen fault = 25%, both in the "display" group: only 25% (7500) applies, not 45%
        var r = await Flow.CalculateAsync(api, phone, Flow.With(("screen", new[] { "cracked_working" }), ("functional_issues", new[] { "touchscreen" })));
        Assert.Equal(7500m, r["totalDeductions"].GetDecimal());
        Assert.Equal(22500m, r["estimatedValue"].GetDecimal());
        Assert.Equal(1, r["deductions"].GetArrayLength());
    }

    [DatabaseFact]
    public async Task A_locked_phone_is_ineligible_and_has_no_price_not_zero_rupees()
    {
        var api = fx.NewClient();
        var phone = await Flow.FindPhoneAsync(api, "Apple", "iPhone 13", 4, 128);
        var r = await Flow.CalculateAsync(api, phone, Flow.With(("eligibility", new[] { "icloud_lock" })));
        Assert.Equal("Ineligible", r["outcome"].GetString());
        Assert.Equal(System.Text.Json.JsonValueKind.Null, r["estimatedValue"].ValueKind);
        Assert.True(r["ineligibleReasons"].GetArrayLength() >= 1);
    }

    [DatabaseFact]
    public async Task A_swollen_battery_still_gets_an_estimate_but_is_flagged_for_inspection()
    {
        var api = fx.NewClient();
        var phone = await Flow.FindPhoneAsync(api, "Apple", "iPhone 13", 4, 128);
        var r = await Flow.CalculateAsync(api, phone, Flow.With(("battery", new[] { "swollen" })));
        Assert.Equal("ManualReviewRequired", r["outcome"].GetString());
        Assert.Equal(30000m, r["estimatedValue"].GetDecimal());
        Assert.True(r["warnings"].GetArrayLength() >= 1);
    }

    [DatabaseFact]
    public async Task Bad_answers_are_rejected_with_clear_messages()
    {
        var api = fx.NewClient();
        var phone = await Flow.FindPhoneAsync(api, "Apple", "iPhone 13", 4, 128);

        var missing = Flow.Perfect.Where(kv => kv.Key != "screen").ToDictionary(kv => kv.Key, kv => kv.Value);
        var r1 = await Flow.CalculateAsync(api, phone, missing);
        Assert.Equal(HttpStatusCode.OK, r1.Status);                  // nothing is compulsory online any more: skipped = base price + inspection
        Assert.Contains("ManualReviewRequired", r1.Text);

        var two = await Flow.CalculateAsync(api, phone, Flow.With(("screen", new[] { "excellent", "minor_scratches" })));
        Assert.Equal(HttpStatusCode.BadRequest, two.Status);

        var unknown = await api.PostAsync("/api/quotes/calculate", new { variantId = phone.VariantId, optionIds = new[] { 999999 } });
        Assert.Equal(HttpStatusCode.BadRequest, unknown.Status);
    }

    [DatabaseFact]
    public async Task An_unknown_phone_variant_is_a_404()
    {
        var r = await fx.NewClient().PostAsync("/api/quotes/calculate", new { variantId = 999999, optionIds = new[] { 1 } });
        Assert.Equal(HttpStatusCode.NotFound, r.Status);
    }

    [DatabaseFact]
    public async Task Calculating_is_rate_limited_per_ip()
    {
        var api = fx.NewClient();
        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < 40; i++) statuses.Add((await api.PostAsync("/api/quotes/calculate", new { variantId = 999999, optionIds = new[] { 1 } })).Status);
        Assert.Contains(HttpStatusCode.TooManyRequests, statuses);              // limit is 30 per minute
        Assert.Equal(HttpStatusCode.OK, (await fx.NewClient().GetAsync("/api/brands")).Status);   // other visitors are unaffected
    }
}
