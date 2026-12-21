using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using MobileBuyback.Api.Dtos;
using MobileBuyback.Api.Requests;
using MobileBuyback.Api.Invoicing;
using MobileBuyback.Api.Notifications;

namespace MobileBuyback.Api.Controllers;

/// <summary>Find a forgotten reference number: mobile number + a code emailed to the address given with the request.</summary>
[ApiController]
public class RecoveryController(RecoveryService recovery) : ControllerBase
{
    [HttpPost("api/buyback-requests/recover/start")]
    [EnableRateLimiting("public-recover")]
    public async Task<ActionResult<RecoverStartResponse>> Start([FromBody] RecoverStartRequest body, CancellationToken ct)
    {
        await recovery.StartAsync(body.Mobile, ct);
        return Ok(new RecoverStartResponse(RecoveryService.SameAnswer));       // identical whether or not anything was sent
    }

    [HttpPost("api/buyback-requests/recover/verify")]
    [EnableRateLimiting("public-recover")]
    public async Task<ActionResult<RecoverVerifyResponse>> Verify([FromBody] RecoverVerifyRequest body, CancellationToken ct)
    {
        Response.Headers.CacheControl = "no-store";
        return Ok(await recovery.VerifyAsync(body.Mobile, body.Code, ct));
    }
}

/// <summary>The customer's bill: from the private link in the email, or with reference + mobile number.</summary>
[ApiController]
public class PublicInvoiceController(InvoiceService invoices) : ControllerBase
{
    [HttpGet("api/invoices/{token}")]
    [EnableRateLimiting("public-status")]
    public async Task<ActionResult<InvoiceViewDto>> ByToken(string token, CancellationToken ct)
    {
        Response.Headers.CacheControl = "no-store";
        return Ok(await invoices.ViewByTokenAsync(token, ct));
    }

    [HttpPost("api/buyback-requests/invoice")]
    [EnableRateLimiting("public-status")]
    public async Task<ActionResult<InvoiceViewDto>> ByReference([FromBody] InvoiceLookupRequest body, CancellationToken ct)
    {
        Response.Headers.CacheControl = "no-store";
        return Ok(await invoices.ViewByReferenceAsync(body.Reference, body.Mobile, ct));
    }
}

[ApiController]
[Authorize(Policy = "AdminOnly")]
public class AdminInvoiceController(InvoiceService invoices) : ControllerBase
{
    [HttpGet("api/admin/buyback-requests/{id:int}/invoice")]
    public async Task<ActionResult<InvoiceAdminDto>> Get(int id, CancellationToken ct) => Ok(await invoices.GetAdminAsync(id, ct));

    /// <summary>Normally the bill is issued automatically at Completed. This is for a request that was completed before bills existed.</summary>
    [HttpPost("api/admin/buyback-requests/{id:int}/invoice/issue")]
    public async Task<ActionResult<InvoiceAdminDto>> Issue(int id, CancellationToken ct) => Ok(await invoices.IssueManuallyAsync(id, ct));

    [HttpPost("api/admin/buyback-requests/{id:int}/invoice/send")]
    public async Task<ActionResult<InvoiceAdminDto>> Send(int id, [FromBody] SendInvoiceRequest body, CancellationToken ct) => Ok(await invoices.SendAsync(id, User.AdminId(), body.Email, ct));
}

/// <summary>Lets the owner (or the developer on a laptop) check that sending email works, without making a request.</summary>
[ApiController]
[Authorize(Policy = "AdminOnly")]
public class AdminEmailController(IEmailSender sender, IOptions<EmailOptions> options, IOptions<ShopOptions> shop) : ControllerBase
{
    [HttpPost("api/admin/email/test")]
    public async Task<ActionResult<EmailTestResultDto>> Test([FromBody] SendTestEmailRequest body, CancellationToken ct)
    {
        if (!EmailAddress.TryNormalize(body.To, out var to)) throw Common.ApiException.Validation("to", "Enter a valid email address.");
        var o = options.Value;
        var r = await sender.SendAsync(EmailTemplates.Test(to, shop.Value.Name), ct);
        return Ok(new EmailTestResultDto(o.IsConfigured, r.Sent, r.Error, o.Host, o.Port, o.UseSsl, o.PublicBaseUrl.Length == 0 ? null : o.PublicBaseUrl));
    }
}
