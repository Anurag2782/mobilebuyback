using System.Net;
using Xunit;

namespace MobileBuyback.Tests.Integration;

[Collection("api")]
public class AdminManagementTests(ApiFixture fx)
{
    [DatabaseFact]
    public async Task Catalogue_changes_show_up_for_customers_and_inactive_items_disappear()
    {
        var token = await fx.SeedAdminTokenAsync();
        var admin = fx.NewClient(); var customer = fx.NewClient();
        var name = "Brand-" + Guid.NewGuid().ToString("N")[..8];

        var brand = await admin.PostAsync("/api/admin/brands", new { name, isActive = true, sortOrder = 50 }, token);
        Assert.Equal(HttpStatusCode.Created, brand.Status);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsync("/api/admin/brands", new { name = name.ToUpperInvariant(), isActive = true }, token)).Status);   // duplicate, any case
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsync("/api/admin/brands", new { name = "   " }, token)).Status);

        var brandId = brand["id"].GetInt32();
        var model = await admin.PostAsync("/api/admin/devices", new { brandId, name = "X1", releaseYear = 2025, isActive = true }, token);
        var modelId = model["id"].GetInt32();
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsync("/api/admin/devices", new { brandId, name = "x1" }, token)).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsync("/api/admin/devices", new { brandId, name = "Old", releaseYear = 1990 }, token)).Status);

        // a brand with no sellable version is not shown to customers
        Assert.DoesNotContain(name, (await customer.GetAsync("/api/brands")).Text);
        var variant = await admin.PostAsync("/api/admin/variants", new { deviceModelId = modelId, ramGb = 6, storageGb = 128, baseBuybackValue = 12000m, isActive = true }, token);
        Assert.Equal(HttpStatusCode.Created, variant.Status);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsync("/api/admin/variants", new { deviceModelId = modelId, ramGb = 6, storageGb = 128, baseBuybackValue = 1m }, token)).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsync("/api/admin/variants", new { deviceModelId = modelId, ramGb = 0, storageGb = 128, baseBuybackValue = 1m }, token)).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsync("/api/admin/variants", new { deviceModelId = modelId, ramGb = 8, storageGb = 128, baseBuybackValue = -5m }, token)).Status);
        Assert.Contains(name, (await customer.GetAsync("/api/brands")).Text);

        // hide the model: gone for customers, still visible to the admin
        var hide = await admin.PutAsync($"/api/admin/devices/{modelId}", new { brandId, name = "X1", releaseYear = 2025, isActive = false }, token);
        Assert.Equal(HttpStatusCode.OK, hide.Status);
        Assert.Equal(HttpStatusCode.NotFound, (await customer.GetAsync($"/api/devices/{modelId}/variants")).Status);
        Assert.DoesNotContain(name, (await customer.GetAsync("/api/brands")).Text);
        Assert.Contains("X1", (await admin.GetAsync($"/api/admin/devices?brandId={brandId}", token)).Text);

        // safe deletion order
        Assert.Equal(HttpStatusCode.Conflict, (await admin.DeleteAsync($"/api/admin/brands/{brandId}", token)).Status);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.DeleteAsync($"/api/admin/devices/{modelId}", token)).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/api/admin/variants/{variant["id"].GetInt32()}", token)).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/api/admin/devices/{modelId}", token)).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/api/admin/brands/{brandId}", token)).Status);
    }

    [DatabaseFact]
    public async Task Pricing_rule_changes_take_effect_bump_the_version_and_are_audited()
    {
        var token = await fx.SeedAdminTokenAsync();
        var admin = fx.NewClient(); var customer = fx.NewClient();
        var tag = Guid.NewGuid().ToString("N")[..8];
        var brandId = (await admin.PostAsync("/api/admin/brands", new { name = "PB-" + tag, isActive = true }, token))["id"].GetInt32();
        var modelId = (await admin.PostAsync("/api/admin/devices", new { brandId, name = "PM-" + tag, isActive = true }, token))["id"].GetInt32();
        var variantId = (await admin.PostAsync("/api/admin/variants", new { deviceModelId = modelId, ramGb = 8, storageGb = 256, baseBuybackValue = 20000m, isActive = true }, token))["id"].GetInt32();
        var phone = new Flow.Phone(variantId, modelId);
        var answers = Flow.With(("body", new[] { "minor_dents" }));              // seeded: 5% = 1000
        var optionId = (await Flow.OptionIdsAsync(customer, new Dictionary<string, string[]> { ["body"] = new[] { "minor_dents" } }))[0];

        var versionBefore = (await admin.GetAsync("/api/admin/pricing-settings", token))["pricingVersion"].GetInt32();
        Assert.Equal(19000m, (await Flow.CalculateAsync(customer, phone, answers))["estimatedValue"].GetDecimal());

        var rule = await admin.PostAsync("/api/admin/pricing-rules", new { conditionOptionId = optionId, deviceModelId = modelId, name = "Extra dent charge", kind = "Deduction", valueKind = "Fixed", value = 500m, isActive = true }, token);
        Assert.Equal(HttpStatusCode.Created, rule.Status);
        var ruleId = rule["id"].GetInt32();
        Assert.Equal(18500m, (await Flow.CalculateAsync(customer, phone, answers))["estimatedValue"].GetDecimal());          // 20000 - 1000 - 500

        await admin.PutAsync($"/api/admin/pricing-rules/{ruleId}", new { conditionOptionId = optionId, deviceModelId = modelId, name = "Extra dent charge", kind = "Deduction", valueKind = "Fixed", value = 500m, isActive = false }, token);
        Assert.Equal(19000m, (await Flow.CalculateAsync(customer, phone, answers))["estimatedValue"].GetDecimal());          // switched off

        var versionAfter = (await admin.GetAsync("/api/admin/pricing-settings", token))["pricingVersion"].GetInt32();
        Assert.True(versionAfter >= versionBefore + 2);

        var audit = await admin.GetAsync("/api/admin/pricing-audit?page=1&pageSize=50", token);
        var forRule = audit["items"].EnumerateArray().Where(a => a.TryGetProperty("pricingRuleId", out var p) && p.ValueKind == System.Text.Json.JsonValueKind.Number && p.GetInt32() == ruleId).ToList();
        Assert.True(forRule.Count >= 2);
        Assert.Contains(forRule, a => a.GetProperty("action").GetString() == "Created");
        Assert.Contains(forRule, a => a.GetProperty("action").GetString() == "Updated" && a.GetProperty("beforeJson").GetString()!.Contains("\"isActive\":true"));

        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/api/admin/pricing-rules/{ruleId}", token)).Status);
    }

    [DatabaseFact]
    public async Task Invalid_pricing_rules_and_limits_are_refused()
    {
        var token = await fx.SeedAdminTokenAsync();
        var admin = fx.NewClient();
        var optionId = (await Flow.OptionIdsAsync(admin, new Dictionary<string, string[]> { ["screen"] = new[] { "minor_scratches" } }))[0];
        var versionBefore = (await admin.GetAsync("/api/admin/pricing-settings", token))["pricingVersion"].GetInt32();

        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsync("/api/admin/pricing-rules", new { conditionOptionId = optionId, name = "Zero", kind = "Deduction", valueKind = "Percentage", value = 0m }, token)).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsync("/api/admin/pricing-rules", new { conditionOptionId = optionId, name = "Over 100", kind = "Deduction", valueKind = "Percentage", value = 150m }, token)).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsync("/api/admin/pricing-rules", new { conditionOptionId = optionId, name = "No message", kind = "Ineligible" }, token)).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsync("/api/admin/pricing-rules", new { conditionOptionId = optionId, requiresConditionOptionId = optionId, name = "Self", kind = "Bonus", valueKind = "Fixed", value = 5m }, token)).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsync("/api/admin/pricing-rules", new { conditionOptionId = 999999, name = "Nowhere", kind = "Deduction", valueKind = "Fixed", value = 5m }, token)).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsync("/api/admin/pricing-settings", new { maxDeductionPercent = 150m, maxBonusPercent = 10m, minimumEstimateAmount = 0m, percentageBonusesEnabled = true, disclaimer = "x" }, token)).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.DeleteAsync("/api/admin/pricing-rules/999999", token)).Status);

        var versionAfter = (await admin.GetAsync("/api/admin/pricing-settings", token))["pricingVersion"].GetInt32();
        Assert.Equal(versionBefore, versionAfter);                                  // failed saves never bump the version
    }

    [DatabaseFact]
    public async Task Questionnaire_edits_reach_customers()
    {
        var token = await fx.SeedAdminTokenAsync();
        var admin = fx.NewClient(); var customer = fx.NewClient();
        var q = await admin.PostAsync("/api/admin/condition-questions", new { text = "Is the back glass cracked?", category = "Body", selectionType = "Single", isRequired = false, isActive = true, sortOrder = 99 }, token);
        Assert.Equal(HttpStatusCode.Created, q.Status);
        var qId = q["id"].GetInt32();
        // a question with no answers is not shown to customers
        Assert.DoesNotContain("back glass", (await customer.GetAsync("/api/condition-questions")).Text);
        var opt = await admin.PostAsync($"/api/admin/condition-questions/{qId}/options", new { label = "No", isActive = true, sortOrder = 1 }, token);
        Assert.Equal(HttpStatusCode.Created, opt.Status);
        Assert.Contains("back glass", (await customer.GetAsync("/api/condition-questions")).Text);

        await admin.PutAsync($"/api/admin/condition-questions/{qId}", new { text = "Is the back glass cracked?", category = "Body", selectionType = "Single", isRequired = false, isActive = false, sortOrder = 99 }, token);
        Assert.DoesNotContain("back glass", (await customer.GetAsync("/api/condition-questions")).Text);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsync("/api/admin/condition-questions", new { text = "" }, token)).Status);
    }
}
