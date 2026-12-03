namespace MobileBuyback.Api.Import;

/// <summary>Checks an uploaded Excel/CSV file before it is read: size, extension and that the content matches the extension.</summary>
public static class UploadCheck
{
    public const long MaxBytes = 2 * 1024 * 1024;

    public static List<string> Validate(string? fileName, long length, byte[] header)
    {
        var errors = new List<string>();
        var ext = Path.GetExtension(fileName ?? "").ToLowerInvariant();
        if (length <= 0) { errors.Add("Please choose a file."); return errors; }
        if (length > MaxBytes) errors.Add($"The file is too large (maximum {MaxBytes / (1024 * 1024)} MB).");
        if (ext is not (".xlsx" or ".csv" or ".txt")) { errors.Add("Please upload an Excel file (.xlsx) or a CSV file (.csv)."); return errors; }
        if (ext == ".xlsx" && !(header.Length >= 4 && header[0] == 0x50 && header[1] == 0x4B && header[2] == 0x03 && header[3] == 0x04))
            errors.Add("This file is not a real .xlsx workbook. In Excel use File > Save As > Excel Workbook (.xlsx).");
        if (ext != ".xlsx" && header.Contains((byte)0))
            errors.Add("This does not look like a text/CSV file.");
        return errors;
    }
}
