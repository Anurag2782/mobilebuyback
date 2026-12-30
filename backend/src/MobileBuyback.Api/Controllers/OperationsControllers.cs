using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MobileBuyback.Api.Admin;
using MobileBuyback.Api.Common;
using MobileBuyback.Api.Domain.Enums;
using MobileBuyback.Api.Dtos;
using MobileBuyback.Api.Logistics;
using MobileBuyback.Api.Quotes;

namespace MobileBuyback.Api.Controllers;

[ApiController]
[Authorize(Policy = "AdminOnly")]
public class AdminOperationsController(StaffProfileService staff, SaleCheckService checks) : ControllerBase
{
    [HttpGet("api/admin/staff-profiles")]
    public async Task<ActionResult<IReadOnlyList<StaffProfileDto>>> Staff(CancellationToken ct) => Ok(await staff.ListAsync(ct));

    [HttpPut("api/admin/staff-profiles/{id:int}")]
    public async Task<ActionResult<StaffProfileDto>> SaveStaff(int id, [FromBody] SaveStaffProfileRequest body, CancellationToken ct) => Ok(await staff.SaveAsync(id, body, ct));

    [HttpPut("api/admin/staff-profiles/{id:int}/photo")]
    [RequestSizeLimit(600_000)]
    public async Task<ActionResult<StaffProfileDto>> Photo(int id, [FromForm] IFormFile? file, CancellationToken ct) =>
        Ok(await staff.SetPhotoAsync(id, file ?? throw ApiException.Validation("file", "Please choose a picture."), ct));

    [HttpDelete("api/admin/staff-profiles/{id:int}/photo")]
    public async Task<ActionResult<StaffProfileDto>> RemovePhoto(int id, CancellationToken ct) => Ok(await staff.SetPhotoAsync(id, null, ct));

    [HttpGet("api/admin/otp-setting")]
    public async Task<ActionResult<OtpSettingDto>> Otp(CancellationToken ct) => Ok(await checks.SettingAsync(ct));

    [HttpPut("api/admin/otp-setting")]
    public async Task<ActionResult<OtpSettingDto>> SaveOtp([FromBody] SaveOtpSettingRequest body, CancellationToken ct) => Ok(await checks.SaveSettingAsync(body.Required, ct));

    [HttpGet("api/admin/buyback-requests/{id:int}/people")]
    public async Task<ActionResult<IReadOnlyList<StaffProfileDto>>> People(int id, CancellationToken ct) => Ok(await staff.PeopleAsync(id, ct));

    [HttpGet("api/admin/buyback-requests/{id:int}/checks")]
    public async Task<ActionResult<SaleChecksDto>> Checks(int id, CancellationToken ct) => Ok(await checks.GetAsync(id, null, ct));

    [HttpPost("api/admin/buyback-requests/{id:int}/otp/{purpose}")]
    public async Task<ActionResult<OtpSentDto>> Send(int id, OtpPurpose purpose, CancellationToken ct) => Ok(await checks.SendAsync(id, User.AdminId(), purpose, ct));

    [HttpPost("api/admin/buyback-requests/{id:int}/otp/{purpose}/verify")]
    public async Task<IActionResult> Verify(int id, OtpPurpose purpose, [FromBody] VerifyOtpRequest body, CancellationToken ct)
    {
        await checks.VerifyAsync(id, User.AdminId(), purpose, body.Code, ct);
        return NoContent();
    }

    [HttpGet("api/admin/buyback-requests/{id:int}/payee")]
    public async Task<ActionResult<PayeeDto>> Payee(int id, CancellationToken ct) => Ok(await checks.PayeeAsync(id, ct));

    [HttpPut("api/admin/buyback-requests/{id:int}/payee")]
    public async Task<ActionResult<PayeeDto>> SavePayee(int id, [FromBody] SavePayeeRequest body, CancellationToken ct) => Ok(await checks.SavePayeeAsync(id, User.AdminId(), body, ct));
}

/// <summary>The same checks for the agent, limited to their own pickups.</summary>
[ApiController]
[Authorize(Policy = "AgentOnly")]
public class AgentOperationsController(PickupAssignmentService assignments, InspectionService inspections, SaleCheckService checks) : ControllerBase
{
    private Task<int> RequestAsync(int pickupId, CancellationToken ct) => assignments.RequestIdForAgentAsync(pickupId, User.AdminId(), ct);

    private async Task<int> BuyerRequestAsync(int pickupId, CancellationToken ct)
    {
        var id = await RequestAsync(pickupId, ct);
        if (!await inspections.AgentCanBuyAsync(ct)) throw new ApiException(409, "Action not allowed", "The owner has not allowed agents to buy phones.");
        return id;
    }

    [HttpGet("api/agent/pickups/{id:int}/checks")]
    public async Task<ActionResult<SaleChecksDto>> Checks(int id, CancellationToken ct) => Ok(await checks.GetAsync(await RequestAsync(id, ct), User.AdminId(), ct));

    [HttpPost("api/agent/pickups/{id:int}/otp/{purpose}")]
    public async Task<ActionResult<OtpSentDto>> Send(int id, OtpPurpose purpose, CancellationToken ct) => Ok(await checks.SendAsync(await RequestAsync(id, ct), User.AdminId(), purpose, ct));

    [HttpPost("api/agent/pickups/{id:int}/otp/{purpose}/verify")]
    public async Task<IActionResult> Verify(int id, OtpPurpose purpose, [FromBody] VerifyOtpRequest body, CancellationToken ct)
    {
        await checks.VerifyAsync(await RequestAsync(id, ct), User.AdminId(), purpose, body.Code, ct);
        return NoContent();
    }

    [HttpGet("api/agent/pickups/{id:int}/payee")]
    public async Task<ActionResult<PayeeDto>> Payee(int id, CancellationToken ct) => Ok(await checks.PayeeAsync(await BuyerRequestAsync(id, ct), ct));

    [HttpPut("api/agent/pickups/{id:int}/payee")]
    public async Task<ActionResult<PayeeDto>> SavePayee(int id, [FromBody] SavePayeeRequest body, CancellationToken ct) =>
        Ok(await checks.SavePayeeAsync(await BuyerRequestAsync(id, ct), User.AdminId(), body, ct));
}
