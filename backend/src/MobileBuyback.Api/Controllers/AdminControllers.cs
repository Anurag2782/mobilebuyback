using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using MobileBuyback.Api.Admin;
using MobileBuyback.Api.Common;
using MobileBuyback.Api.Domain.Enums;
using MobileBuyback.Api.Dtos;
using MobileBuyback.Api.Requests;

namespace MobileBuyback.Api.Controllers;

public static class AdminClaims
{
    /// <summary>The logged-in admin's id, taken from the validated JWT "sub" claim.</summary>
    public static int AdminId(this ClaimsPrincipal user) =>
        int.TryParse(user.FindFirst("sub")?.Value, out var id) ? id : throw new ApiException(401, "Unauthorized", "Please log in again.");
}

[ApiController]
[Route("api/admin/auth")]
public class AdminAuthController(AdminAuthService auth) : ControllerBase
{
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("admin-login")]
    public async Task<ActionResult<LoginResponse>> Login([FromBody] LoginRequest body, CancellationToken ct) =>
        Ok(await auth.LoginAsync(body.Email, body.Password, ct));

    [HttpGet("me")]
    [Authorize(Policy = "AnyStaff")]
    public async Task<ActionResult<AdminProfile>> Me(CancellationToken ct) => Ok(await auth.GetProfileAsync(User.AdminId(), ct));

    [HttpPost("change-password")]
    [Authorize(Policy = "AnyStaff")]
    public async Task<ActionResult<LoginResponse>> ChangePassword([FromBody] ChangePasswordRequest body, CancellationToken ct) =>
        Ok(await auth.ChangePasswordAsync(User.AdminId(), body.CurrentPassword, body.NewPassword, ct));

    [HttpPost("logout")]
    [Authorize(Policy = "AnyStaff")]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        await auth.LogoutAsync(User.AdminId(), ct);
        return NoContent();
    }
}

[ApiController]
[Authorize(Policy = "AdminOnly")]
public class AdminRequestsController(AdminRequestService requests, AdminWorkflowService workflow, PhotoStorage storage) : ControllerBase
{
    [HttpGet("api/admin/dashboard")]
    public async Task<ActionResult<DashboardResponse>> Dashboard(CancellationToken ct) => Ok(await requests.DashboardAsync(ct));

    [HttpGet("api/admin/buyback-requests")]
    public async Task<ActionResult<PagedResult<RequestListItemDto>>> List(
        [FromQuery] string? search, [FromQuery] RequestStatus? status, [FromQuery] DateTime? from, [FromQuery] DateTime? to,
        [FromQuery] int? page, [FromQuery] int? pageSize, CancellationToken ct) =>
        Ok(await requests.ListAsync(search, status, from, to, page, pageSize, ct));

    [HttpGet("api/admin/buyback-requests/{id:int}")]
    public async Task<ActionResult<RequestDetailDto>> Get(int id, CancellationToken ct) => Ok(await requests.GetAsync(id, ct));

    [HttpPut("api/admin/buyback-requests/{id:int}/notes")]
    public async Task<IActionResult> UpdateNotes(int id, [FromBody] UpdateNotesRequest body, CancellationToken ct)
    {
        await requests.UpdateNotesAsync(id, body.Notes, ct);
        return NoContent();
    }

    /// <summary>Records the store's final offer after physical inspection. The original estimate is never changed.</summary>
    [HttpPut("api/admin/buyback-requests/{id:int}/offer")]
    public async Task<ActionResult<RequestDetailDto>> SetOffer(int id, [FromBody] SetOfferRequest body, CancellationToken ct) =>
        Ok(await workflow.SetOfferAsync(id, User.AdminId(), body.Amount, body.Reason, ct));

    /// <summary>Reopen a rejected request (the owner may always do this). It goes back to Under review.</summary>
    [HttpPost("api/admin/buyback-requests/{id:int}/reopen")]
    public async Task<ActionResult<RequestDetailDto>> Reopen(int id, [FromBody] ReopenRequest body, CancellationToken ct) => Ok(await workflow.ReopenAsync(id, User.AdminId(), true, body.Reason, ct));

    [HttpPut("api/admin/buyback-requests/{id:int}/status")]
    public async Task<ActionResult<RequestDetailDto>> ChangeStatus(int id, [FromBody] ChangeStatusRequest body, CancellationToken ct) =>
        Ok(await workflow.ChangeStatusAsync(id, User.AdminId(), body.Status, body.Note, ct));

    /// <summary>Manually records a payment the store has made (no payment gateway is involved).</summary>
    [HttpPost("api/admin/buyback-requests/{id:int}/payments")]
    public async Task<ActionResult<RequestDetailDto>> AddPayment(int id, [FromBody] AddPaymentRequest body, CancellationToken ct) =>
        Ok(await workflow.AddPaymentAsync(id, User.AdminId(), body, ct));

    /// <summary>Photos are private: only a logged-in admin can fetch them, never a public URL.</summary>
    [HttpGet("api/admin/buyback-requests/{id:int}/photos/{photoId:int}")]
    public async Task<IActionResult> Photo(int id, int photoId, CancellationToken ct)
    {
        var photo = await requests.GetPhotoAsync(id, photoId, ct);
        if (!storage.TryResolve(photo.StoredFileName, out var path)) throw ApiException.NotFound("Photo file");
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        Response.Headers["Content-Security-Policy"] = "default-src 'none'";
        Response.Headers["Cache-Control"] = "private, no-store";
        return PhysicalFile(path, photo.ContentType);
    }
}
