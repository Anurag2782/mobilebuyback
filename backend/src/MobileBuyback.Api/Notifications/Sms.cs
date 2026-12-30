using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace MobileBuyback.Api.Notifications;

public class SmsOptions
{
    public const string SectionName = "Sms";
    /// <summary>"" (no SMS), "msg91", or "log" (Development only: writes the message to the server log).</summary>
    public string Provider { get; set; } = "";
    public string AuthKey { get; set; } = "";
    /// <summary>The DLT-approved MSG91 template. It must contain a variable named "otp".</summary>
    public string TemplateId { get; set; } = "";
}

public class SmsSender(IOptions<SmsOptions> options, IHostEnvironment env, ILogger<SmsSender> logger)
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(20) };

    private bool Log => options.Value.Provider.Equals("log", StringComparison.OrdinalIgnoreCase) && env.IsDevelopment();

    public bool IsConfigured => Log ||
        (options.Value.Provider.Equals("msg91", StringComparison.OrdinalIgnoreCase) && options.Value.AuthKey.Length > 0 && options.Value.TemplateId.Length > 0);

    public async Task<bool> SendCodeAsync(string mobile, string code, CancellationToken ct)
    {
        if (Log) { logger.LogWarning("TEST SMS to {Mobile}: code {Code}", mobile, code); return true; }
        using var req = new HttpRequestMessage(HttpMethod.Post, "https://control.msg91.com/api/v5/flow")
        {
            Content = JsonContent.Create(new { template_id = options.Value.TemplateId, recipients = new[] { new { mobiles = "91" + mobile, otp = code } } }),
        };
        req.Headers.Add("authkey", options.Value.AuthKey);
        try
        {
            using var res = await Http.SendAsync(req, ct);
            var body = await res.Content.ReadFromJsonAsync<JsonElement>(ct);
            var ok = res.IsSuccessStatusCode && body.TryGetProperty("type", out var type) && type.GetString() == "success";
            if (!ok) logger.LogError("MSG91 refused the message (HTTP {Status})", (int)res.StatusCode);
            return ok;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException)
        {
            logger.LogError(e, "SMS sending failed");
            return false;
        }
    }
}
