using MobileBuyback.Api.Requests;
using Xunit;

namespace MobileBuyback.Tests.Requests;

public class MobileNumberTests
{
    [Fact] public void Plain_ten_digits_are_accepted() { Assert.True(MobileNumber.TryNormalize("9876543210", out var n)); Assert.Equal("9876543210", n); }
    [Fact] public void Plus_91_prefix_and_spaces_are_normalised() { Assert.True(MobileNumber.TryNormalize("+91 98765-43210", out var n)); Assert.Equal("9876543210", n); }
    [Fact] public void Leading_zero_is_removed() { Assert.True(MobileNumber.TryNormalize("09876543210", out var n)); Assert.Equal("9876543210", n); }
    [Fact] public void Numbers_starting_below_six_are_rejected() => Assert.False(MobileNumber.TryNormalize("5876543210", out _));
    [Fact] public void Too_short_is_rejected() => Assert.False(MobileNumber.TryNormalize("98765", out _));
    [Fact] public void Letters_only_is_rejected() => Assert.False(MobileNumber.TryNormalize("abcdefghij", out _));
    [Fact] public void Empty_is_rejected() => Assert.False(MobileNumber.TryNormalize("  ", out _));
}
