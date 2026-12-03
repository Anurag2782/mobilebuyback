using MobileBuyback.Api.Requests;
using Xunit;

namespace MobileBuyback.Tests.Requests;

public class SecureTokensTests
{
    [Fact]
    public void Reference_has_expected_shape_and_avoids_confusing_characters()
    {
        var r = SecureTokens.NewReference(new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc));
        Assert.True(r.StartsWith("MB-2026-"));
        Assert.Equal(14, r.Length);
        var suffix = r[8..];
        Assert.False(suffix.Any(c => "01OIL".Contains(c)));
    }

    [Fact]
    public void References_are_not_repeated_in_a_thousand_draws()
    {
        var now = DateTime.UtcNow;
        var set = Enumerable.Range(0, 1000).Select(_ => SecureTokens.NewReference(now)).ToHashSet();
        Assert.Equal(1000, set.Count);
    }

    [Fact]
    public void Status_token_is_long_unique_and_url_safe()
    {
        var a = SecureTokens.NewStatusToken();
        var b = SecureTokens.NewStatusToken();
        Assert.True(a != b);
        Assert.Equal(32, a.Length);
        Assert.False(a.Any(c => c is '+' or '/' or '='));
    }

    [Fact]
    public void Hash_is_64_hex_chars_and_matches_only_the_right_token()
    {
        var token = SecureTokens.NewStatusToken();
        var hash = SecureTokens.Hash(token);
        Assert.Equal(64, hash.Length);
        Assert.True(SecureTokens.HashMatches(token, hash));
        Assert.False(SecureTokens.HashMatches(token + "x", hash));
        Assert.False(hash.Contains(token));
    }
}
