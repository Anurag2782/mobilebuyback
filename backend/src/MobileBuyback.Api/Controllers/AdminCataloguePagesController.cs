using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MobileBuyback.Api.Data;

using MobileBuyback.Api.Admin;

namespace MobileBuyback.Api.Controllers;

/// <summary>Same JSON shape as the request list: items, page, pageSize, totalCount, totalPages.</summary>
public record CataloguePage<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount, int TotalPages);

public record CatalogueDeviceRow(int Id, int BrandId, string BrandName, string Name, string Slug, int? ReleaseYear, string? Description, bool IsActive, int VariantCount, string? ImageUrl);
public record CatalogueVariantRow(int Id, int DeviceModelId, string ModelName, string BrandName, int RamGb, int StorageGb, decimal BaseBuybackValue, DateTime BaseValueUpdatedAt, bool IsActive);

/// <summary>Owner only: the Models and Versions tables, one page at a time. The database does the paging and searching, so thousands of phones stay fast.</summary>
[ApiController]
[Route("api/admin/catalogue")]
[Authorize(Roles = "Admin")]   // use exactly what your other owner-only admin controllers use
public class AdminCataloguePagesController(AppDbContext db) : ControllerBase
{
    private const int MaxPageSize = 100;

    private static (int Page, int Size) Clamp(int page, int pageSize) => (Math.Max(1, page), Math.Clamp(pageSize, 1, MaxPageSize));
    private static CataloguePage<T> Result<T>(List<T> items, int page, int size, int total) => new(items, page, size, total, Math.Max(1, (int)Math.Ceiling(total / (double)size)));

    [HttpGet("devices/page")]
    public async Task<ActionResult<CataloguePage<CatalogueDeviceRow>>> Devices([FromQuery] int? brandId, [FromQuery] string? q, [FromQuery] int page = 1, [FromQuery] int pageSize = 25, CancellationToken ct = default)
    {
        var (p, size) = Clamp(page, pageSize);
        var query = db.DeviceModels.AsNoTracking().AsQueryable();
        if (brandId is not null) query = query.Where(m => m.BrandId == brandId);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim().ToLower();
            query = query.Where(m => m.Name.ToLower().Contains(term) || m.Brand!.Name.ToLower().Contains(term));
        }
        var total = await query.CountAsync(ct);
        var items = await query.OrderBy(m => m.Brand!.Name).ThenBy(m => m.Name).ThenBy(m => m.Id).Skip((p - 1) * size).Take(size)
            .Select(m => new CatalogueDeviceRow(m.Id, m.BrandId, m.Brand!.Name, m.Name, m.Slug, m.ReleaseYear, m.Description, m.IsActive, m.Variants.Count,
                m.ImageFile != null ? CatalogueImageService.Url("devices", m.Id, m.ImageFile) : null))
            .ToListAsync(ct);
        return Result(items, p, size, total);
    }

    [HttpGet("variants/page")]
    public async Task<ActionResult<CataloguePage<CatalogueVariantRow>>> Variants([FromQuery] int? deviceId, [FromQuery] string? q, [FromQuery] int page = 1, [FromQuery] int pageSize = 25, CancellationToken ct = default)
    {
        var (p, size) = Clamp(page, pageSize);
        var query = db.DeviceVariants.AsNoTracking().AsQueryable();
        if (deviceId is not null) query = query.Where(v => v.DeviceModelId == deviceId);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim().ToLower();
            query = query.Where(v => v.DeviceModel!.Name.ToLower().Contains(term) || v.DeviceModel.Brand!.Name.ToLower().Contains(term));
        }
        var total = await query.CountAsync(ct);
        var items = await query.OrderBy(v => v.DeviceModel!.Brand!.Name).ThenBy(v => v.DeviceModel!.Name).ThenBy(v => v.RamGb).ThenBy(v => v.StorageGb).ThenBy(v => v.Id)
            .Skip((p - 1) * size).Take(size)
            .Select(v => new CatalogueVariantRow(v.Id, v.DeviceModelId, v.DeviceModel!.Name, v.DeviceModel.Brand!.Name, v.RamGb, v.StorageGb, v.BaseBuybackValue, v.BaseValueUpdatedAt, v.IsActive))
            .ToListAsync(ct);
        return Result(items, p, size, total);
    }
}
