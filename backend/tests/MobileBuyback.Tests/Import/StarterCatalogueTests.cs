using MobileBuyback.Api.Import;
using Xunit;

namespace MobileBuyback.Tests.Import;

public class StarterCatalogueTests
{
    private static readonly DateTime Today = new(2026, 12, 11, 0, 0, 0, DateTimeKind.Utc);
    private static StarterPhone P(string brand, decimal launch, int year, int month) => new(brand, "Test", year, month, 8, 128, launch);

    // ---------- the built-in list ----------
    [Fact] public void The_built_in_list_loads_and_is_big_enough_to_matter()
    {
        var phones = StarterCatalogue.LoadEmbedded();
        Assert.True(phones.Count >= 400);
        Assert.True(phones.Select(p => p.Brand).Distinct().Count() >= 10);
    }

    [Fact] public void Every_row_passes_the_normal_import_checks_with_no_errors()
    {
        var parsed = ImportParser.Parse(StarterCatalogue.ToSheet(StarterCatalogue.LoadEmbedded(), Today, 1m), Today.Year);
        Assert.Empty(parsed.FileErrors);
        var bad = parsed.Rows.Where(r => r.Errors.Count > 0).Select(r => $"row {r.RowNumber} {r.Brand} {r.Model}: {string.Join(" ", r.Errors)}").ToList();
        Assert.True(bad.Count == 0, string.Join("; ", bad.Take(5)));
    }

    [Fact] public void Everything_is_loaded_hidden_so_customers_never_see_unreviewed_prices()
    {
        var parsed = ImportParser.Parse(StarterCatalogue.ToSheet(StarterCatalogue.LoadEmbedded(), Today, 1m), Today.Year);
        Assert.True(parsed.Rows.All(r => r.Active == false));
    }

    [Fact] public void Into_an_empty_catalogue_every_row_is_a_new_phone()
    {
        var parsed = ImportParser.Parse(StarterCatalogue.ToSheet(StarterCatalogue.LoadEmbedded(), Today, 1m), Today.Year);
        var (rows, summary) = ImportPlanner.Plan(parsed.Rows, new ExistingCatalogue(new List<string>(), new List<(string, string)>(), new List<ExistingVariant>()));
        Assert.Equal(parsed.Rows.Count, summary.Created);
        Assert.Equal(0, summary.Errors);
    }

    [Fact] public void No_phone_appears_twice()
    {
        var phones = StarterCatalogue.LoadEmbedded();
        var dupes = phones.GroupBy(p => $"{p.Brand}|{p.Model}|{p.RamGb}|{p.StorageGb}".ToLowerInvariant()).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
        Assert.True(dupes.Count == 0, string.Join(", ", dupes));
    }

    [Fact] public void Release_dates_and_launch_prices_are_sensible()
    {
        foreach (var p in StarterCatalogue.LoadEmbedded())
        {
            Assert.True(p.Year is >= 2019 and <= 2026 && p.Month is >= 1 and <= 12, $"{p.Model} release");
            Assert.True(p.LaunchPrice is >= 5_000 and <= 300_000, $"{p.Model} launch price");
        }
    }

    [Fact] public void A_bigger_version_of_the_same_phone_never_has_a_lower_price()
    {
        foreach (var g in StarterCatalogue.LoadEmbedded().GroupBy(p => (p.Brand, p.Model)))
        {
            var ordered = g.OrderBy(p => p.LaunchPrice).ThenBy(p => p.StorageGb).ToList();
            for (var i = 1; i < ordered.Count; i++)
                Assert.True(StarterCatalogue.BuybackValue(ordered[i], Today, 1m) >= StarterCatalogue.BuybackValue(ordered[i - 1], Today, 1m), $"{g.Key.Model}");
        }
    }

    // ---------- the pricing rule ----------
    [Fact] public void Segments_follow_the_launch_price_and_Apple_is_its_own()
    {
        Assert.Equal(StarterSegment.Apple, StarterCatalogue.SegmentOf("apple", 43_900));
        Assert.Equal(StarterSegment.Flagship, StarterCatalogue.SegmentOf("Samsung", 55_000));
        Assert.Equal(StarterSegment.Upper, StarterCatalogue.SegmentOf("Samsung", 54_999));
        Assert.Equal(StarterSegment.Upper, StarterCatalogue.SegmentOf("Vivo", 30_000));
        Assert.Equal(StarterSegment.Mid, StarterCatalogue.SegmentOf("Vivo", 29_999));
        Assert.Equal(StarterSegment.Mid, StarterCatalogue.SegmentOf("Vivo", 15_000));
        Assert.Equal(StarterSegment.Budget, StarterCatalogue.SegmentOf("Vivo", 14_999));
    }

    [Fact] public void Age_counts_whole_and_part_months_and_is_never_negative()
    {
        Assert.Equal(0.0, StarterCatalogue.AgeYears(2026, 12, Today), 0.05);   // 10 days into the month
        Assert.Equal(1.0, StarterCatalogue.AgeYears(2025, 12, Today), 0.05);
        Assert.Equal(5.25, StarterCatalogue.AgeYears(2021, 9, Today), 0.05);
        Assert.Equal(0.0, StarterCatalogue.AgeYears(2027, 6, Today), 0.001);
    }

    [Fact] public void A_phone_is_worth_less_every_year()
    {
        foreach (var seg in Enum.GetValues<StarterSegment>())
        {
            var last = 2.0;
            for (var age = 0.0; age <= 9.0; age += 0.25) { var r = StarterCatalogue.RetentionAt(seg, age); Assert.True(r <= last + 1e-9, $"{seg} at {age}"); Assert.True(r > 0); last = r; }
        }
    }

    [Fact] public void An_older_phone_of_the_same_price_is_worth_less()
    {
        Assert.True(StarterCatalogue.BuybackValue(P("Samsung", 60_000, 2025, 6), Today, 1m) > StarterCatalogue.BuybackValue(P("Samsung", 60_000, 2023, 6), Today, 1m));
    }

    [Fact] public void An_iPhone_holds_its_value_better_than_an_Android_of_the_same_price_and_age()
    {
        Assert.True(StarterCatalogue.BuybackValue(P("Apple", 79_900, 2022, 9), Today, 1m) > StarterCatalogue.BuybackValue(P("Samsung", 79_900, 2022, 9), Today, 1m));
    }

    [Fact] public void The_price_factor_scales_the_result()
    {
        var p = P("Apple", 79_900, 2021, 9);
        var normal = StarterCatalogue.BuybackValue(p, Today, 1m);
        Assert.True(StarterCatalogue.BuybackValue(p, Today, 0.8m) < normal);
        Assert.True(StarterCatalogue.BuybackValue(p, Today, 1.2m) > normal);
    }

    [Fact] public void The_result_is_never_near_the_new_price_and_never_below_1000()
    {
        Assert.True(StarterCatalogue.BuybackValue(P("Apple", 100_000, 2026, 12), Today, 1.5m) <= 95_000);
        Assert.Equal(1_000m, StarterCatalogue.BuybackValue(P("Redmi", 6_000, 2019, 1), Today, 0.5m));
    }

    [Theory]
    [InlineData(1234, 1250)] [InlineData(9_990, 10_000)] [InlineData(9_970, 9_950)]
    [InlineData(10_040, 10_000)] [InlineData(10_050, 10_100)] [InlineData(29_949, 29_900)]
    [InlineData(30_249, 30_000)] [InlineData(30_250, 30_500)] [InlineData(81_760, 82_000)]
    public void Prices_are_rounded_like_a_shop_would_quote_them(int input, int expected) => Assert.Equal((decimal)expected, StarterCatalogue.RoundPrice(input));

    [Fact] public void A_known_example_gives_a_sensible_number()
    {
        // iPhone 13 128GB, launched Sept 2021 at Rs 79,900, five years old: used phones fetch roughly Rs 30,000+, the shop pays about 80 % of that.
        var v = StarterCatalogue.BuybackValue(new StarterPhone("Apple", "iPhone 13", 2021, 9, 4, 128, 79_900), Today, 1m);
        Assert.True(v is > 20_000 and < 30_000, v.ToString());
    }

    [Fact] public void A_damaged_file_reports_problems_instead_of_guessing()
    {
        var problems = new List<string>();
        var phones = StarterCatalogue.Parse(new StringReader("h\nApple,iPhone,2021-13,4,128,79900\nApple,iPhone,2021-09,x,128,79900\nApple,iPhone,2021-09,4\nApple,iPhone 13,2021-09,4,128,79900\n"), problems);
        Assert.Equal(3, problems.Count);
        Assert.Single(phones);
    }
}
