using System.Text;
using MobileBuyback.Api.Import;
using Xunit;

namespace MobileBuyback.Tests.Import;

public class SpreadsheetTests
{
    private static List<SheetRow> Csv(string text) => SpreadsheetReader.ReadCsv(new MemoryStream(Encoding.UTF8.GetBytes(text)));

    [Fact] public void Csv_with_commas_quotes_and_a_byte_order_mark_is_read()
    {
        var rows = Csv("\uFEFFBrand,Model,Price\r\nApple,\"iPhone 13, 128\",\"30,000\"\r\n\"Say \"\"hi\"\"\",x,1");
        Assert.Equal(3, rows.Count);
        Assert.Equal("Brand", rows[0].Cells[0]);
        Assert.Equal("iPhone 13, 128", rows[1].Cells[1]);
        Assert.Equal("30,000", rows[1].Cells[2]);
        Assert.Equal("Say \"hi\"", rows[2].Cells[0]);
    }
    [Fact] public void Semicolon_and_tab_separated_files_are_detected()
    {
        Assert.Equal("b", Csv("a;b;c\n1;2;3")[0].Cells[1]);
        Assert.Equal("c", Csv("a\tb\tc\n1\t2\t3")[0].Cells[2]);
    }
    [Fact] public void Csv_row_numbers_follow_the_lines() { var rows = Csv("h1,h2\n\nx,y"); Assert.Equal(1, rows[0].Number); Assert.Equal(3, rows[2].Number); }
    [Fact] public void Column_letters_become_indexes() { Assert.Equal(0, SpreadsheetReader.ColumnIndex("A1")); Assert.Equal(25, SpreadsheetReader.ColumnIndex("Z9")); Assert.Equal(26, SpreadsheetReader.ColumnIndex("AA3")); Assert.Equal("AA", XlsxWriter.ColumnName(26)); Assert.Equal("C", XlsxWriter.ColumnName(2)); }

    [Fact] public void A_real_excel_file_made_by_another_library_is_read()
    {
        var rows = SpreadsheetReader.ReadXlsx(new MemoryStream(Fixtures.OpenpyxlPrices()));
        Assert.Equal("Brand", rows[0].Cells[0]);
        Assert.Equal("Base buyback value (₹)", rows[0].Cells[4]);
        Assert.Equal("30000", rows[1].Cells[4]);
        Assert.Equal("₹33,500", rows[2].Cells[4]);
        Assert.Equal(6, rows.Last().Number);
    }

    [Fact] public void What_we_write_we_can_read_back_including_special_characters()
    {
        var bytes = XlsxWriter.Write("Prices", new[]
        {
            new object?[] { "Brand", "Model", "RAM", "Price" },
            new object?[] { "Apple", "iPhone <13> & \"Max\"", 4, 30000.5m },
            new object?[] { "वनप्लस", "12R", 8, null, "extra" },
        });
        var rows = SpreadsheetReader.ReadXlsx(new MemoryStream(bytes));
        Assert.Equal(3, rows.Count);
        Assert.Equal("iPhone <13> & \"Max\"", rows[1].Cells[1]);
        Assert.Equal("30000.5", rows[1].Cells[3]);
        Assert.Equal("वनप्लस", rows[2].Cells[0]);
        Assert.Equal("extra", rows[2].Cells[4]);
    }

    [Fact] public void Files_that_are_not_spreadsheets_are_refused_with_a_clear_message()
    {
        var ex = Assert.Throws<SpreadsheetException>(() => SpreadsheetReader.ReadXlsx(new MemoryStream(Encoding.UTF8.GetBytes("this is not a zip file at all"))));
        Assert.Contains("not a valid .xlsx", ex.Message);
        Assert.Throws<SpreadsheetException>(() => SpreadsheetReader.Read(new MemoryStream(new byte[] { 1 }), "malware.exe"));
    }

    [Fact] public void A_zip_without_a_sheet_is_refused()
    {
        using var ms = new MemoryStream();
        using (var zip = new System.IO.Compression.ZipArchive(ms, System.IO.Compression.ZipArchiveMode.Create, true)) { zip.CreateEntry("hello.txt"); }
        Assert.Throws<SpreadsheetException>(() => SpreadsheetReader.ReadXlsx(new MemoryStream(ms.ToArray())));
    }

    [Fact] public void Xml_with_a_dtd_is_refused_not_expanded()
    {
        // An "XML bomb / external entity" attempt inside a workbook must not be processed.
        using var ms = new MemoryStream();
        using (var zip = new System.IO.Compression.ZipArchive(ms, System.IO.Compression.ZipArchiveMode.Create, true))
        {
            using var w = new StreamWriter(zip.CreateEntry("xl/worksheets/sheet1.xml").Open());
            w.Write("<?xml version=\"1.0\"?><!DOCTYPE x [<!ENTITY a \"aaaaaaaaaa\"><!ENTITY b \"&a;&a;&a;&a;\">]><worksheet><sheetData><row r=\"1\"><c r=\"A1\"><v>&b;</v></c></row></sheetData></worksheet>");
        }
        Assert.Throws<System.Xml.XmlException>(() => SpreadsheetReader.ReadXlsx(new MemoryStream(ms.ToArray())));
    }
}

public class ImportParserTests
{
    private static List<SheetRow> Sheet(params string[][] rows) => rows.Select((r, i) => new SheetRow(i + 1, r)).ToList();
    private static readonly string[] Header = { "Brand", "Model", "RAM (GB)", "Storage (GB)", "Base buyback value" };

    [Fact] public void A_normal_sheet_is_parsed()
    {
        var r = ImportParser.Parse(Sheet(Header, new[] { "Apple", "iPhone 13", "4", "128", "30000" }), 2026);
        Assert.Empty(r.FileErrors);
        var row = r.Rows.Single();
        Assert.Equal("Apple", row.Brand); Assert.Equal(4, row.RamGb); Assert.Equal(128, row.StorageGb); Assert.Equal(30000m, row.Value); Assert.Empty(row.Errors);
    }
    [Fact] public void Column_titles_are_matched_loosely_and_in_any_order()
    {
        var r = ImportParser.Parse(Sheet(new[] { "Price (₹)", "phone", "ROM", "memory", "COMPANY" }, new[] { "9,000", "Redmi Note 12", "128 GB", "6", "Xiaomi" }), 2026);
        Assert.Empty(r.FileErrors);
        Assert.Equal("Xiaomi", r.Rows[0].Brand); Assert.Equal(6, r.Rows[0].RamGb); Assert.Equal(9000m, r.Rows[0].Value);
    }
    [Fact] public void Missing_columns_are_reported_by_name()
    {
        var r = ImportParser.Parse(Sheet(new[] { "Brand", "Model", "RAM" }, new[] { "a", "b", "4" }), 2026);
        Assert.Equal(1, r.FileErrors.Count);
        Assert.Contains("Storage (GB)", r.FileErrors[0]); Assert.Contains("Base buyback value", r.FileErrors[0]);
    }
    [Fact] public void An_empty_file_or_header_only_file_is_reported()
    {
        Assert.Equal(1, ImportParser.Parse(Sheet(), 2026).FileErrors.Count);
        Assert.Equal(1, ImportParser.Parse(Sheet(Header), 2026).FileErrors.Count);
    }
    [Fact] public void Blank_rows_are_skipped_and_row_numbers_are_kept()
    {
        var r = ImportParser.Parse(new List<SheetRow> { new(1, Header), new(2, new[] { "", "", "", "", "" }), new(5, new[] { "A", "B", "4", "64", "100" }) }, 2026);
        Assert.Equal(5, r.Rows.Single().RowNumber);
    }
    [Fact] public void Messy_cell_formats_are_understood()
    {
        Assert.Equal(1024, ImportParser.ParseGb("1TB", true)); Assert.Equal(128, ImportParser.ParseGb(" 128 gb ", true)); Assert.Equal(8, ImportParser.ParseGb("8", false));
        Assert.Null(ImportParser.ParseGb("1TB", false)); Assert.Null(ImportParser.ParseGb("abc", true)); Assert.Null(ImportParser.ParseGb("12.5", true));
        Assert.Equal(18000m, ImportParser.ParseMoney("₹18,000")); Assert.Equal(18000m, ImportParser.ParseMoney("Rs. 18000")); Assert.Equal(29000m, ImportParser.ParseMoney("28999.999999999996"));
        Assert.Null(ImportParser.ParseMoney("")); Assert.Null(ImportParser.ParseMoney("abc")); Assert.Null(ImportParser.ParseMoney("-5")); Assert.Null(ImportParser.ParseMoney("99999999999"));
        Assert.Equal(true, ImportParser.ParseYesNo("Yes")); Assert.Equal(false, ImportParser.ParseYesNo("hidden")); Assert.Null(ImportParser.ParseYesNo("maybe"));
    }
    [Fact] public void Bad_rows_get_clear_messages()
    {
        var r = ImportParser.Parse(Sheet(Header,
            new[] { "", "X", "4", "128", "100" },
            new[] { "A", "B", "zero", "128", "100" },
            new[] { "A", "C", "4", "128", "free" },
            new[] { "A", "D", "999", "128", "100" }), 2026);
        Assert.All(r.Rows, row => Assert.True(row.Errors.Count >= 1));
        Assert.Contains("Brand", r.Rows[0].Errors[0]);
        Assert.Contains("RAM", r.Rows[1].Errors[0]);
        Assert.Contains("base buyback value", r.Rows[2].Errors[0]);
    }
    [Fact] public void The_same_phone_twice_in_one_file_is_flagged_on_the_second_row()
    {
        var r = ImportParser.Parse(Sheet(Header, new[] { "Apple", "iPhone 13", "4", "128", "100" }, new[] { "APPLE", "iphone 13", "4", "128", "200" }), 2026);
        Assert.Empty(r.Rows[0].Errors);
        Assert.Contains("Duplicate of row 2", r.Rows[1].Errors.Single());
    }
    [Fact] public void Optional_year_and_active_columns_are_validated()
    {
        var r = ImportParser.Parse(Sheet(new[] { "Brand", "Model", "RAM", "Storage", "Price", "Year", "Active" },
            new[] { "A", "B", "4", "64", "100", "2023", "No" }, new[] { "A", "C", "4", "64", "100", "1990", "Maybe" }), 2026);
        Assert.Equal(2023, r.Rows[0].ReleaseYear); Assert.Equal(false, r.Rows[0].Active); Assert.Empty(r.Rows[0].Errors);
        Assert.Equal(2, r.Rows[1].Errors.Count);
    }

    [Fact] public void The_real_excel_file_parses_into_the_expected_prices()
    {
        var parsed = ImportParser.Parse(SpreadsheetReader.ReadXlsx(new MemoryStream(Fixtures.OpenpyxlPrices())), 2026);
        Assert.Empty(parsed.FileErrors);
        Assert.Equal(4, parsed.Rows.Count);
        Assert.All(parsed.Rows, r => Assert.Empty(r.Errors));
        Assert.Equal(33500m, parsed.Rows[1].Value);
        Assert.Equal(1024, parsed.Rows[2].StorageGb);
        Assert.Equal(29000m, parsed.Rows[2].Value);
        Assert.Equal("Xiaomi", parsed.Rows[3].Brand);       // surrounding spaces trimmed
    }
}

public class ImportPlannerTests
{
    private static ParsedRow Row(int n, string brand, string model, int ram, int storage, decimal value, bool? active = null, params string[] errors) =>
        new(n, brand, model, ram, storage, value, null, active, errors);

    private static readonly ExistingCatalogue Existing = new(
        new[] { "Apple" }, new[] { ("Apple", "iPhone 13") },
        new[] { new ExistingVariant("Apple", "iPhone 13", 4, 128, 30000m, true) });

    [Fact] public void Each_row_is_classified_correctly()
    {
        var (rows, s) = ImportPlanner.Plan(new[]
        {
            Row(2, "Apple", "iPhone 13", 4, 128, 30000m),                  // same price: unchanged
            Row(3, "apple", "IPHONE 13", 4, 128, 28000m),                  // price change (names match case-insensitively)
            Row(4, "Apple", "iPhone 13", 4, 256, 33000m),                  // new version of an existing model
            Row(5, "Samsung", "Galaxy S23", 8, 128, 28000m),               // new brand and model
            Row(6, "Samsung", "Galaxy S23", 8, 256, 31000m),               // new version of the model created just above
            Row(7, "Apple", "iPhone 13", 4, 64, 1m, errors: "bad"),
        }, Existing);
        Assert.Equal(new[] { ImportAction.Unchanged, ImportAction.UpdatePrice, ImportAction.Create, ImportAction.Create, ImportAction.Create, ImportAction.Error }, rows.Select(r => r.Action).ToArray());
        Assert.Equal(30000m, rows[1].OldValue);
        Assert.Equal(new ImportSummary(6, 3, 1, 1, 1, 1, 1), s);          // only ONE new brand and ONE new model although Samsung appears twice
        Assert.True(rows[3].NewBrand && rows[3].NewModel);
        Assert.False(rows[4].NewBrand || rows[4].NewModel);
    }

    [Fact] public void Changing_only_visibility_counts_as_an_update()
    {
        var (rows, s) = ImportPlanner.Plan(new[] { Row(2, "Apple", "iPhone 13", 4, 128, 30000m, active: false) }, Existing);
        Assert.Equal(ImportAction.UpdateOther, rows[0].Action);
        Assert.Equal(1, s.Updated);
    }

    [Fact] public void Importing_the_same_file_twice_changes_nothing_the_second_time()
    {
        var file = new[] { Row(2, "Apple", "iPhone 13", 4, 128, 30000m), Row(3, "Apple", "iPhone 13", 4, 256, 33000m) };
        var afterFirst = new ExistingCatalogue(new[] { "Apple" }, new[] { ("Apple", "iPhone 13") },
            new[] { new ExistingVariant("Apple", "iPhone 13", 4, 128, 30000m, true), new ExistingVariant("Apple", "iPhone 13", 4, 256, 33000m, true) });
        var (_, s) = ImportPlanner.Plan(file, afterFirst);
        Assert.Equal(2, s.Unchanged); Assert.Equal(0, s.Created); Assert.Equal(0, s.Updated);
    }
}
