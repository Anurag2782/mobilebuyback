using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MobileBuyback.Api.Common;
using MobileBuyback.Api.Data;
using MobileBuyback.Api.Domain.Entities;
using MobileBuyback.Api.Dtos;
using MobileBuyback.Api.Valuation;

namespace MobileBuyback.Api.Import;

/// <summary>Bulk add/update of phones and base prices from an Excel/CSV sheet: preview first, then apply (all-or-nothing).</summary>
public class AdminImportService(AppDbContext db, TimeProvider time)
{
    public static readonly string[] Header = { "Brand", "Model", "RAM (GB)", "Storage (GB)", "Base buyback value (₹)", "Release year", "Active" };
    private static readonly double[] Widths = { 16, 26, 10, 14, 24, 13, 9 };
    public const string ExcelType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    // ---------------- downloads ----------------
    public byte[] Template() => XlsxWriter.Write("Prices", new[]
    {
        Header.Cast<object?>().ToArray(),
        new object?[] { "ExampleBrand", "Example Model 1", 8, 128, 15000, 2024, "Yes" },
        new object?[] { "ExampleBrand", "Example Model 1", 8, 256, 17000, 2024, "Yes" },
    }, Widths);

    public async Task<byte[]> ExportAsync(CancellationToken ct)
    {
        var variants = await db.DeviceVariants.AsNoTracking()
            .Include(v => v.DeviceModel).ThenInclude(m => m!.Brand)
            .OrderBy(v => v.DeviceModel!.Brand!.Name).ThenBy(v => v.DeviceModel!.Name).ThenBy(v => v.RamGb).ThenBy(v => v.StorageGb).ToListAsync(ct);
        var rows = new List<object?[]> { Header.Cast<object?>().ToArray() };
        rows.AddRange(variants.Select(v => new object?[] { v.DeviceModel!.Brand!.Name, v.DeviceModel.Name, v.RamGb, v.StorageGb, v.BaseBuybackValue, v.DeviceModel.ReleaseYear, v.IsActive ? "Yes" : "No" }));
        return XlsxWriter.Write("Prices", rows, Widths);
    }

    // ---------------- preview / apply ----------------
    private record Plan(ParseResult Parsed, List<PlannedRow> Rows, ImportSummary Summary);

    private async Task<Plan> BuildPlanAsync(Stream file, string fileName, CancellationToken ct)
    {
        List<SheetRow> sheet;
        try { sheet = SpreadsheetReader.Read(file, fileName); }
        catch (SpreadsheetException e) { throw ApiException.Validation("file", e.Message); }
        var parsed = ImportParser.Parse(sheet, time.GetUtcNow().Year);

        var variants = await db.DeviceVariants.AsNoTracking().Include(v => v.DeviceModel).ThenInclude(m => m!.Brand).ToListAsync(ct);
        var brands = await db.Brands.AsNoTracking().Select(b => b.Name).ToListAsync(ct);
        var models = await db.DeviceModels.AsNoTracking().Select(m => new { Brand = m.Brand!.Name, m.Name }).ToListAsync(ct);
        var existing = new ExistingCatalogue(brands, models.Select(m => (m.Brand, m.Name)).ToList(),
            variants.Select(v => new ExistingVariant(v.DeviceModel!.Brand!.Name, v.DeviceModel.Name, v.RamGb, v.StorageGb, v.BaseBuybackValue, v.IsActive)).ToList());
        var (rows, summary) = ImportPlanner.Plan(parsed.Rows, existing);
        return new Plan(parsed, rows, summary);
    }

    public async Task<ImportPreviewResponse> PreviewAsync(Stream file, string fileName, CancellationToken ct)
    {
        var plan = await BuildPlanAsync(file, fileName, ct);
        var rows = plan.Rows.Select(r => new ImportRowDto(r.Row.RowNumber, r.Row.Brand, r.Row.Model, r.Row.RamGb, r.Row.StorageGb, r.Row.Value, r.OldValue, r.Action, r.Row.Errors)).ToList();
        return new ImportPreviewResponse(plan.Parsed.FileErrors, rows, plan.Summary);
    }

    public async Task<ImportApplyResponse> ApplyAsync(Stream file, string fileName, int adminId, CancellationToken ct)
    {
        var plan = await BuildPlanAsync(file, fileName, ct);
        var problems = plan.Parsed.FileErrors.ToList();
        problems.AddRange(plan.Rows.Where(r => r.Action == ImportAction.Error).Take(10).Select(r => $"Row {r.Row.RowNumber}: {string.Join(" ", r.Row.Errors)}"));
        if (problems.Count > 0)
            throw ApiException.Validation("file", problems.Prepend("Nothing was imported. Please fix the file and try again.").ToArray());
        if (plan.Summary.Created + plan.Summary.Updated == 0) return new ImportApplyResponse(0, 0, plan.Summary.Unchanged, 0, 0);

        var now = time.GetUtcNow().UtcDateTime;
        var ci = StringComparer.OrdinalIgnoreCase;
        var brands = (await db.Brands.ToListAsync(ct)).ToDictionary(b => b.Name, ci);
        var models = (await db.DeviceModels.Include(m => m.Brand).ToListAsync(ct)).ToDictionary(m => m.Brand!.Name + "\u0001" + m.Name, ci);
        var variants = (await db.DeviceVariants.Include(v => v.DeviceModel).ThenInclude(m => m!.Brand).ToListAsync(ct))
            .ToDictionary(v => $"{v.DeviceModel!.Brand!.Name}|{v.DeviceModel.Name}|{v.RamGb}|{v.StorageGb}", ci);
        var brandSlugs = new HashSet<string>(brands.Values.Select(b => b.Slug));
        var modelSlugs = new HashSet<string>(models.Values.Select(m => m.Brand!.Name.ToLowerInvariant() + ":" + m.Slug));

        var audits = new List<PricingRuleAudit>(); var version = (await db.PricingSettings.AsNoTracking().FirstAsync(ct)).PricingVersion;
        PricingRuleAudit Audit(string action, string label, decimal? before, decimal after) => new()
        {
            Action = action, ChangedByAdminId = adminId, PricingVersionAfter = version,
            BeforeJson = before is null ? null : JsonSerializer.Serialize(new { label, baseBuybackValue = before, source = "import" }, SnapshotJson.Options),
            AfterJson = JsonSerializer.Serialize(new { label, baseBuybackValue = after, source = "import" }, SnapshotJson.Options)
        };

        foreach (var pr in plan.Rows)
        {
            var r = pr.Row; var label = $"{r.Brand} {r.Model} {r.RamGb}/{r.StorageGb}GB";
            var variantKey = $"{r.Brand}|{r.Model}|{r.RamGb}|{r.StorageGb}";
            if (pr.Action is ImportAction.UpdatePrice or ImportAction.UpdateOther)
            {
                var v = variants[variantKey];
                if (pr.Action == ImportAction.UpdatePrice) { audits.Add(Audit("BaseValueChanged", label, v.BaseBuybackValue, r.Value!.Value)); v.BaseBuybackValue = r.Value!.Value; v.BaseValueUpdatedAt = now; }
                if (r.Active is { } a) v.IsActive = a;
                continue;
            }
            if (pr.Action != ImportAction.Create) continue;

            if (!brands.TryGetValue(r.Brand, out var brand))
            {
                var baseSlug = Slug.Make(r.Brand); var slug = baseSlug; var n = 2;
                while (!brandSlugs.Add(slug)) slug = $"{baseSlug}-{n++}";
                brand = new Brand { Name = r.Brand, Slug = slug, SortOrder = brands.Count + 1 };
                db.Brands.Add(brand); brands[r.Brand] = brand;
            }
            var modelKey = r.Brand + "\u0001" + r.Model;
            if (!models.TryGetValue(modelKey, out var model))
            {
                var baseSlug = Slug.Make(r.Model); var slug = baseSlug; var n = 2;
                while (!modelSlugs.Add(brand.Name.ToLowerInvariant() + ":" + slug)) slug = $"{baseSlug}-{n++}";
                model = new DeviceModel { Brand = brand, Name = r.Model, Slug = slug, ReleaseYear = r.ReleaseYear };
                db.DeviceModels.Add(model); models[modelKey] = model;
            }
            else if (model.ReleaseYear is null && r.ReleaseYear is not null) model.ReleaseYear = r.ReleaseYear;

            var variant = new DeviceVariant { DeviceModel = model, RamGb = r.RamGb!.Value, StorageGb = r.StorageGb!.Value, BaseBuybackValue = r.Value!.Value, BaseValueUpdatedAt = now, IsActive = r.Active ?? true };
            db.DeviceVariants.Add(variant); variants[variantKey] = variant;
            audits.Add(Audit("BaseValueSet", label, null, r.Value!.Value));
        }
        foreach (var a in audits) db.PricingRuleAudits.Add(a);
        await db.SaveChangesAsync(ct);        // one save: everything is imported, or nothing is
        return new ImportApplyResponse(plan.Summary.Created, plan.Summary.Updated, plan.Summary.Unchanged, plan.Summary.NewBrands, plan.Summary.NewModels);
    }
}
