using Microsoft.EntityFrameworkCore;
using MobileBuyback.Api.Common;
using MobileBuyback.Api.Data;
using MobileBuyback.Api.Domain.Entities;
using MobileBuyback.Api.Dtos;
using MobileBuyback.Api.Valuation;
using System.Text.Json;

namespace MobileBuyback.Api.Admin;

/// <summary>
/// Brands, models and variants. Nothing that customers' requests point to is ever hard-deleted:
/// the owner deactivates instead, so history stays intact.
/// </summary>
public class AdminCatalogueService(AppDbContext db, TimeProvider time, CatalogueImageService images)
{
    private static ApiException Conflict(string message) => new(409, "Conflict", message);
    private static void Require(List<string> errors, string field) { if (errors.Count > 0) throw ApiException.Validation(field, errors.ToArray()); }

    // ---------------- Brands ----------------
    public async Task<List<BrandAdminDto>> ListBrandsAsync(CancellationToken ct) =>
        await db.Brands.AsNoTracking().OrderBy(b => b.SortOrder).ThenBy(b => b.Name)
            .Select(b => new BrandAdminDto(b.Id, b.Name, b.Slug, b.IsActive, b.SortOrder, b.Models.Count,
                b.ImageFile != null ? CatalogueImageService.Url("brands", b.Id, b.ImageFile) : null)).ToListAsync(ct);

    public async Task<BrandAdminDto> SaveBrandAsync(int? id, SaveBrandRequest req, CancellationToken ct)
    {
        Require(CatalogueRules.ValidateName(req.Name, 100, "Brand name"), "name");
        var name = req.Name.Trim(); var lower = name.ToLowerInvariant();
        if (await db.Brands.AnyAsync(b => b.Name.ToLower() == lower && b.Id != (id ?? 0), ct)) throw Conflict($"A brand named \"{name}\" already exists.");

        Brand brand;
        if (id is null)
        {
            var baseSlug = Slug.Make(name); var slug = baseSlug; var n = 2;
            while (await db.Brands.AnyAsync(b => b.Slug == slug, ct)) slug = $"{baseSlug}-{n++}";
            brand = new Brand { Slug = slug };
            db.Brands.Add(brand);
        }
        else brand = await db.Brands.FirstOrDefaultAsync(b => b.Id == id, ct) ?? throw ApiException.NotFound("Brand");

        brand.Name = name; brand.IsActive = req.IsActive; brand.SortOrder = req.SortOrder;
        await db.SaveChangesAsync(ct);
        return new BrandAdminDto(brand.Id, brand.Name, brand.Slug, brand.IsActive, brand.SortOrder,
            await db.DeviceModels.CountAsync(m => m.BrandId == brand.Id, ct), CatalogueImageService.Url("brands", brand.Id, brand.ImageFile));
    }

    public async Task DeleteBrandAsync(int id, CancellationToken ct)
    {
        var brand = await db.Brands.FirstOrDefaultAsync(b => b.Id == id, ct) ?? throw ApiException.NotFound("Brand");
        if (await db.DeviceModels.AnyAsync(m => m.BrandId == id, ct)) throw Conflict("This brand still has models. Deactivate it instead of deleting.");
        db.Brands.Remove(brand);
        await db.SaveChangesAsync(ct);
        images.DeleteFile(brand.ImageFile);
    }

    // ---------------- Models ----------------
    public async Task<List<DeviceAdminDto>> ListDevicesAsync(int? brandId, CancellationToken ct)
    {
        var q = db.DeviceModels.AsNoTracking().Where(m => brandId == null || m.BrandId == brandId);
        return await q.OrderBy(m => m.Brand!.Name).ThenBy(m => m.Name)
            .Select(m => new DeviceAdminDto(m.Id, m.BrandId, m.Brand!.Name, m.Name, m.Slug, m.ReleaseYear, m.Description, m.IsActive, m.Variants.Count,
                m.ImageFile != null ? CatalogueImageService.Url("devices", m.Id, m.ImageFile) : null))
            .ToListAsync(ct);
    }

    public async Task<DeviceAdminDto> SaveDeviceAsync(int? id, SaveDeviceRequest req, CancellationToken ct)
    {
        var errors = CatalogueRules.ValidateName(req.Name, 150, "Model name");
        errors.AddRange(CatalogueRules.ValidateReleaseYear(req.ReleaseYear, time.GetUtcNow().Year));
        Require(errors, "model");
        var brand = await db.Brands.FirstOrDefaultAsync(b => b.Id == req.BrandId, ct) ?? throw ApiException.Validation("brandId", "Choose a valid brand.");
        var name = req.Name.Trim(); var lower = name.ToLowerInvariant();
        if (await db.DeviceModels.AnyAsync(m => m.BrandId == req.BrandId && m.Name.ToLower() == lower && m.Id != (id ?? 0), ct))
            throw Conflict($"{brand.Name} already has a model named \"{name}\".");

        DeviceModel model;
        if (id is null)
        {
            var baseSlug = Slug.Make(name); var slug = baseSlug; var n = 2;
            while (await db.DeviceModels.AnyAsync(m => m.BrandId == req.BrandId && m.Slug == slug, ct)) slug = $"{baseSlug}-{n++}";
            model = new DeviceModel { Slug = slug };
            db.DeviceModels.Add(model);
        }
        else
        {
            model = await db.DeviceModels.FirstOrDefaultAsync(m => m.Id == id, ct) ?? throw ApiException.NotFound("Model");
            if (model.BrandId != req.BrandId && await db.DeviceVariants.AnyAsync(v => v.DeviceModelId == model.Id, ct))
                throw Conflict("A model that already has versions cannot be moved to another brand.");
        }
        model.BrandId = req.BrandId; model.Name = name; model.ReleaseYear = req.ReleaseYear;
        model.Description = string.IsNullOrWhiteSpace(req.Description) ? null : req.Description.Trim(); model.IsActive = req.IsActive;
        await db.SaveChangesAsync(ct);
        return new DeviceAdminDto(model.Id, model.BrandId, brand.Name, model.Name, model.Slug, model.ReleaseYear, model.Description, model.IsActive,
            await db.DeviceVariants.CountAsync(v => v.DeviceModelId == model.Id, ct), CatalogueImageService.Url("devices", model.Id, model.ImageFile));
    }

    public async Task DeleteDeviceAsync(int id, CancellationToken ct)
    {
        var model = await db.DeviceModels.FirstOrDefaultAsync(m => m.Id == id, ct) ?? throw ApiException.NotFound("Model");
        if (await db.DeviceVariants.AnyAsync(v => v.DeviceModelId == id, ct) || await db.PricingRules.AnyAsync(r => r.DeviceModelId == id, ct))
            throw Conflict("This model still has versions or pricing rules. Deactivate it instead of deleting.");
        db.DeviceModels.Remove(model);
        await db.SaveChangesAsync(ct);
        images.DeleteFile(model.ImageFile);
    }

    // ---------------- Variants ----------------
    public async Task<List<VariantAdminDto>> ListVariantsAsync(int? deviceId, CancellationToken ct) =>
        await db.DeviceVariants.AsNoTracking().Where(v => deviceId == null || v.DeviceModelId == deviceId)
            .OrderBy(v => v.DeviceModel!.Name).ThenBy(v => v.RamGb).ThenBy(v => v.StorageGb)
            .Select(v => new VariantAdminDto(v.Id, v.DeviceModelId, v.DeviceModel!.Name, v.DeviceModel.Brand!.Name, v.RamGb, v.StorageGb,
                v.BaseBuybackValue, v.BaseValueUpdatedAt, v.IsActive)).ToListAsync(ct);

    public async Task<VariantAdminDto> SaveVariantAsync(int? id, int adminId, SaveVariantRequest req, CancellationToken ct)
    {
        Require(CatalogueRules.ValidateVariant(req.RamGb, req.StorageGb, req.BaseBuybackValue), "variant");
        var model = await db.DeviceModels.Include(m => m.Brand).FirstOrDefaultAsync(m => m.Id == req.DeviceModelId, ct)
            ?? throw ApiException.Validation("deviceModelId", "Choose a valid model.");
        if (await db.DeviceVariants.AnyAsync(v => v.DeviceModelId == req.DeviceModelId && v.RamGb == req.RamGb && v.StorageGb == req.StorageGb && v.Id != (id ?? 0), ct))
            throw Conflict($"{model.Name} already has a {req.RamGb} GB / {req.StorageGb} GB version.");

        var now = time.GetUtcNow().UtcDateTime;
        string? action = null; decimal? before = null;
        DeviceVariant variant;
        if (id is null)
        {
            variant = new DeviceVariant { DeviceModelId = req.DeviceModelId, BaseValueUpdatedAt = now };
            db.DeviceVariants.Add(variant);
            action = "BaseValueSet";
        }
        else
        {
            variant = await db.DeviceVariants.FirstOrDefaultAsync(v => v.Id == id, ct) ?? throw ApiException.NotFound("Version");
            var identityChanged = variant.DeviceModelId != req.DeviceModelId || variant.RamGb != req.RamGb || variant.StorageGb != req.StorageGb;
            if (identityChanged && await db.BuybackRequests.AnyAsync(r => r.DeviceVariantId == variant.Id, ct))
                throw Conflict("Customers already have requests for this version, so its model, RAM and storage cannot change. Create a new version instead.");
            if (variant.BaseBuybackValue != req.BaseBuybackValue) { action = "BaseValueChanged"; before = variant.BaseBuybackValue; variant.BaseValueUpdatedAt = now; }
            variant.DeviceModelId = req.DeviceModelId;
        }
        variant.RamGb = req.RamGb; variant.StorageGb = req.StorageGb; variant.BaseBuybackValue = req.BaseBuybackValue; variant.IsActive = req.IsActive;
        await db.SaveChangesAsync(ct);

        if (action is not null)   // base price changes are audited too (needs the new id, so saved in a second step)
        {
            var label = $"{model.Brand!.Name} {model.Name} {req.RamGb}/{req.StorageGb}GB";
            var settings = await db.PricingSettings.AsNoTracking().FirstAsync(ct);
            db.PricingRuleAudits.Add(new PricingRuleAudit
            {
                Action = action, ChangedByAdminId = adminId, PricingVersionAfter = settings.PricingVersion,
                BeforeJson = before is null ? null : JsonSerializer.Serialize(new { variantId = variant.Id, label, baseBuybackValue = before }, SnapshotJson.Options),
                AfterJson = JsonSerializer.Serialize(new { variantId = variant.Id, label, baseBuybackValue = req.BaseBuybackValue }, SnapshotJson.Options)
            });
            await db.SaveChangesAsync(ct);
        }
        return new VariantAdminDto(variant.Id, variant.DeviceModelId, model.Name, model.Brand!.Name, variant.RamGb, variant.StorageGb,
            variant.BaseBuybackValue, variant.BaseValueUpdatedAt, variant.IsActive);
    }

    public async Task DeleteVariantAsync(int id, CancellationToken ct)
    {
        var v = await db.DeviceVariants.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw ApiException.NotFound("Version");
        if (await db.BuybackRequests.AnyAsync(r => r.DeviceVariantId == id, ct))
            throw Conflict("Customers already have requests for this version. Deactivate it instead of deleting.");
        db.DeviceVariants.Remove(v);
        await db.SaveChangesAsync(ct);
    }
}
