using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Xunit;
using static MobileBuyback.Tests.Integration.ApiClient;

namespace MobileBuyback.Tests.Integration;

[Collection("api")]
public class WorkflowTests(ApiFixture fx)
{
    private static readonly Photo GoodPhoto = new("front.jpg", "image/jpeg", JpegBytes);

    /// <summary>Creates a brand-new brand/model/version through the admin API, so these tests never disturb the seeded phones.</summary>
    private async Task<(Flow.Phone Phone, int VariantId, int BrandId)> OwnPhoneAsync(string token, decimal basePrice = 10000m)
    {
        var admin = fx.NewClient();
        var tag = Guid.NewGuid().ToString("N")[..8];
        var brand = await admin.PostAsync("/api/admin/brands", new { name = "TB-" + tag, isActive = true, sortOrder = 99 }, token);
        Assert.Equal(HttpStatusCode.Created, brand.Status);
        var model = await admin.PostAsync("/api/admin/devices", new { brandId = brand["id"].GetInt32(), name = "Model-" + tag, releaseYear = 2024, isActive = true }, token);
        Assert.Equal(HttpStatusCode.Created, model.Status);
        var variant = await admin.PostAsync("/api/admin/variants", new { deviceModelId = model["id"].GetInt32(), ramGb = 8, storageGb = 128, baseBuybackValue = basePrice, isActive = true }, token);
        Assert.Equal(HttpStatusCode.Created, variant.Status);
        return (new Flow.Phone(variant["id"].GetInt32(), model["id"].GetInt32()), variant["id"].GetInt32(), brand["id"].GetInt32());
    }

    private async Task<int> RequestIdAsync(ApiClient admin, string token, string reference)
    {
        var list = await admin.GetAsync($"/api/admin/buyback-requests?search={reference}", token);
        return list["items"][0].GetProperty("id").GetInt32();
    }

    [DatabaseFact]
    public async Task A_customer_request_flows_all_the_way_to_the_admin_with_private_photos()
    {
        var token = await fx.SeedAdminTokenAsync();
        var (phone, _, _) = await OwnPhoneAsync(token);
        var customer = fx.NewClient();
        var ids = await Flow.OptionIdsAsync(customer, Flow.With(("screen", new[] { "minor_scratches" })));

        var res = await customer.SubmitAsync(Flow.Payload(phone.VariantId, ids, expected: 9700m), GoodPhoto);
        Assert.Equal(HttpStatusCode.Created, res.Status);
        Assert.Matches(new Regex(@"^MB-\d{4}-[2-9A-HJKMNP-Z]{6}$"), res["reference"].GetString()!);
        Assert.Equal(9700m, res["estimatedValue"].GetDecimal());
        Assert.False(string.IsNullOrEmpty(res["statusToken"].GetString()));

        var admin = fx.NewClient();
        var id = await RequestIdAsync(admin, token, res["reference"].GetString()!);
        var detail = await admin.GetAsync($"/api/admin/buyback-requests/{id}", token);
        Assert.Equal("New", detail["status"].GetString());
        Assert.Equal("Asha Verma", detail["customerName"].GetString());
        Assert.Equal("9876543210", detail["customerMobile"].GetString());          // normalised
        Assert.Equal(9700m, detail["quote"].GetProperty("finalEstimate").GetDecimal());
        Assert.Equal(Flow.Perfect.Count, detail["quote"].GetProperty("answers").GetArrayLength());
        Assert.Equal(1, detail["photos"].GetArrayLength());
        Assert.Equal(1, detail["history"].GetArrayLength());

        var photoId = detail["photos"][0].GetProperty("id").GetInt32();
        Assert.Equal(HttpStatusCode.Unauthorized, (await customer.GetAsync($"/api/admin/buyback-requests/{id}/photos/{photoId}")).Status);   // private
        var photo = await admin.GetAsync($"/api/admin/buyback-requests/{id}/photos/{photoId}", token);
        Assert.Equal(HttpStatusCode.OK, photo.Status);
        Assert.Equal("image/jpeg", photo.Raw.Content.Headers.ContentType!.MediaType);
        Assert.Equal(JpegBytes, await photo.Raw.Content.ReadAsByteArrayAsync());
        Assert.Equal("nosniff", photo.Raw.Headers.GetValues("X-Content-Type-Options").Single());

        var stored = Directory.GetFiles(fx.Factory.UploadDir);
        Assert.Equal(1, stored.Length);
        Assert.DoesNotContain("front", Path.GetFileName(stored[0]));                 // random name, not the customer's
    }

    [DatabaseFact]
    public async Task Bad_submissions_are_refused_and_save_nothing()
    {
        var token = await fx.SeedAdminTokenAsync();
        var (phone, _, _) = await OwnPhoneAsync(token);
        var ids = await Flow.OptionIdsAsync(fx.NewClient(), Flow.Perfect);
        var filesBefore = Directory.Exists(fx.Factory.UploadDir) ? Directory.GetFiles(fx.Factory.UploadDir).Length : 0;
        var requestsBefore = (await fx.NewClient().GetAsync("/api/admin/buyback-requests", token))["totalCount"].GetInt32();

        async Task<HttpStatusCode> Try(object payload, params Photo[] photos) => (await fx.NewClient().SubmitAsync(payload, photos)).Status;

        Assert.Equal(HttpStatusCode.BadRequest, await Try(Flow.Payload(phone.VariantId, ids, consent: false)));
        Assert.Equal(HttpStatusCode.BadRequest, await Try(Flow.Payload(phone.VariantId, ids, mobile: "12345")));
        Assert.Equal(HttpStatusCode.BadRequest, await Try(Flow.Payload(phone.VariantId, ids), new Photo("virus.exe", "application/octet-stream", new byte[] { 0x4D, 0x5A, 0, 0 })));
        Assert.Equal(HttpStatusCode.BadRequest, await Try(Flow.Payload(phone.VariantId, ids), new Photo("page.jpg", "image/jpeg", Encoding.UTF8.GetBytes("<html><script>alert(1)</script></html>"))));
        Assert.Equal(HttpStatusCode.BadRequest, await Try(Flow.Payload(phone.VariantId, ids), Enumerable.Range(0, 6).Select(_ => GoodPhoto).ToArray()));
        var big = new byte[5 * 1024 * 1024 + 1]; Array.Copy(JpegBytes, big, JpegBytes.Length);
        Assert.Equal(HttpStatusCode.BadRequest, await Try(Flow.Payload(phone.VariantId, ids), new Photo("big.jpg", "image/jpeg", big)));
        Assert.Equal(HttpStatusCode.BadRequest, await Try(Flow.Payload(phone.VariantId, ids.Take(2).ToArray())));       // unanswered questions
        Assert.Equal(HttpStatusCode.NotFound, await Try(Flow.Payload(999999, ids)));

        var filesAfter = Directory.Exists(fx.Factory.UploadDir) ? Directory.GetFiles(fx.Factory.UploadDir).Length : 0;
        Assert.Equal(filesBefore, filesAfter);                                    // no orphaned uploads
        var requestsAfter = (await fx.NewClient().GetAsync("/api/admin/buyback-requests", token))["totalCount"].GetInt32();
        Assert.Equal(requestsBefore, requestsAfter);                              // nothing was saved
    }

    [DatabaseFact]
    public async Task A_changed_estimate_is_reported_instead_of_silently_saved()
    {
        var token = await fx.SeedAdminTokenAsync();
        var (phone, _, _) = await OwnPhoneAsync(token);
        var customer = fx.NewClient();
        var ids = await Flow.OptionIdsAsync(customer, Flow.Perfect);
        var r = await customer.SubmitAsync(Flow.Payload(phone.VariantId, ids, expected: 12345m));     // the browser "saw" a different number
        Assert.Equal(HttpStatusCode.Conflict, r.Status);
        Assert.Equal(10000m, r["currentEstimate"].GetDecimal());
    }

    [DatabaseFact]
    public async Task An_ineligible_phone_cannot_be_submitted()
    {
        var token = await fx.SeedAdminTokenAsync();
        var (phone, _, _) = await OwnPhoneAsync(token);
        var customer = fx.NewClient();
        var ids = await Flow.OptionIdsAsync(customer, Flow.With(("eligibility", new[] { "frp_lock" })));
        var r = await customer.SubmitAsync(Flow.Payload(phone.VariantId, ids));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, r.Status);
    }

    [DatabaseFact]
    public async Task Submitting_is_rate_limited_per_ip()
    {
        var api = fx.NewClient();
        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < 7; i++) statuses.Add((await api.SubmitAsync(Flow.Payload(999999, new[] { 1 }))).Status);
        Assert.Contains(HttpStatusCode.TooManyRequests, statuses);        // limit is 5 per 10 minutes
    }

    [DatabaseFact]
    public async Task Status_check_needs_the_private_token()
    {
        var token = await fx.SeedAdminTokenAsync();
        var (phone, _, _) = await OwnPhoneAsync(token);
        var customer = fx.NewClient();
        var res = await customer.SubmitAsync(Flow.Payload(phone.VariantId, await Flow.OptionIdsAsync(customer, Flow.Perfect)));
        var reference = res["reference"].GetString()!;
        var statusToken = res["statusToken"].GetString()!;

        Task<Reply> Status(string r, string? t) =>
            fx.NewClient().GetAsync($"/api/buyback-requests/{r}/status", null, t is null ? null : new Dictionary<string, string> { ["X-Status-Token"] = t });

        var ok = await Status(reference, statusToken);
        Assert.Equal(HttpStatusCode.OK, ok.Status);
        Assert.Equal("New", ok["status"].GetString());
        var wrongToken = await Status(reference, "wrong-token");
        var unknownRef = await Status("MB-2026-ZZZZZZ", statusToken);
        var noToken = await Status(reference, null);
        Assert.Equal(HttpStatusCode.NotFound, wrongToken.Status);
        Assert.Equal(HttpStatusCode.NotFound, unknownRef.Status);
        Assert.Equal(HttpStatusCode.NotFound, noToken.Status);
        Assert.Equal(wrongToken["title"].GetString(), unknownRef["title"].GetString());     // cannot tell which part was wrong
    }

    [DatabaseFact]
    public async Task A_saved_quote_never_changes_when_prices_and_rules_are_edited_later()
    {
        var token = await fx.SeedAdminTokenAsync();
        var (phone, variantId, _) = await OwnPhoneAsync(token);
        var customer = fx.NewClient();
        var ids = await Flow.OptionIdsAsync(customer, Flow.With(("screen", new[] { "minor_scratches" })));
        var res = await customer.SubmitAsync(Flow.Payload(phone.VariantId, ids));
        var admin = fx.NewClient();
        var id = await RequestIdAsync(admin, token, res["reference"].GetString()!);
        var before = (await admin.GetAsync($"/api/admin/buyback-requests/{id}", token))["quote"].GetRawText();

        // The owner halves the base price...
        var put = await admin.PutAsync($"/api/admin/variants/{variantId}", new { deviceModelId = phone.ModelId, ramGb = 8, storageGb = 128, baseBuybackValue = 5000m, isActive = true }, token);
        Assert.Equal(HttpStatusCode.OK, put.Status);
        // ...and adds a model-specific 10% rule for the same answer.
        var optionId = ids[0];
        var rule = await admin.PostAsync("/api/admin/pricing-rules", new
        {
            conditionOptionId = optionId, deviceModelId = phone.ModelId, name = "Test extra scratches", kind = "Deduction", valueKind = "Percentage", value = 10m, isActive = true,
        }, token);
        Assert.Equal(HttpStatusCode.Created, rule.Status);

        var after = (await admin.GetAsync($"/api/admin/buyback-requests/{id}", token))["quote"].GetRawText();
        Assert.Equal(before, after);                                               // the saved snapshot is untouched

        var fresh = await Flow.CalculateAsync(customer, phone, Flow.With(("screen", new[] { "minor_scratches" })));
        Assert.Equal(4350m, fresh["estimatedValue"].GetDecimal());                 // 5000 - 3% (150) - 10% (500) = 4350
    }

    [DatabaseFact]
    public async Task Offer_acceptance_payments_and_completion_follow_the_rules()
    {
        var token = await fx.SeedAdminTokenAsync();
        var (phone, _, _) = await OwnPhoneAsync(token);
        var customer = fx.NewClient();
        var res = await customer.SubmitAsync(Flow.Payload(phone.VariantId, await Flow.OptionIdsAsync(customer, Flow.Perfect)));
        var admin = fx.NewClient();
        var id = await RequestIdAsync(admin, token, res["reference"].GetString()!);
        var url = $"/api/admin/buyback-requests/{id}";

        // offer: a different amount needs a reason
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsync($"{url}/offer", new { amount = 9000m }, token)).Status);
        var offer = await admin.PutAsync($"{url}/offer", new { amount = 9000m, reason = "Back glass chipped" }, token);
        Assert.Equal(HttpStatusCode.OK, offer.Status);
        Assert.Equal("OfferMade", offer["status"].GetString());
        Assert.Equal(9000m, offer["finalOfferAmount"].GetDecimal());
        Assert.Equal(10000m, offer["estimatedAmount"].GetDecimal());               // both numbers preserved

        // status rules
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PutAsync($"{url}/status", new { status = "Completed" }, token)).Status);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsync($"{url}/payments", new { amount = 100m, method = "Cash" }, token)).Status);   // not accepted yet
        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsync($"{url}/status", new { status = "Accepted", note = "Agreed in shop" }, token)).Status);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PutAsync($"{url}/offer", new { amount = 8000m, reason = "x" }, token)).Status);          // locked after acceptance

        // no money without the seller's ID proof
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsync($"{url}/payments", new { amount = 100m, method = "Cash" }, token)).Status);
        await fx.AddIdProofAsync(id);

        // payments
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsync($"{url}/payments", new { amount = 9500m, method = "Cash" }, token)).Status);     // more than the offer
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsync($"{url}/payments", new { amount = 100m, method = "Upi" }, token)).Status);       // UPI needs a reference
        var p1 = await admin.PostAsync($"{url}/payments", new { amount = 4000m, method = "Upi", paymentReference = "UPI-777" }, token);
        Assert.Equal(HttpStatusCode.OK, p1.Status);
        Assert.Equal(4000m, p1["totalPaid"].GetDecimal());
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsync($"{url}/payments", new { amount = 100m, method = "Upi", paymentReference = "upi-777" }, token)).Status);   // duplicate
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PutAsync($"{url}/status", new { status = "Completed" }, token)).Status);                // not fully paid
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PutAsync($"{url}/status", new { status = "Cancelled", note = "changed mind" }, token)).Status);   // money already paid

        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsync($"{url}/payments", new { amount = 5000m, method = "Cash", notes = "Counter" }, token)).Status);
        var done = await admin.PutAsync($"{url}/status", new { status = "Completed" }, token);
        Assert.Equal(HttpStatusCode.OK, done.Status);
        Assert.Equal("Completed", done["status"].GetString());
        Assert.Equal(0, done["allowedStatuses"].GetArrayLength());
        Assert.Equal(2, done["payments"].GetArrayLength());
        Assert.True(done["history"].GetArrayLength() >= 6);                         // every step is in the audit trail

        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsync($"{url}/payments", new { amount = 1m, method = "Cash" }, token)).Status);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PutAsync($"{url}/status", new { status = "UnderReview" }, token)).Status);

        var dash = await admin.GetAsync("/api/admin/dashboard", token);
        Assert.True(dash["counts"].GetProperty("completed").GetInt32() >= 1);
    }

    [DatabaseFact]
    public async Task A_version_with_customer_requests_cannot_be_changed_or_deleted()
    {
        var token = await fx.SeedAdminTokenAsync();
        var (phone, variantId, _) = await OwnPhoneAsync(token);
        var customer = fx.NewClient();
        await customer.SubmitAsync(Flow.Payload(phone.VariantId, await Flow.OptionIdsAsync(customer, Flow.Perfect)));
        var admin = fx.NewClient();
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PutAsync($"/api/admin/variants/{variantId}", new { deviceModelId = phone.ModelId, ramGb = 12, storageGb = 128, baseBuybackValue = 10000m, isActive = true }, token)).Status);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.DeleteAsync($"/api/admin/variants/{variantId}", token)).Status);
        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsync($"/api/admin/variants/{variantId}", new { deviceModelId = phone.ModelId, ramGb = 8, storageGb = 128, baseBuybackValue = 9000m, isActive = true }, token)).Status);   // price may change
        Assert.Equal(HttpStatusCode.Conflict, (await admin.DeleteAsync($"/api/admin/devices/{phone.ModelId}", token)).Status);
    }
}
