using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MobileBuyback.Api.Common;
using MobileBuyback.Api.Data;
using MobileBuyback.Api.Domain.Entities;
using MobileBuyback.Api.Domain.Enums;
using MobileBuyback.Api.Requests;

namespace MobileBuyback.Api.Admin;

/// <summary>Pictures for brands and models, and the website setting that decides whether they are shown.</summary>
public class CatalogueImageService(AppDbContext db, PhotoStorage storage, IOptions<UploadOptions> uploads)
{
    public const long MaxBytes = 2 * 1024 * 1024;

    /// <summary>The address changes when the picture changes, so browsers can cache it for a long time.</summary>
    public static string? Url(string kind, int id, string? file) => file is null ? null : $"/api/{kind}/{id}/image?v={file[..8]}";

    public async Task<CatalogueImageMode> ModeAsync(CancellationToken ct) =>
        await db.SiteSettings.AsNoTracking().OrderBy(s => s.Id).Select(s => (CatalogueImageMode?)s.ImageMode).FirstOrDefaultAsync(ct)
        ?? CatalogueImageMode.None;

    public async Task SetModeAsync(CatalogueImageMode mode, CancellationToken ct)
    {
        if (!Enum.IsDefined(mode)) throw ApiException.Validation("imageMode", "Choose one of the three picture options.");
        var s = await db.SiteSettings.OrderBy(x => x.Id).FirstOrDefaultAsync(ct);
        if (s is null) db.SiteSettings.Add(s = new SiteSettings());
        s.ImageMode = mode;
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Stored file of a brand or model picture. Only these files are public: customer and ID photos never are.</summary>
    public async Task<(string Path, string ContentType)> OpenAsync(bool brand, int id, CancellationToken ct)
    {
        var file = brand
            ? await db.Brands.Where(b => b.Id == id).Select(b => b.ImageFile).FirstOrDefaultAsync(ct)
            : await db.DeviceModels.Where(m => m.Id == id).Select(m => m.ImageFile).FirstOrDefaultAsync(ct);
        if (file is null || !storage.TryResolve(file, out var path)) throw ApiException.NotFound("Picture");
        var type = System.IO.Path.GetExtension(file) switch { ".png" => "image/png", ".webp" => "image/webp", _ => "image/jpeg" };
        return (path, type);
    }

    public async Task<string?> SetAsync(bool brand, int id, IFormFile? file, CancellationToken ct)
    {
        if (file is null) throw ApiException.Validation("file", "Please choose a picture.");
        var header = new byte[12];
        await using (var stream = file.OpenReadStream()) { var n = await stream.ReadAtLeastAsync(header, header.Length, false, ct); header = header[..n]; }
        var errors = PhotoValidator.Validate(new[] { new PhotoCheck(file.FileName, file.ContentType, file.Length, header) }, 1, Math.Min(MaxBytes, uploads.Value.MaxFileSizeBytes));
        if (errors.Count > 0) throw ApiException.Validation("file", errors.ToArray());
        return await ReplaceAsync(brand, id, file, ct);
    }

    public Task<string?> RemoveAsync(bool brand, int id, CancellationToken ct) => ReplaceAsync(brand, id, null, ct);

    public void DeleteFile(string? file)
    {
        if (file is not null) storage.DeleteQuietly(new[] { new StoredPhoto(file, "", "", 0) });
    }

    private async Task<string?> ReplaceAsync(bool brand, int id, IFormFile? file, CancellationToken ct)
    {
        var b = brand ? await db.Brands.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw ApiException.NotFound("Brand") : null;
        var m = brand ? null : await db.DeviceModels.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw ApiException.NotFound("Model");
        var old = b?.ImageFile ?? m?.ImageFile;
        var stored = file is null ? null : await storage.SaveAsync(file, ct);
        if (b is not null) b.ImageFile = stored?.StoredFileName; else m!.ImageFile = stored?.StoredFileName;
        try { await db.SaveChangesAsync(ct); }
        catch { if (stored is not null) storage.DeleteQuietly(new[] { stored }); throw; }
        DeleteFile(old);
        return Url(brand ? "brands" : "devices", id, stored?.StoredFileName);
    }
}
