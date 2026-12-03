using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml;

namespace MobileBuyback.Api.Import;

public class SpreadsheetException(string message) : Exception(message);
public record SheetRow(int Number, string[] Cells);

/// <summary>
/// Reads .xlsx and .csv files with no third-party package. An .xlsx file is a zip of XML files; we read the first sheet.
/// Protections: size limits (zip bombs), no DTD/external entities (XML attacks), row limit.
/// </summary>
public static class SpreadsheetReader
{
    public const int MaxRows = 5000;
    public const long MaxUncompressedBytes = 20 * 1024 * 1024;

    public static List<SheetRow> Read(Stream stream, string fileName)
    {
        var ext = Path.GetExtension(fileName).ToLowerInvariant();
        return ext switch
        {
            ".xlsx" => ReadXlsx(stream),
            ".csv" or ".txt" => ReadCsv(stream),
            _ => throw new SpreadsheetException("Please upload an Excel file (.xlsx) or a CSV file (.csv)."),
        };
    }

    // ---------------- XLSX ----------------
    public static List<SheetRow> ReadXlsx(Stream stream)
    {
        ZipArchive zip;
        try { zip = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true); }
        catch (InvalidDataException) { throw new SpreadsheetException("This is not a valid .xlsx file. Open it in Excel and use Save As > Excel Workbook (.xlsx)."); }
        using (zip)
        {
            var shared = ReadSharedStrings(zip);
            var sheet = zip.GetEntry("xl/worksheets/sheet1.xml")
                ?? zip.Entries.Where(e => e.FullName.StartsWith("xl/worksheets/", StringComparison.Ordinal) && e.FullName.EndsWith(".xml", StringComparison.Ordinal))
                       .OrderBy(e => e.FullName, StringComparer.Ordinal).FirstOrDefault()
                ?? throw new SpreadsheetException("The workbook has no sheet.");
            if (sheet.Length > MaxUncompressedBytes) throw new SpreadsheetException("The sheet is too large.");

            var rows = new List<SheetRow>();
            using var s = sheet.Open();
            using var reader = XmlReader.Create(s, SafeXml());
            List<string>? cells = null; int rowNumber = 0; int nextRow = 1;
            while (reader.Read())
            {
                if (reader.NodeType == XmlNodeType.Element && reader.LocalName == "row")
                {
                    cells = new List<string>();
                    rowNumber = int.TryParse(reader.GetAttribute("r"), NumberStyles.None, CultureInfo.InvariantCulture, out var rn) ? rn : nextRow;
                    nextRow = rowNumber + 1;
                    if (reader.IsEmptyElement) { cells = null; }
                }
                else if (reader.NodeType == XmlNodeType.Element && reader.LocalName == "c" && cells is not null)
                {
                    var refAttr = reader.GetAttribute("r"); var type = reader.GetAttribute("t"); var value = "";
                    if (!reader.IsEmptyElement)
                    {
                        using var sub = reader.ReadSubtree();
                        while (sub.Read())
                        {
                            if (sub.NodeType != XmlNodeType.Element) continue;
                            if (sub.LocalName == "v") value = sub.ReadElementContentAsString();
                            else if (sub.LocalName == "t") value += sub.ReadElementContentAsString();   // inline string
                            else if (sub.LocalName == "rPh") sub.Skip();
                        }
                    }
                    if (type == "s" && int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var idx)) value = idx < shared.Count ? shared[idx] : "";
                    else if (type == "b") value = value == "1" ? "TRUE" : "FALSE";
                    var col = refAttr is null ? cells.Count : ColumnIndex(refAttr);
                    while (cells.Count <= col) cells.Add("");
                    cells[col] = value;
                }
                else if (reader.NodeType == XmlNodeType.EndElement && reader.LocalName == "row" && cells is not null)
                {
                    rows.Add(new SheetRow(rowNumber, cells.ToArray())); cells = null;
                    if (rows.Count > MaxRows) throw new SpreadsheetException($"The file has more than {MaxRows} rows. Please split it.");
                }
            }
            return rows;
        }
    }

    private static List<string> ReadSharedStrings(ZipArchive zip)
    {
        var list = new List<string>();
        var entry = zip.GetEntry("xl/sharedStrings.xml");
        if (entry is null) return list;
        if (entry.Length > MaxUncompressedBytes) throw new SpreadsheetException("The file is too large.");
        using var s = entry.Open();
        using var reader = XmlReader.Create(s, SafeXml());
        while (reader.Read())
        {
            if (reader.NodeType != XmlNodeType.Element || reader.LocalName != "si") continue;
            var sb = new StringBuilder();
            if (!reader.IsEmptyElement)
            {
                using var sub = reader.ReadSubtree();
                while (sub.Read())
                {
                    if (sub.NodeType != XmlNodeType.Element) continue;
                    if (sub.LocalName == "t") sb.Append(sub.ReadElementContentAsString());
                    else if (sub.LocalName == "rPh") sub.Skip();       // phonetic hints are not part of the text
                }
            }
            list.Add(sb.ToString());
            if (list.Count > 200_000) throw new SpreadsheetException("The file is too large.");
        }
        return list;
    }

    private static XmlReaderSettings SafeXml() => new() { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersFromEntities = 0 };

    /// <summary>"A" -> 0, "B" -> 1, "AA" -> 26 (the letters in a cell reference like "AB12").</summary>
    public static int ColumnIndex(string cellRef)
    {
        var n = 0;
        foreach (var ch in cellRef) { if (!char.IsAsciiLetter(ch)) break; n = n * 26 + (char.ToUpperInvariant(ch) - 'A' + 1); }
        return Math.Max(0, n - 1);
    }

    // ---------------- CSV ----------------
    public static List<SheetRow> ReadCsv(Stream stream)
    {
        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, leaveOpen: true);
        var text = reader.ReadToEnd();
        if (text.Length > MaxUncompressedBytes) throw new SpreadsheetException("The file is too large.");
        var firstLine = text.Split('\n', 2)[0];
        var delimiter = new[] { ',', ';', '\t' }.MaxBy(d => firstLine.Count(c => c == d));
        if (firstLine.Count(c => c == delimiter) == 0) delimiter = ',';

        var rows = new List<SheetRow>(); var row = new List<string>(); var field = new StringBuilder();
        var inQuotes = false; var line = 1; var recordStart = 1;
        void EndField() { row.Add(field.ToString()); field.Clear(); }
        void EndRow() { EndField(); rows.Add(new SheetRow(recordStart, row.ToArray())); row = new List<string>(); if (rows.Count > MaxRows) throw new SpreadsheetException($"The file has more than {MaxRows} rows. Please split it."); }
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (inQuotes)
            {
                if (c == '"') { if (i + 1 < text.Length && text[i + 1] == '"') { field.Append('"'); i++; } else inQuotes = false; }
                else { if (c == '\n') line++; field.Append(c); }
            }
            else if (c == '"' && field.Length == 0) inQuotes = true;
            else if (c == delimiter) EndField();
            else if (c == '\r') { }
            else if (c == '\n') { EndRow(); line++; recordStart = line; }
            else field.Append(c);
        }
        if (field.Length > 0 || row.Count > 0) EndRow();
        return rows;
    }
}

/// <summary>Writes a simple, valid .xlsx file (one sheet) with no third-party package.</summary>
public static class XlsxWriter
{
    public static byte[] Write(string sheetName, IEnumerable<object?[]> rows, double[]? columnWidths = null)
    {
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            Add(zip, "[Content_Types].xml",
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">" +
                "<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/>" +
                "<Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/>" +
                "<Override PartName=\"/xl/worksheets/sheet1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/></Types>");
            Add(zip, "_rels/.rels",
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
                "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>");
            Add(zip, "xl/workbook.xml",
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" " +
                "xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"><sheets><sheet name=\"" + Esc(CleanSheetName(sheetName)) + "\" sheetId=\"1\" r:id=\"rId1\"/></sheets></workbook>");
            Add(zip, "xl/_rels/workbook.xml.rels",
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
                "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet1.xml\"/></Relationships>");

            var sb = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">");
            if (columnWidths is { Length: > 0 })
            {
                sb.Append("<cols>");
                for (var i = 0; i < columnWidths.Length; i++) sb.Append(CultureInfo.InvariantCulture, $"<col min=\"{i + 1}\" max=\"{i + 1}\" width=\"{columnWidths[i]}\" customWidth=\"1\"/>");
                sb.Append("</cols>");
            }
            sb.Append("<sheetData>");
            var r = 0;
            foreach (var row in rows)
            {
                r++;
                sb.Append(CultureInfo.InvariantCulture, $"<row r=\"{r}\">");
                for (var c = 0; c < row.Length; c++)
                {
                    var cellRef = ColumnName(c) + r.ToString(CultureInfo.InvariantCulture);
                    switch (row[c])
                    {
                        case null: break;
                        case string s: sb.Append(CultureInfo.InvariantCulture, $"<c r=\"{cellRef}\" t=\"inlineStr\"><is><t xml:space=\"preserve\">{Esc(s)}</t></is></c>"); break;
                        case bool b: sb.Append(CultureInfo.InvariantCulture, $"<c r=\"{cellRef}\" t=\"b\"><v>{(b ? 1 : 0)}</v></c>"); break;
                        case IFormattable n: sb.Append(CultureInfo.InvariantCulture, $"<c r=\"{cellRef}\"><v>{n.ToString(null, CultureInfo.InvariantCulture)}</v></c>"); break;
                        default: sb.Append(CultureInfo.InvariantCulture, $"<c r=\"{cellRef}\" t=\"inlineStr\"><is><t xml:space=\"preserve\">{Esc(row[c]!.ToString() ?? "")}</t></is></c>"); break;
                    }
                }
                sb.Append("</row>");
            }
            sb.Append("</sheetData></worksheet>");
            Add(zip, "xl/worksheets/sheet1.xml", sb.ToString());
        }
        return ms.ToArray();
    }

    public static string ColumnName(int index)
    {
        var name = ""; index++;
        while (index > 0) { var rem = (index - 1) % 26; name = (char)('A' + rem) + name; index = (index - 1) / 26; }
        return name;
    }

    private static string CleanSheetName(string n)
    {
        var c = new string(n.Where(ch => "[]:*?/\\".IndexOf(ch) < 0).ToArray()).Trim();
        return c.Length == 0 ? "Sheet1" : c[..Math.Min(31, c.Length)];
    }

    private static string Esc(string s) => System.Security.SecurityElement.Escape(s) ?? "";
    private static void Add(ZipArchive zip, string path, string content)
    {
        using var w = new StreamWriter(zip.CreateEntry(path).Open(), new UTF8Encoding(false));
        w.Write(content);
    }
}
