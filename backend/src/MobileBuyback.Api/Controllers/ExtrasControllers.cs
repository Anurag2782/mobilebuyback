using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using MobileBuyback.Api.Common;
using MobileBuyback.Api.Data;
using MobileBuyback.Api.Dtos;
using MobileBuyback.Api.Logistics;
using MobileBuyback.Api.Requests;

namespace MobileBuyback.Api.Controllers;

[ApiController]
public class PublicExtrasController(RequestExtrasService extras, AppDbContext db) : ControllerBase
{
    /// <summary>The customer's own summary: needs the reference AND the mobile number, like tracking.</summary>
    [HttpPost("api/buyback-requests/report")]
    [EnableRateLimiting("public-status")]
    public async Task<ActionResult<CustomerReportDto>> Report([FromBody] ReportLookupRequest body, CancellationToken ct)
    {
        var reference = (body.Reference ?? "").Trim().ToUpperInvariant();
        MobileNumber.TryNormalize(body.Mobile, out var mobile);
        var id = await db.BuybackRequests.Where(r => r.Reference == reference && r.CustomerMobile == mobile).Select(r => (int?)r.Id).FirstOrDefaultAsync(ct)
                 ?? throw ApiException.NotFound("Request");
        return Ok(await extras.ReportAsync(id, includeMobile: true, includePayment: true, ct));
    }

    [HttpPost("api/enquiries")]
    [EnableRateLimiting("public-submit")]
    public async Task<IActionResult> Enquiry([FromBody] EnquiryRequest body, CancellationToken ct)
    {
        await extras.AddEnquiryAsync(body, ct);
        return NoContent();
    }
}

[ApiController]
[Authorize(Policy = "AdminOnly")]
public class AdminExtrasController(RequestExtrasService extras) : ControllerBase
{
    [HttpGet("api/admin/buyback-requests/{id:int}/report")]
    public async Task<ActionResult<CustomerReportDto>> Report(int id, CancellationToken ct) => Ok(await extras.ReportAsync(id, true, true, ct));

    [HttpPost("api/admin/buyback-requests/{id:int}/close")]
    public async Task<IActionResult> Close(int id, [FromBody] CloseLeadRequest body, CancellationToken ct)
    {
        await extras.CloseAsync(id, User.AdminId(), body, ct);
        return NoContent();
    }

    [HttpGet("api/admin/enquiries")]
    public async Task<ActionResult<IReadOnlyList<EnquiryDto>>> Enquiries(CancellationToken ct) => Ok(await extras.EnquiriesAsync(ct));

    [HttpPost("api/admin/enquiries/{id:int}/handled")]
    public async Task<IActionResult> Handled(int id, CancellationToken ct)
    {
        await extras.HandleEnquiryAsync(id, ct);
        return NoContent();
    }
}

[ApiController]
[Authorize(Policy = "AgentOnly")]
public class AgentExtrasController(PickupAssignmentService assignments, RequestExtrasService extras) : ControllerBase
{
    private Task<int> RequestAsync(int pickupId, CancellationToken ct) => assignments.RequestIdForAgentAsync(pickupId, User.AdminId(), ct);

    [HttpPost("api/agent/pickups/{id:int}/arrived")]
    public async Task<IActionResult> Arrived(int id, CancellationToken ct)
    {
        await extras.ArrivedAsync(await RequestAsync(id, ct), User.AdminId(), ct);
        return NoContent();
    }

    [HttpPut("api/agent/pickups/{id:int}/imei")]
    public async Task<ActionResult<ImeiDto>> Imei(int id, [FromBody] SaveImeiRequest body, CancellationToken ct) =>
        Ok(new ImeiDto(await extras.SaveImeiAsync(await RequestAsync(id, ct), User.AdminId(), body.Imei, ct)));

    [HttpGet("api/agent/pickups/{id:int}/report")]
    public async Task<ActionResult<CustomerReportDto>> Report(int id, CancellationToken ct)
    {
        var requestId = await RequestAsync(id, ct);
        var hide = await extras.HideFromAgentAsync(requestId, ct);
        return Ok(await extras.ReportAsync(requestId, includeMobile: !hide, includePayment: false, ct));
    }
}
