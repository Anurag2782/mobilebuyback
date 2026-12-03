using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using MobileBuyback.Api.Admin;
using MobileBuyback.Api.Common;
using MobileBuyback.Api.Domain.Enums;
using MobileBuyback.Api.Dtos;
using MobileBuyback.Api.Import;
using MobileBuyback.Api.Logistics;

namespace MobileBuyback.Api.Controllers;

/// <summary>Public: "do you serve my pincode?" and "which pickup times can I choose?".</summary>
[ApiController]
public class PublicLogisticsController(PincodeService pincodes, PickupService pickups) : ControllerBase
{
    [HttpGet("api/pincodes/{pincode}/check")]
    [EnableRateLimiting("public-pincode")]
    public async Task<ActionResult<PincodeCheckResponse>> Check(string pincode, CancellationToken ct) => Ok(await pincodes.CheckAsync(pincode, ct));

    [HttpGet("api/pickup/options")]
    [EnableRateLimiting("public-calculate")]
    public async Task<ActionResult<PickupOptionsResponse>> Options(CancellationToken ct) => Ok(await pickups.OptionsAsync(ct));
}

internal static class UploadHelper
{
    /// <summary>Validates the uploaded file and hands back a stream positioned at the start.</summary>
    public static async Task<Stream> OpenCheckedAsync(IFormFile? file, CancellationToken ct)
    {
        if (file is null) throw ApiException.Validation("file", "Please choose a file.");
        var header = new byte[8];
        await using (var peek = file.OpenReadStream()) { var n = await peek.ReadAsync(header.AsMemory(0, header.Length), ct); header = header[..n]; }
        var errors = UploadCheck.Validate(file.FileName, file.Length, header);
        if (errors.Count > 0) throw ApiException.Validation("file", errors.ToArray());
        return file.OpenReadStream();
    }
}

[ApiController]
[Authorize(Policy = "AdminOnly")]
public class AdminLogisticsController(PincodeService pincodes, PickupService pickups) : ControllerBase
{
    // ----- pincodes -----
    [HttpGet("api/admin/pincodes")]
    public async Task<ActionResult<PagedResult<PincodeAdminDto>>> Pincodes([FromQuery] string? search, [FromQuery] int? page, [FromQuery] int? pageSize, CancellationToken ct) =>
        Ok(await pincodes.ListAsync(search, page, pageSize, ct));

    [HttpPost("api/admin/pincodes")]
    public async Task<ActionResult<PincodeAdminDto>> CreatePincode([FromBody] SavePincodeRequest body, CancellationToken ct) => StatusCode(201, await pincodes.SaveAsync(null, body, ct));

    [HttpPut("api/admin/pincodes/{id:int}")]
    public async Task<ActionResult<PincodeAdminDto>> UpdatePincode(int id, [FromBody] SavePincodeRequest body, CancellationToken ct) => Ok(await pincodes.SaveAsync(id, body, ct));

    [HttpDelete("api/admin/pincodes/{id:int}")]
    public async Task<IActionResult> DeletePincode(int id, CancellationToken ct) { await pincodes.DeleteAsync(id, ct); return NoContent(); }

    /// <summary>Paste many pincodes (separated by spaces, commas or new lines).</summary>
    [HttpPost("api/admin/pincodes/bulk")]
    public async Task<ActionResult<PincodeImportResult>> BulkPincodes([FromBody] BulkPincodesRequest body, CancellationToken ct) => Ok(await pincodes.AddFromTextAsync(body.Text, ct));

    /// <summary>Upload an Excel/CSV file with a "Pincode" column (and optional "Area").</summary>
    [HttpPost("api/admin/pincodes/import")]
    [RequestSizeLimit(3_000_000)]
    [Consumes("multipart/form-data")]
    public async Task<ActionResult<PincodeImportResult>> ImportPincodes(IFormFile? file, CancellationToken ct)
    {
        await using var stream = await UploadHelper.OpenCheckedAsync(file, ct);
        return Ok(await pincodes.AddFromFileAsync(stream, file!.FileName, ct));
    }

    // ----- pickups -----
    [HttpGet("api/admin/pickups")]
    public async Task<ActionResult<PagedResult<PickupListItemDto>>> Pickups([FromQuery] PickupStatus? status, [FromQuery] string? date, [FromQuery] int? page, [FromQuery] int? pageSize, CancellationToken ct) =>
        Ok(await pickups.ListAsync(status, date, page, pageSize, ct));

    [HttpPut("api/admin/pickups/{id:int}")]
    public async Task<ActionResult<PickupInfoDto>> UpdatePickup(int id, [FromBody] UpdatePickupRequest body, CancellationToken ct) => Ok(await pickups.UpdateAsync(id, User.AdminId(), body, ct));

    [HttpGet("api/admin/pickup-settings")]
    public async Task<ActionResult<PickupSettingsDto>> PickupSettings(CancellationToken ct) => Ok(await pickups.GetSettingsAsync(ct));

    [HttpPut("api/admin/pickup-settings")]
    public async Task<ActionResult<PickupSettingsDto>> SavePickupSettings([FromBody] SavePickupSettingsRequest body, CancellationToken ct) => Ok(await pickups.SaveSettingsAsync(body, ct));
}

/// <summary>Excel/CSV bulk import and export of phones and base prices.</summary>
[ApiController]
[Authorize(Policy = "AdminOnly")]
public class AdminImportController(AdminImportService import) : ControllerBase
{
    [HttpGet("api/admin/import/template")]
    public IActionResult Template() => File(import.Template(), AdminImportService.ExcelType, "buyback-price-template.xlsx");

    [HttpGet("api/admin/import/export")]
    public async Task<IActionResult> Export(CancellationToken ct) => File(await import.ExportAsync(ct), AdminImportService.ExcelType, "buyback-prices.xlsx");

    /// <summary>Shows what an upload WOULD do. Changes nothing.</summary>
    [HttpPost("api/admin/import/preview")]
    [RequestSizeLimit(3_000_000)]
    [Consumes("multipart/form-data")]
    public async Task<ActionResult<ImportPreviewResponse>> Preview(IFormFile? file, CancellationToken ct)
    {
        await using var stream = await UploadHelper.OpenCheckedAsync(file, ct);
        return Ok(await import.PreviewAsync(stream, file!.FileName, ct));
    }

    /// <summary>Applies the upload. All-or-nothing: if any row has an error, nothing is imported.</summary>
    [HttpPost("api/admin/import/apply")]
    [RequestSizeLimit(3_000_000)]
    [Consumes("multipart/form-data")]
    public async Task<ActionResult<ImportApplyResponse>> Apply(IFormFile? file, CancellationToken ct)
    {
        await using var stream = await UploadHelper.OpenCheckedAsync(file, ct);
        return Ok(await import.ApplyAsync(stream, file!.FileName, User.AdminId(), ct));
    }
}
