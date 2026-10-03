using SpotifyTracker.Domain;

namespace SpotifyTracker.Tests.Domain;

public class DurationsTests
{
    [Theory]
    [InlineData(0L, "0s")]
    [InlineData(999L, "0s")]
    [InlineData(45_000L, "45s")]
    [InlineData(59_999L, "59s")]
    [InlineData(60_000L, "1m")]
    [InlineData(3_599_999L, "59m")]
    [InlineData(3_600_000L, "1h 0m")]
    [InlineData(11_520_000L, "3h 12m")]
    [InlineData(93_784_000L, "26h 3m")] // hours don't roll into days
    public void FormatLong(long ms, string expected) =>
        Assert.Equal(expected, Durations.FormatLong(ms));

    [Theory]
    [InlineData(0, "0:00")]
    [InlineData(59_999, "0:59")]
    [InlineData(245_000, "4:05")]
    [InlineData(3_725_000, "62:05")]
    public void FormatTrack(int ms, string expected) =>
        Assert.Equal(expected, Durations.FormatTrack(ms));

    [Fact]
    public void Negative_durations_are_rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Durations.FormatLong(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Durations.FormatTrack(-1));
    }
}
