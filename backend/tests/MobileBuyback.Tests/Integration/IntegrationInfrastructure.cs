using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MobileBuyback.Api.Auth;
using MobileBuyback.Api.Data;
using MobileBuyback.Api.Domain.Entities;
using Npgsql;
using Xunit;

namespace MobileBuyback.Tests.Integration;

/// <summary>
/// Integration tests start the real API in memory and talk to a REAL PostgreSQL database.
/// They are skipped unless TEST_DB_CONNECTION is set, e.g.
///   Host=localhost;Port=5432;Username=dev;Password=dev_only_password;Database=postgres
/// (a temporary database is created for the run and dropped afterwards).
/// </summary>
public sealed class DatabaseFactAttribute : FactAttribute
{
    public DatabaseFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("TEST_DB_CONNECTION")))
            Skip = "Set TEST_DB_CONNECTION to a PostgreSQL connection string to run the integration tests.";
    }
}

public sealed class ApiFactory : WebApplicationFactory<Program>
{
    public const string SeedAdminEmail = "seed-admin@test.local";
    public const string SeedAdminPassword = "SeedAdminPassw0rd!";
    private readonly string _dbName = "mbb_test_" + Guid.NewGuid().ToString("N")[..12];
    private readonly string _adminConnection;
    public string UploadDir { get; } = Path.Combine(Path.GetTempPath(), "mbb-uploads-" + Guid.NewGuid().ToString("N"));

    public ApiFactory()
    {
        var baseCs = Environment.GetEnvironmentVariable("TEST_DB_CONNECTION")!;
        _adminConnection = baseCs;
        var cs = new NpgsqlConnectionStringBuilder(baseCs) { Database = _dbName }.ConnectionString;
        // Environment variables have the highest priority and are read by the app at startup.
        Environment.SetEnvironmentVariable("ConnectionStrings__Default", cs);
        Environment.SetEnvironmentVariable("AdminSeed__Email", SeedAdminEmail);
        Environment.SetEnvironmentVariable("AdminSeed__Password", SeedAdminPassword);
        Environment.SetEnvironmentVariable("Seed__SampleCatalogue", "true");
        Environment.SetEnvironmentVariable("Uploads__Path", UploadDir);
        Environment.SetEnvironmentVariable("Uploads__MinCustomerPhotos", "0");   // most tests submit without photos
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder) => builder.UseEnvironment("Development");

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (!disposing) return;
        try
        {
            NpgsqlConnection.ClearAllPools();
            using var conn = new NpgsqlConnection(_adminConnection);
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = $"DROP DATABASE IF EXISTS \"{_dbName}\" WITH (FORCE)";
            cmd.ExecuteNonQuery();
        }
        catch { /* best effort */ }
        try { if (Directory.Exists(UploadDir)) Directory.Delete(UploadDir, true); } catch { }
    }
}

/// <summary>One real API + database shared by all integration tests (they run one after another).</summary>
public sealed class ApiFixture : IDisposable
{
    private readonly Lazy<ApiFactory> _factory = new(() => new ApiFactory());
    private string? _seedToken;
    public ApiFactory Factory => _factory.Value;
    public void Dispose() { if (_factory.IsValueCreated) _factory.Value.Dispose(); }

    public ApiClient NewClient() => new(Factory.CreateClient());

    /// <summary>Logs the seeded owner in once and reuses the token.</summary>
    public async Task<string> SeedAdminTokenAsync()
    {
        if (_seedToken is not null) return _seedToken;
        var c = NewClient();
        _seedToken = await c.LoginAsync(ApiFactory.SeedAdminEmail, ApiFactory.SeedAdminPassword);
        return _seedToken;
    }

    /// <summary>Creates an extra admin directly in the database (so tests can lock, deactivate or change them freely).</summary>
    public async Task<AdminUser> CreateAdminAsync(string password)
    {
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<AdminPasswordHasher>();
        var email = $"admin-{Guid.NewGuid():N}@test.local";
        var admin = new AdminUser { Email = email, NormalizedEmail = email, DisplayName = "Test Admin" };
        admin.PasswordHash = hasher.Hash(admin, password);
        db.AdminUsers.Add(admin);
        await db.SaveChangesAsync();
        return admin;
    }

    /// <summary>Puts ID proof on a request (required before any payment).</summary>
    public async Task AddIdProofAsync(int requestId)
    {
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var r = await db.BuybackRequests.FirstAsync(x => x.Id == requestId);
        r.IdType = "PAN"; r.IdNumber = "ABCDE1234F";
        db.InspectionPhotos.Add(new InspectionPhoto { BuybackRequestId = requestId, Kind = MobileBuyback.Api.Domain.Enums.EvidenceKind.IdProof,
            StoredFileName = "test.png", OriginalFileName = "test.png", ContentType = "image/png", SizeBytes = 1,
            UploadedBy = MobileBuyback.Api.Domain.Enums.ChangeSource.Admin, UploadedByName = "Test" });
        await db.SaveChangesAsync();
    }

    public async Task SetAdminActiveAsync(int adminId, bool active)
    {
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var admin = await db.AdminUsers.FirstAsync(a => a.Id == adminId);
        admin.IsActive = active;
        await db.SaveChangesAsync();
    }
}

[CollectionDefinition("api")]
public sealed class ApiCollection : ICollectionFixture<ApiFixture> { }

public record Reply(HttpStatusCode Status, JsonElement Json, string Text, HttpResponseMessage Raw)
{
    public JsonElement this[string name] => Json.GetProperty(name);
    public bool Is(HttpStatusCode s) => Status == s;
}

/// <summary>
/// A tiny HTTP helper. Every instance pretends to come from its own IP address (via X-Forwarded-For, exactly like Nginx
/// does in production), so the real rate limits can be tested without tests disturbing each other.
/// </summary>
public sealed class ApiClient
{
    private static int _counter;
    private readonly HttpClient _http;
    public string Ip { get; }

    public ApiClient(HttpClient http)
    {
        _http = http;
        var n = Interlocked.Increment(ref _counter);
        Ip = $"10.{(n >> 8) & 255}.{n & 255}.{Random.Shared.Next(1, 250)}";
    }

    public async Task<Reply> SendAsync(HttpMethod method, string url, HttpContent? body = null, string? token = null, IDictionary<string, string>? headers = null)
    {
        using var req = new HttpRequestMessage(method, url) { Content = body };
        req.Headers.Add("X-Forwarded-For", Ip);
        if (headers is not null) foreach (var (k, v) in headers) req.Headers.Add(k, v);
        if (token is not null) req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var res = await _http.SendAsync(req);
        var text = await res.Content.ReadAsStringAsync();
        JsonElement json = default;
        if (text.Length > 0 && (text[0] == '{' || text[0] == '[')) { try { json = JsonDocument.Parse(text).RootElement.Clone(); } catch (JsonException) { } }
        return new Reply(res.StatusCode, json, text, res);
    }

    public Task<Reply> GetAsync(string url, string? token = null, IDictionary<string, string>? headers = null) => SendAsync(HttpMethod.Get, url, null, token, headers);
    public Task<Reply> PostAsync(string url, object? body, string? token = null) => SendAsync(HttpMethod.Post, url, JsonBody(body), token);
    public Task<Reply> PutAsync(string url, object? body, string? token = null) => SendAsync(HttpMethod.Put, url, JsonBody(body), token);
    public Task<Reply> DeleteAsync(string url, string? token = null) => SendAsync(HttpMethod.Delete, url, null, token);

    private static StringContent JsonBody(object? body) =>
        new(JsonSerializer.Serialize(body ?? new { }, new JsonSerializerOptions(JsonSerializerDefaults.Web)), Encoding.UTF8, "application/json");

    public async Task<string> LoginAsync(string email, string password)
    {
        var r = await PostAsync("/api/admin/auth/login", new { email, password });
        Assert.True(r.Status == HttpStatusCode.OK, $"Login failed: {(int)r.Status} {r.Text}");
        return r["token"].GetString()!;
    }

    // ---------- multipart submission ----------
    public record Photo(string FileName, string ContentType, byte[] Bytes);
    public static readonly byte[] JpegBytes = { 0xFF, 0xD8, 0xFF, 0xE0, 0, 0x10, (byte)'J', (byte)'F', (byte)'I', (byte)'F', 0, 1, 1, 0, 0, 1, 0, 1, 0, 0 };

    public Task<Reply> SubmitAsync(object payload, params Photo[] photos)
    {
        var form = new MultipartFormDataContent { { new StringContent(JsonSerializer.Serialize(payload, new JsonSerializerOptions(JsonSerializerDefaults.Web)), Encoding.UTF8), "payload" } };
        foreach (var p in photos)
        {
            var part = new ByteArrayContent(p.Bytes);
            part.Headers.ContentType = new MediaTypeHeaderValue(p.ContentType);
            form.Add(part, "photos", p.FileName);
        }
        return SendAsync(HttpMethod.Post, "/api/buyback-requests", form);
    }
}

/// <summary>Reusable steps: find a phone, answer the questionnaire, submit.</summary>
public static class Flow
{
    public record Phone(int VariantId, int ModelId);

    /// <summary>The cheapest valid set of answers: a phone in excellent condition with nothing special.</summary>
    public static readonly Dictionary<string, string[]> Perfect = new()
    {
        ["screen"] = new[] { "excellent" }, ["body"] = new[] { "excellent" }, ["battery"] = new[] { "good" },
        ["repair_history"] = new[] { "never" }, ["display_part"] = new[] { "original" }, ["battery_part"] = new[] { "original" },
        ["water_damage"] = new[] { "none" }, ["warranty_status"] = new[] { "none" }, ["warranty_proof"] = new[] { "not_available" },
    };

    public static async Task<Phone> FindPhoneAsync(ApiClient api, string brand, string model, int ram, int storage)
    {
        var brands = await api.GetAsync("/api/brands");
        var b = brands.Json.EnumerateArray().First(x => x.GetProperty("name").GetString() == brand);
        var devices = await api.GetAsync($"/api/devices?brandId={b.GetProperty("id").GetInt32()}");
        var d = devices.Json.EnumerateArray().First(x => x.GetProperty("name").GetString() == model);
        var variants = await api.GetAsync($"/api/devices/{d.GetProperty("id").GetInt32()}/variants");
        var v = variants.Json.EnumerateArray().First(x => x.GetProperty("ramGb").GetInt32() == ram && x.GetProperty("storageGb").GetInt32() == storage);
        return new Phone(v.GetProperty("id").GetInt32(), d.GetProperty("id").GetInt32());
    }

    /// <summary>Turns answers like screen=cracked_working into the option ids the API expects.</summary>
    public static async Task<int[]> OptionIdsAsync(ApiClient api, Dictionary<string, string[]> answers)
    {
        var questions = await api.GetAsync("/api/condition-questions");
        var ids = new List<int>();
        foreach (var (qCode, optionCodes) in answers)
        {
            var q = questions.Json.EnumerateArray().First(x => x.GetProperty("code").GetString() == qCode);
            foreach (var oc in optionCodes)
                ids.Add(q.GetProperty("options").EnumerateArray().First(o => o.GetProperty("code").GetString() == oc).GetProperty("id").GetInt32());
        }
        return ids.ToArray();
    }

    public static Dictionary<string, string[]> With(params (string Question, string[] Options)[] overrides)
    {
        var d = new Dictionary<string, string[]>(Perfect);
        foreach (var (q, o) in overrides) d[q] = o;
        return d;
    }

    public static object Payload(int variantId, int[] optionIds, decimal? expected = null, bool consent = true, string mobile = "98765 43210") => new
    {
        customerName = "Asha Verma", mobile, email = "asha@example.com", city = "Agra", variantId, optionIds, expectedEstimate = expected, consentAccepted = consent,
    };

    public static async Task<Reply> CalculateAsync(ApiClient api, Phone phone, Dictionary<string, string[]> answers) =>
        await api.PostAsync("/api/quotes/calculate", new { variantId = phone.VariantId, optionIds = await OptionIdsAsync(api, answers) });
}
