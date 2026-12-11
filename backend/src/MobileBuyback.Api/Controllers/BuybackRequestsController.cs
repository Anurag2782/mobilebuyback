using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using MobileBuyback.Api.Common;
using MobileBuyback.Api.Dtos;
using MobileBuyback.Api.Requests;

namespace MobileBuyback.Api.Controllers;

[ApiController]
[Route("api/buyback-requests")]
public class BuybackRequestsController(BuybackSubmissionService submissions, TrackingService tracking) : ControllerBase
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    /// <summary>
    /// multipart/form-data: a text field "payload" (JSON) plus zero or more files named "photos".
    /// </summary>
    [HttpPost]
    [EnableRateLimiting("public-submit")]
    [RequestSizeLimit(28_000_000)]
    [Consumes("multipart/form-data")]
    public async Task<ActionResult<SubmissionResponse>> Submit(
        [FromForm] string payload, [FromForm] List<IFormFile>? photos, CancellationToken ct)
    {
        SubmitRequestPayload? data;
        try { data = JsonSerializer.Deserialize<SubmitRequestPayload>(payload, JsonOptions); }
        catch (JsonException) { throw ApiException.Validation("payload", "The request data is not valid."); }
        if (data is null) throw ApiException.Validation("payload", "The request data is missing.");

        var response = await submissions.SubmitAsync(data, photos ?? new List<IFormFile>(), ct);
        return StatusCode(StatusCodes.Status201Created, response);
    }

    /// <summary>"Track my request": reference number + the mobile number given when submitting.</summary>
    [HttpPost("track")]
    [EnableRateLimiting("public-status")]
    public async Task<ActionResult<TrackingResponse>> Track([FromBody] TrackRequest body, CancellationToken ct) =>
        Ok(await tracking.TrackAsync(body.Reference, body.Mobile, ct));

    /// <summary>Customer status check. Needs the reference AND the private token shown after submission.</summary>
    [HttpGet("{reference}/status")]
    [EnableRateLimiting("public-status")]
    public async Task<ActionResult<RequestStatusResponse>> Status(
        string reference, [FromHeader(Name = "X-Status-Token")] string? token, CancellationToken ct) =>
        Ok(await submissions.GetStatusAsync(reference, token, ct));
}
