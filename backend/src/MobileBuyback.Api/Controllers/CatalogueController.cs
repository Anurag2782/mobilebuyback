using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MobileBuyback.Api.Common;
using MobileBuyback.Api.Data;
using MobileBuyback.Api.Dtos;

using MobileBuyback.Api.Domain.Enums;
using MobileBuyback.Api.Admin;

namespace MobileBuyback.Api.Controllers;

/// <summary>Public, read-only catalogue. Only ACTIVE brands, models and variants are ever returned.</summary>
[ApiController]
public class CatalogueController(AppDbContext db, CatalogueImageService images) : ControllerBase
{
    [HttpGet("api/brands")]
    public async Task<ActionResult<IReadOnlyList<BrandDto>>> Brands(CancellationToken ct)
    {
        var showUploads = await images.ModeAsync(ct) == CatalogueImageMode.Uploaded;
        var brands = await db.Brands.AsNoTracking()
            .Where(b => b.IsActive && b.Models.Any(m => m.IsActive && m.Variants.Any(v => v.IsActive)))
            .OrderBy(b => b.SortOrder).ThenBy(b => b.Name)
            .Select(b => new BrandDto(b.Id, b.Name, b.Slug,
                showUploads && b.ImageFile != null ? CatalogueImageService.Url("brands", b.Id, b.ImageFile) : null))
            .ToListAsync(ct);
        return Ok(brands);
    }

    [HttpGet("api/devices")]
    public async Task<ActionResult<IReadOnlyList<DeviceDto>>> Devices([FromQuery] int? brandId, CancellationToken ct)
    {
        var query = db.DeviceModels.AsNoTracking()
            .Where(m => m.IsActive && m.Brand!.IsActive && m.Variants.Any(v => v.IsActive));
        if (brandId is not null) query = query.Where(m => m.BrandId == brandId);
        var showUploads = await images.ModeAsync(ct) == CatalogueImageMode.Uploaded;
        var devices = await query
            .OrderBy(m => m.Name)
            .Select(m => new DeviceDto(m.Id, m.BrandId, m.Brand!.Name, m.Name, m.Slug, m.ReleaseYear, m.Description,
                showUploads && m.ImageFile != null ? CatalogueImageService.Url("devices", m.Id, m.ImageFile) : null))
            .ToListAsync(ct);
        return Ok(devices);
    }

    [HttpGet("api/devices/{id:int}/variants")]
    public async Task<ActionResult<IReadOnlyList<VariantDto>>> Variants(int id, CancellationToken ct)
    {
        var modelActive = await db.DeviceModels.AnyAsync(m => m.Id == id && m.IsActive && m.Brand!.IsActive, ct);
        if (!modelActive) throw ApiException.NotFound("This device");

        var rows = await db.DeviceVariants.AsNoTracking()
            .Where(v => v.DeviceModelId == id && v.IsActive)
            .OrderBy(v => v.RamGb).ThenBy(v => v.StorageGb)
            .Select(v => new { v.Id, v.RamGb, v.StorageGb })
            .ToListAsync(ct);
        return Ok(rows.Select(v => new VariantDto(v.Id, v.RamGb, v.StorageGb, $"{v.RamGb} GB RAM / {v.StorageGb} GB storage")).ToList());
    }

    [HttpGet("api/condition-questions")]
    public async Task<ActionResult<IReadOnlyList<QuestionDto>>> Questions(CancellationToken ct)
    {
        var questions = await db.ConditionQuestions.AsNoTracking()
            .Where(q => q.IsActive).Include(q => q.Options).OrderBy(q => q.SortOrder).ToListAsync(ct);
        var dtos = questions.Select(q => new QuestionDto(q.Id, q.Code, q.Text, q.HelpText, q.Category, q.SelectionType, q.IsRequired,
            q.Options.Where(o => o.IsActive).OrderBy(o => o.SortOrder)
                .Select(o => new OptionDto(o.Id, o.Code, o.Label, o.Description)).ToList(), q.ShowWhenOptionId, q.ModelKeywords))
            .Where(q => q.Options.Count > 0)
            .ToList();
        return Ok(dtos);
    }
}
