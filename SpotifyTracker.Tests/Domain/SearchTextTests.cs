using SpotifyTracker.Domain;

namespace SpotifyTracker.Tests.Domain;

public class SearchTextTests
{
    [Theory]
    [InlineData(null, null)]
    [InlineData("", null)]
    [InlineData("   ", null)]
    [InlineData("  strokes ", "strokes")]
    public void Normalize_trims_and_drops_empty(string? raw, string? expected) =>
        Assert.Equal(expected, SearchText.Normalize(raw));

    [Fact]
    public void Normalize_caps_length_at_100() =>
        Assert.Equal(100, SearchText.Normalize(new string('a', 150))!.Length);

    [Theory]
    [InlineData("abc", "%abc%")]
    [InlineData("50%", @"%50\%%")]
    [InlineData("a_b", @"%a\_b%")]
    [InlineData(@"c:\x", @"%c:\\x%")]
    [InlineData("don't", "%don't%")]
    public void ContainsPattern_escapes_wildcards(string text, string pattern) =>
        Assert.Equal(pattern, SearchText.ContainsPattern(text));
}
