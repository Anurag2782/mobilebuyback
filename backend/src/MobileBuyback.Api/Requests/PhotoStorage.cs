using Microsoft.Extensions.Options;

namespace MobileBuyback.Api.Requests;

public class UploadOptions
{
    public const string SectionName = "Uploads";
    public string Path { get; set; } = "/app/uploads";
    public int MaxFiles { get; set; } = 5;
    /// <summary>Photos a customer must add before the request can be sent.</summary>
    public int MinCustomerPhotos { get; set; } = 2;
    public long MaxFileSizeBytes { get; set; } = 5 * 1024 * 1024;
}

public record StoredPhoto(string StoredFileName, string OriginalFileName, string ContentType, long SizeBytes);

/// <summary>
/// Saves photos OUTSIDE any web-served folder using random file names (the customer's file name is never used on disk).
/// Photos are only ever served back through an authenticated admin endpoint.
/// </summary>
public class PhotoStorage(IOptions<UploadOptions> options)
{
    private readonly UploadOptions _o = options.Value;

    public async Task<StoredPhoto> SaveAsync(IFormFile file, CancellationToken ct)
    {
        Directory.CreateDirectory(_o.Path);
        var stored = $"{Guid.NewGuid():N}{PhotoValidator.SafeExtension(file.FileName)}";
        var full = System.IO.Path.Combine(_o.Path, stored);
        await using (var target = new FileStream(full, FileMode.CreateNew, FileAccess.Write))
            await file.CopyToAsync(target, ct);
        return new StoredPhoto(stored, System.IO.Path.GetFileName(file.FileName), file.ContentType, file.Length);
    }

    /// <summary>
    /// Maps a stored file name (from the database) to a full path, refusing anything that is not a plain file
    /// name inside the uploads folder (blocks "../" tricks). Returns false if the file is missing.
    /// </summary>
    public bool TryResolve(string storedFileName, out string fullPath)
    {
        fullPath = "";
        if (string.IsNullOrWhiteSpace(storedFileName) || System.IO.Path.GetFileName(storedFileName) != storedFileName) return false;
        var root = System.IO.Path.GetFullPath(_o.Path);
        var candidate = System.IO.Path.GetFullPath(System.IO.Path.Combine(root, storedFileName));
        if (!candidate.StartsWith(root + System.IO.Path.DirectorySeparatorChar, StringComparison.Ordinal)) return false;
        if (!File.Exists(candidate)) return false;
        fullPath = candidate;
        return true;
    }

    public void DeleteQuietly(IEnumerable<StoredPhoto> photos)
    {
        foreach (var p in photos)
        {
            try { File.Delete(System.IO.Path.Combine(_o.Path, p.StoredFileName)); } catch { /* best-effort cleanup */ }
        }
    }
}
