using SpotifyTracker.Domain;
using SpotifyTracker.Models;

namespace SpotifyTracker.Tests.Domain;

public class ChartMathTests
{
    private static List<Bucket> Buckets(params int[] plays) =>
        plays.Select((p, i) => new Bucket { Key = i, Plays = p }).ToList();

    [Fact]
    public void Peak_is_the_largest_bucket_and_ties_go_to_the_earliest() =>
        Assert.Equal(1, ChartMath.PeakIndex(Buckets(0, 15, 15, 4)));

    [Fact]
    public void All_zero_buckets_have_no_peak() => Assert.Null(ChartMath.PeakIndex(Buckets(0, 0, 0)));

    [Theory]
    [InlineData(0, "12am")]
    [InlineData(9, "9am")]
    [InlineData(12, "12pm")]
    [InlineData(21, "9pm")]
    public void Hour_labels_are_12_hour(int hour, string label) => Assert.Equal(label, ChartMath.HourLabel(hour));

    [Theory]
    [InlineData(1, "Mon")]
    [InlineData(7, "Sun")]
    public void Weekday_labels_are_iso(int day, string label) => Assert.Equal(label, ChartMath.WeekdayLabel(day));

    [Theory]
    [InlineData(1, "1 play")]
    [InlineData(14, "14 plays")]
    public void Plays_text_is_pluralized(int n, string text) => Assert.Equal(text, ChartMath.PlaysText(n));

    [Fact]
    public void Fraction_of_a_zero_max_is_zero() => Assert.Equal(0, ChartMath.Fraction(0, 0));
}
