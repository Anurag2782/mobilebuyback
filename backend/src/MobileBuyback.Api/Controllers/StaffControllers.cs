using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MobileBuyback.Api.Admin;
using MobileBuyback.Api.Common;
using MobileBuyback.Api.Domain.Enums;
using MobileBuyback.Api.Dtos;
using MobileBuyback.Api.Logistics;
using MobileBuyback.Api.Quotes;

namespace MobileBuyback.Api.Controllers;

/// <summary>The owner manages pickup-agent logins.</summary>
[ApiController]
[Authorize(Policy = "AdminOnly")]
public class AdminStaffController(StaffService staff) : ControllerBase
{
    [HttpGet("api/admin/agents")]
    public async Task<ActionResult<IReadOnlyList<StaffDto>>> Agents(CancellationToken ct) => Ok(await staff.ListAgentsAsync(ct));

    [HttpPost("api/admin/agents")]
    public async Task<ActionResult<StaffDto>> CreateAgent([FromBody] CreateAgentRequest body, CancellationToken ct) => StatusCode(201, await staff.CreateAgentAsync(body, ct));

    [HttpPut("api/admin/agents/{id:int}")]
    public async Task<ActionResult<StaffDto>> UpdateAgent(int id, [FromBody] UpdateAgentRequest body, CancellationToken ct) => Ok(await staff.UpdateAgentAsync(id, body, ct));

    [HttpPut("api/admin/agents/{id:int}/password")]
    public async Task<IActionResult> ResetAgentPassword(int id, [FromBody] ResetAgentPasswordRequest body, CancellationToken ct)
    {
        await staff.ResetPasswordAsync(id, body.Password, ct);
        return NoContent();
    }
}

/// <summary>What a pickup agent can do: see their own pickups and mark one collected. Nothing else (no prices, no other customers).</summary>
[ApiController]
[Authorize(Policy = "AgentOnly")]
public class AgentPickupsController(PickupAssignmentService assignments, InspectionService inspections, AgentSaleService sales) : ControllerBase
{
    /// <summary>scope=open (default): not finished yet. scope=done: the agent's latest collected pickups.</summary>
    [HttpGet("api/agent/pickups")]
    public async Task<ActionResult<IReadOnlyList<AgentPickupDto>>> Mine([FromQuery] string? scope, CancellationToken ct) =>
        Ok(await assignments.ListForAgentAsync(User.AdminId(), string.Equals(scope, "done", StringComparison.OrdinalIgnoreCase), ct));

    [HttpPut("api/agent/pickups/{id:int}/complete")]
    public async Task<ActionResult<PickupInfoDto>> Complete(int id, [FromBody] AgentCompleteRequest body, CancellationToken ct) =>
        Ok(await assignments.CompleteAsync(id, User.AdminId(), body.Note, ct));

    // ----- inspection at the customer's door: the agent fills in or corrects the answers (no prices are ever returned) -----
    [HttpGet("api/agent/pickups/{id:int}/inspection")]
    public async Task<ActionResult<InspectionDto>> Inspection(int id, CancellationToken ct) =>
        Ok(await inspections.GetAsync(await assignments.RequestIdForAgentAsync(id, User.AdminId(), ct), showPrice: await inspections.AgentCanBuyAsync(ct), ct));

    [HttpPut("api/agent/pickups/{id:int}/inspection")]
    public async Task<ActionResult<InspectionDto>> SaveInspection(int id, [FromBody] SaveInspectionRequest body, CancellationToken ct) =>
        Ok(await inspections.SaveAsync(await assignments.RequestIdForAgentAsync(id, User.AdminId(), ct), User.AdminId(), body, showPrice: await inspections.AgentCanBuyAsync(ct), ct));

    [HttpPost("api/agent/pickups/{id:int}/inspection/complete")]
    public async Task<ActionResult<InspectionDto>> CompleteInspection(int id, CancellationToken ct) =>
        Ok(await inspections.CompleteAsync(await assignments.RequestIdForAgentAsync(id, User.AdminId(), ct), User.AdminId(), showPrice: await inspections.AgentCanBuyAsync(ct), ct));

    // ----- evidence at the customer's door: photos of the phone, the seller's ID photo, ID type and number -----
    [HttpPost("api/agent/pickups/{id:int}/inspection/photos")]
    [RequestSizeLimit(7_000_000)]
    public async Task<ActionResult<InspectionDto>> AddPhoto(int id, [FromForm] string kind, [FromForm] IFormFile file, CancellationToken ct)
    {
        if (!Enum.TryParse<EvidenceKind>(kind, true, out var k)) throw ApiException.Validation("kind", "Unknown photo type.");
        return Ok(await inspections.AddPhotoAsync(await assignments.RequestIdForAgentAsync(id, User.AdminId(), ct), User.AdminId(), k, file, showPrice: await inspections.AgentCanBuyAsync(ct), ct));
    }

    [HttpDelete("api/agent/pickups/{id:int}/inspection/photos/{photoId:int}")]
    public async Task<ActionResult<InspectionDto>> DeletePhoto(int id, int photoId, CancellationToken ct) =>
        Ok(await inspections.DeletePhotoAsync(await assignments.RequestIdForAgentAsync(id, User.AdminId(), ct), User.AdminId(), photoId, showPrice: await inspections.AgentCanBuyAsync(ct), ct));

    [HttpGet("api/agent/pickups/{id:int}/inspection/photos/{photoId:int}")]
    public async Task<IActionResult> Photo(int id, int photoId, CancellationToken ct)
    {
        var (path, type) = await inspections.OpenPhotoAsync(await assignments.RequestIdForAgentAsync(id, User.AdminId(), ct), photoId, ct);
        Response.Headers["X-Content-Type-Options"] = "nosniff"; Response.Headers["Content-Security-Policy"] = "default-src 'none'"; Response.Headers["Cache-Control"] = "private, no-store";
        return PhysicalFile(path, type);
    }

    [HttpPut("api/agent/pickups/{id:int}/inspection/identity")]
    public async Task<ActionResult<InspectionDto>> SaveIdentity(int id, [FromBody] SaveIdentityRequest body, CancellationToken ct) =>
        Ok(await inspections.SaveIdentityAsync(await assignments.RequestIdForAgentAsync(id, User.AdminId(), ct), User.AdminId(), body, showPrice: await inspections.AgentCanBuyAsync(ct), ct));

    // ----- buying the phone at the door: offer, customer accepts, payment, complete, bill (when the owner allows it) -----
    [HttpGet("api/agent/pickups/{id:int}/sale")]
    public async Task<ActionResult<AgentSaleDto>> Sale(int id, CancellationToken ct) => Ok(await sales.GetAsync(id, User.AdminId(), ct));

    [HttpPut("api/agent/pickups/{id:int}/sale/offer")]
    public async Task<ActionResult<AgentSaleDto>> SaleOffer(int id, [FromBody] SetOfferRequest body, CancellationToken ct) => Ok(await sales.SetOfferAsync(id, User.AdminId(), body, ct));

    [HttpPut("api/agent/pickups/{id:int}/sale/status")]
    public async Task<ActionResult<AgentSaleDto>> SaleStatus(int id, [FromBody] ChangeStatusRequest body, CancellationToken ct) => Ok(await sales.SetStatusAsync(id, User.AdminId(), body, ct));

    [HttpPost("api/agent/pickups/{id:int}/sale/payments")]
    public async Task<ActionResult<AgentSaleDto>> SalePayment(int id, [FromBody] AddPaymentRequest body, CancellationToken ct) => Ok(await sales.AddPaymentAsync(id, User.AdminId(), body, ct));

    [HttpPost("api/agent/pickups/{id:int}/sale/reopen")]
    public async Task<ActionResult<AgentSaleDto>> SaleReopen(int id, [FromBody] ReopenRequest body, CancellationToken ct) => Ok(await sales.ReopenAsync(id, User.AdminId(), body.Reason, ct));

    [HttpPost("api/agent/pickups/{id:int}/close")]
    public async Task<ActionResult<PickupInfoDto>> ClosePickup(int id, [FromBody] AgentCompleteRequest body, CancellationToken ct) => Ok(await sales.ClosePickupAsync(id, User.AdminId(), body.Note, ct));

    [HttpPost("api/agent/pickups/{id:int}/sale/bill")]
    public async Task<ActionResult<AgentSaleDto>> SaleBill(int id, [FromBody] SendInvoiceRequest body, CancellationToken ct) => Ok(await sales.SendBillAsync(id, User.AdminId(), body.Email, ct));
}

/// <summary>The owner's view of the inspection (with the recalculated price).</summary>
[ApiController]
[Authorize(Policy = "AdminOnly")]
public class AdminInspectionController(InspectionService inspections) : ControllerBase
{
    [HttpGet("api/admin/buyback-requests/{id:int}/inspection")]
    public async Task<ActionResult<InspectionDto>> Get(int id, CancellationToken ct) => Ok(await inspections.GetAsync(id, showPrice: true, ct));

    [HttpPut("api/admin/buyback-requests/{id:int}/inspection")]
    public async Task<ActionResult<InspectionDto>> Save(int id, [FromBody] SaveInspectionRequest body, CancellationToken ct) => Ok(await inspections.SaveAsync(id, User.AdminId(), body, showPrice: true, ct));

    [HttpPost("api/admin/buyback-requests/{id:int}/inspection/complete")]
    public async Task<ActionResult<InspectionDto>> Complete(int id, CancellationToken ct) => Ok(await inspections.CompleteAsync(id, User.AdminId(), showPrice: true, ct));

    [HttpPost("api/admin/buyback-requests/{id:int}/inspection/photos")]
    [RequestSizeLimit(7_000_000)]
    public async Task<ActionResult<InspectionDto>> AddPhoto(int id, [FromForm] string kind, [FromForm] IFormFile file, CancellationToken ct)
    {
        if (!Enum.TryParse<EvidenceKind>(kind, true, out var k)) throw ApiException.Validation("kind", "Unknown photo type.");
        return Ok(await inspections.AddPhotoAsync(id, User.AdminId(), k, file, showPrice: true, ct));
    }

    [HttpDelete("api/admin/buyback-requests/{id:int}/inspection/photos/{photoId:int}")]
    public async Task<ActionResult<InspectionDto>> DeletePhoto(int id, int photoId, CancellationToken ct) => Ok(await inspections.DeletePhotoAsync(id, User.AdminId(), photoId, showPrice: true, ct));

    [HttpGet("api/admin/buyback-requests/{id:int}/inspection/photos/{photoId:int}")]
    public async Task<IActionResult> Photo(int id, int photoId, CancellationToken ct)
    {
        var (path, type) = await inspections.OpenPhotoAsync(id, photoId, ct);
        Response.Headers["X-Content-Type-Options"] = "nosniff"; Response.Headers["Content-Security-Policy"] = "default-src 'none'"; Response.Headers["Cache-Control"] = "private, no-store";
        return PhysicalFile(path, type);
    }

    [HttpPut("api/admin/buyback-requests/{id:int}/inspection/identity")]
    public async Task<ActionResult<InspectionDto>> SaveIdentity(int id, [FromBody] SaveIdentityRequest body, CancellationToken ct) => Ok(await inspections.SaveIdentityAsync(id, User.AdminId(), body, showPrice: true, ct));

    // ----- what an inspection must contain (the owner decides) -----
    [HttpGet("api/admin/inspection-settings")]
    public async Task<ActionResult<InspectionRequirementsDto>> Settings(CancellationToken ct) => Ok(await inspections.GetSettingsAsync(ct));

    [HttpPut("api/admin/inspection-settings")]
    public async Task<ActionResult<InspectionRequirementsDto>> SaveSettings([FromBody] SaveInspectionSettingsRequest body, CancellationToken ct) => Ok(await inspections.SaveSettingsAsync(body, ct));
}
