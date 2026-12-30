using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MobileBuyback.Api.Admin;
using MobileBuyback.Api.Dtos;

namespace MobileBuyback.Api.Controllers;

/// <summary>Public: the picture setting and the pictures themselves.</summary>
[ApiController]
public class SitePicturesController(CatalogueImageService images) : ControllerBase
{
    [HttpGet("api/site-config")]
    public async Task<ActionResult<SiteConfigDto>> Config(CancellationToken ct) => Ok(new SiteConfigDto(await images.ModeAsync(ct)));

    [HttpGet("api/brands/{id:int}/image")]
    public Task<IActionResult> Brand(int id, CancellationToken ct) => Serve(true, id, ct);

    [HttpGet("api/devices/{id:int}/image")]
    public Task<IActionResult> Device(int id, CancellationToken ct) => Serve(false, id, ct);

    private async Task<IActionResult> Serve(bool brand, int id, CancellationToken ct)
    {
        var (path, type) = await images.OpenAsync(brand, id, ct);
        Response.Headers.CacheControl = "public, max-age=31536000, immutable";
        return PhysicalFile(path, type);
    }
}

[ApiController]
[Authorize(Policy = "AdminOnly")]
public class AdminPicturesController(CatalogueImageService images) : ControllerBase
{
    [HttpGet("api/admin/site-settings")]
    public async Task<ActionResult<SiteSettingsDto>> Settings(CancellationToken ct) => Ok(new SiteSettingsDto(await images.ModeAsync(ct)));

    [HttpPut("api/admin/site-settings")]
    public async Task<ActionResult<SiteSettingsDto>> Save([FromBody] SiteSettingsDto body, CancellationToken ct)
    {
        await images.SetModeAsync(body.ImageMode, ct);
        return Ok(body);
    }

    [HttpPut("api/admin/brands/{id:int}/image")]
    [RequestSizeLimit(3_000_000)]
    public async Task<ActionResult<CatalogueImageDto>> SetBrand(int id, [FromForm] IFormFile? file, CancellationToken ct) =>
        Ok(new CatalogueImageDto(await images.SetAsync(true, id, file, ct)));

    [HttpPut("api/admin/devices/{id:int}/image")]
    [RequestSizeLimit(3_000_000)]
    public async Task<ActionResult<CatalogueImageDto>> SetDevice(int id, [FromForm] IFormFile? file, CancellationToken ct) =>
        Ok(new CatalogueImageDto(await images.SetAsync(false, id, file, ct)));

    [HttpDelete("api/admin/brands/{id:int}/image")]
    public async Task<ActionResult<CatalogueImageDto>> RemoveBrand(int id, CancellationToken ct) => Ok(new CatalogueImageDto(await images.RemoveAsync(true, id, ct)));

    [HttpDelete("api/admin/devices/{id:int}/image")]
    public async Task<ActionResult<CatalogueImageDto>> RemoveDevice(int id, CancellationToken ct) => Ok(new CatalogueImageDto(await images.RemoveAsync(false, id, ct)));
}
