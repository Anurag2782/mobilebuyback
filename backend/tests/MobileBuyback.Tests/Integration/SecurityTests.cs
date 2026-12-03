using System.Net;
using System.Security.Cryptography;
using System.Text;
using Xunit;

namespace MobileBuyback.Tests.Integration;

[Collection("api")]
public class SecurityTests(ApiFixture fx)
{
    private static readonly string[] AdminGetUrls =
    {
        "/api/admin/dashboard", "/api/admin/buyback-requests", "/api/admin/buyback-requests/1", "/api/admin/brands", "/api/admin/devices",
        "/api/admin/variants", "/api/admin/condition-questions", "/api/admin/pricing-rules", "/api/admin/pricing-settings",
        "/api/admin/pricing-audit", "/api/admin/auth/me", "/api/admin/buyback-requests/1/photos/1",
    };

    [DatabaseFact]
    public async Task Every_admin_endpoint_refuses_callers_without_a_valid_token()
    {
        var api = fx.NewClient();
        foreach (var url in AdminGetUrls)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await api.GetAsync(url)).Status);
            Assert.Equal(HttpStatusCode.Unauthorized, (await api.GetAsync(url, "not-a-real-token")).Status);
        }
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.PutAsync("/api/admin/buyback-requests/1/status", new { status = "UnderReview" })).Status);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.PostAsync("/api/admin/brands", new { name = "Hacked" })).Status);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.DeleteAsync("/api/admin/pricing-rules/1")).Status);
    }

    private static string B64(byte[] b) => Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    private static string B64(string s) => B64(Encoding.UTF8.GetBytes(s));

    private static string Forge(string alg, string? signingKey)
    {
        var exp = DateTimeOffset.UtcNow.AddHours(1).ToUnixTimeSeconds();
        var header = B64($"{{\"alg\":\"{alg}\",\"typ\":\"JWT\"}}");
        var payload = B64($"{{\"sub\":\"1\",\"tv\":\"1\",\"role\":\"Admin\",\"iss\":\"mobilebuyback\",\"aud\":\"mobilebuyback-admin\",\"exp\":{exp}}}");
        var unsigned = $"{header}.{payload}";
        var sig = signingKey is null ? "" : B64(HMACSHA256.HashData(Encoding.UTF8.GetBytes(signingKey), Encoding.UTF8.GetBytes(unsigned)));
        return $"{unsigned}.{sig}";
    }

    [DatabaseFact]
    public async Task A_token_signed_with_some_other_key_is_refused()
    {
        var forged = Forge("HS256", "this-is-an-attackers-key-0123456789abcdef");
        Assert.Equal(HttpStatusCode.Unauthorized, (await fx.NewClient().GetAsync("/api/admin/dashboard", forged)).Status);
    }

    [DatabaseFact]
    public async Task A_token_with_no_signature_algorithm_none_is_refused()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await fx.NewClient().GetAsync("/api/admin/dashboard", Forge("none", null))).Status);
    }

    [DatabaseFact]
    public async Task Wrong_password_and_unknown_email_give_the_same_answer()
    {
        var wrong = await fx.NewClient().PostAsync("/api/admin/auth/login", new { email = ApiFactory.SeedAdminEmail, password = "definitely-wrong" });
        var ghost = await fx.NewClient().PostAsync("/api/admin/auth/login", new { email = "nobody@test.local", password = "definitely-wrong" });
        Assert.Equal(HttpStatusCode.Unauthorized, wrong.Status);
        Assert.Equal(HttpStatusCode.Unauthorized, ghost.Status);
        Assert.Equal(wrong["detail"].GetString(), ghost["detail"].GetString());
    }

    [DatabaseFact]
    public async Task Login_needs_both_fields()
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await fx.NewClient().PostAsync("/api/admin/auth/login", new { email = "", password = "" })).Status);
    }

    [DatabaseFact]
    public async Task Five_wrong_passwords_lock_the_account_even_for_the_right_password()
    {
        var admin = await fx.CreateAdminAsync("RightPassw0rd!");
        for (var i = 0; i < 5; i++)    // a new client (new IP) each time, so this tests the account lock, not the rate limit
            Assert.Equal(HttpStatusCode.Unauthorized, (await fx.NewClient().PostAsync("/api/admin/auth/login", new { email = admin.Email, password = "wrong-" + i })).Status);
        var rightButLocked = await fx.NewClient().PostAsync("/api/admin/auth/login", new { email = admin.Email, password = "RightPassw0rd!" });
        Assert.Equal(HttpStatusCode.Unauthorized, rightButLocked.Status);
    }

    [DatabaseFact]
    public async Task Login_attempts_are_rate_limited_per_ip()
    {
        var api = fx.NewClient();
        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < 8; i++) statuses.Add((await api.PostAsync("/api/admin/auth/login", new { email = "nobody@test.local", password = "x" })).Status);
        Assert.Contains(HttpStatusCode.TooManyRequests, statuses);     // limit is 5 per minute
    }

    [DatabaseFact]
    public async Task Logging_out_makes_the_token_useless_immediately()
    {
        var admin = await fx.CreateAdminAsync("RightPassw0rd!");
        var api = fx.NewClient();
        var token = await api.LoginAsync(admin.Email, "RightPassw0rd!");
        Assert.Equal(HttpStatusCode.OK, (await api.GetAsync("/api/admin/dashboard", token)).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await api.PostAsync("/api/admin/auth/logout", null, token)).Status);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.GetAsync("/api/admin/dashboard", token)).Status);
    }

    [DatabaseFact]
    public async Task Changing_the_password_signs_out_old_tokens_and_returns_a_fresh_one()
    {
        var admin = await fx.CreateAdminAsync("OldPassw0rd!!");
        var api = fx.NewClient();
        var oldToken = await api.LoginAsync(admin.Email, "OldPassw0rd!!");

        var wrongCurrent = await api.PostAsync("/api/admin/auth/change-password", new { currentPassword = "nope", newPassword = "NewPassw0rd!!" }, oldToken);
        Assert.Equal(HttpStatusCode.BadRequest, wrongCurrent.Status);
        var weak = await api.PostAsync("/api/admin/auth/change-password", new { currentPassword = "OldPassw0rd!!", newPassword = "short1" }, oldToken);
        Assert.Equal(HttpStatusCode.BadRequest, weak.Status);

        var changed = await api.PostAsync("/api/admin/auth/change-password", new { currentPassword = "OldPassw0rd!!", newPassword = "NewPassw0rd!!" }, oldToken);
        Assert.Equal(HttpStatusCode.OK, changed.Status);
        var freshToken = changed["token"].GetString()!;

        Assert.Equal(HttpStatusCode.Unauthorized, (await api.GetAsync("/api/admin/dashboard", oldToken)).Status);
        Assert.Equal(HttpStatusCode.OK, (await api.GetAsync("/api/admin/dashboard", freshToken)).Status);
        Assert.Equal(HttpStatusCode.Unauthorized, (await fx.NewClient().PostAsync("/api/admin/auth/login", new { email = admin.Email, password = "OldPassw0rd!!" })).Status);
    }

    [DatabaseFact]
    public async Task A_deactivated_admin_loses_access_immediately()
    {
        var admin = await fx.CreateAdminAsync("RightPassw0rd!");
        var api = fx.NewClient();
        var token = await api.LoginAsync(admin.Email, "RightPassw0rd!");
        Assert.Equal(HttpStatusCode.OK, (await api.GetAsync("/api/admin/auth/me", token)).Status);
        await fx.SetAdminActiveAsync(admin.Id, false);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.GetAsync("/api/admin/auth/me", token)).Status);
    }

    [DatabaseFact]
    public async Task Error_responses_never_reveal_internal_details()
    {
        var r = await fx.NewClient().GetAsync("/api/devices/99999999/variants");
        Assert.Equal(HttpStatusCode.NotFound, r.Status);
        Assert.DoesNotContain("Exception", r.Text);
        Assert.DoesNotContain("   at ", r.Text);   // no stack traces
    }
}
