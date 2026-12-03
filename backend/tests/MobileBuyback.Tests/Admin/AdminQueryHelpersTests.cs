using MobileBuyback.Api.Admin;
using Xunit;

namespace MobileBuyback.Tests.Admin;

public class SearchTermTests
{
    [Fact] public void Empty_input_is_empty() { Assert.True(SearchTerm.Parse(null).IsEmpty); Assert.True(SearchTerm.Parse("   ").IsEmpty); }
    [Fact] public void Reference_text_is_upper_cased() => Assert.Equal("MB-2026-7KQ4XD", SearchTerm.Parse(" mb-2026-7kq4xd ").ReferenceText);
    [Fact] public void Mobile_search_keeps_digits_only()
    {
        var t = SearchTerm.Parse("+91 98765-43210");
        Assert.Equal("919876543210", t.Digits);
    }
    [Fact] public void Plain_text_has_no_digits() => Assert.Equal("", SearchTerm.Parse("agra").Digits);
}

public class PagingTests
{
    [Fact] public void Defaults_are_page_one_size_twenty() { var p = PageRequest.Normalize(null, null); Assert.Equal(1, p.Page); Assert.Equal(20, p.PageSize); Assert.Equal(0, p.Skip); }
    [Fact] public void Page_size_is_clamped_to_fifty() => Assert.Equal(50, PageRequest.Normalize(1, 5000).PageSize);
    [Fact] public void Bad_values_are_corrected() { var p = PageRequest.Normalize(-3, 0); Assert.Equal(1, p.Page); Assert.Equal(1, p.PageSize); }
    [Fact] public void Skip_is_calculated_from_page() => Assert.Equal(40, PageRequest.Normalize(3, 20).Skip);
    [Fact] public void Total_pages_round_up()
    {
        Assert.Equal(3, new PagedResult<int>(new int[0], 1, 20, 41).TotalPages);
        Assert.Equal(0, new PagedResult<int>(new int[0], 1, 20, 0).TotalPages);
    }
}
