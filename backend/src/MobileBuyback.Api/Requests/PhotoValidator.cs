namespace MobileBuyback.Api.Requests;

public record PhotoCheck(string FileName, string ContentType, long Length, byte[] Header);

/// <summary>
/// Validates uploads by extension, declared MIME type, size AND the real file signature ("magic bytes"),
/// so a renamed .exe or .html file is rejected.
/// </summary>
public static class PhotoValidator
{
    private static readonly Dictionary<string, string[]> AllowedTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        [".jpg"] = new[] { "image/jpeg" }, [".jpeg"] = new[] { "image/jpeg" },
        [".png"] = new[] { "image/png" }, [".webp"] = new[] { "image/webp" }
    };

    public static List<string> Validate(IReadOnlyList<PhotoCheck> photos, int maxFiles, long maxBytes)
    {
        var errors = new List<string>();
        if (photos.Count > maxFiles) errors.Add($"You can upload at most {maxFiles} photos.");
        foreach (var p in photos)
        {
            var name = Path.GetFileName(p.FileName);
            var ext = Path.GetExtension(name);
            if (p.Length <= 0) { errors.Add($"{name}: the file is empty."); continue; }
            if (p.Length > maxBytes) errors.Add($"{name}: larger than {maxBytes / (1024 * 1024)} MB.");
            if (!AllowedTypes.TryGetValue(ext, out var mimes)) { errors.Add($"{name}: only JPG, PNG or WebP photos are allowed."); continue; }
            if (!mimes.Contains(p.ContentType, StringComparer.OrdinalIgnoreCase)) errors.Add($"{name}: file type does not match its extension.");
            else if (!SignatureMatches(ext, p.Header)) errors.Add($"{name}: the file is not a real image.");
        }
        return errors;
    }

    public static string SafeExtension(string fileName) => Path.GetExtension(fileName).ToLowerInvariant() switch
    {
        ".jpeg" => ".jpg", var e => e
    };

    private static bool SignatureMatches(string ext, byte[] h)
    {
        switch (ext.ToLowerInvariant())
        {
            case ".jpg": case ".jpeg": return h.Length >= 3 && h[0] == 0xFF && h[1] == 0xD8 && h[2] == 0xFF;
            case ".png": return h.Length >= 8 && h[0] == 0x89 && h[1] == 0x50 && h[2] == 0x4E && h[3] == 0x47
                                  && h[4] == 0x0D && h[5] == 0x0A && h[6] == 0x1A && h[7] == 0x0A;
            case ".webp": return h.Length >= 12 && h[0] == 'R' && h[1] == 'I' && h[2] == 'F' && h[3] == 'F'
                                   && h[8] == 'W' && h[9] == 'E' && h[10] == 'B' && h[11] == 'P';
            default: return false;
        }
    }
}
