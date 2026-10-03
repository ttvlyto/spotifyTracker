using SpotifyTracker.Domain;
using SpotifyTracker.Models;

namespace SpotifyTracker.Tests.Domain;

public class PeriodsTests
{
    [Theory]
    [InlineData("week", Granularity.Week)]
    [InlineData("month", Granularity.Month)]
    [InlineData("WEEK", Granularity.Month)]
    [InlineData(null, Granularity.Month)]
    public void Parse_defaults_to_month(string? by, Granularity expected) => Assert.Equal(expected, Periods.Parse(by));

    [Theory]
    [InlineData(2026, 9, 7, 2026, 9, 7)]   // Monday
    [InlineData(2026, 9, 13, 2026, 9, 7)]  // Sunday → previous Monday
    [InlineData(2026, 9, 1, 2026, 8, 31)]  // Tuesday across a month
    public void Weeks_start_on_monday(int y, int m, int d, int ey, int em, int ed) =>
        Assert.Equal(new DateOnly(ey, em, ed), Periods.StartOf(new DateOnly(y, m, d), Granularity.Week));

    [Fact]
    public void Months_start_on_the_first() =>
        Assert.Equal(new DateOnly(2026, 9, 1), Periods.StartOf(new DateOnly(2026, 9, 30), Granularity.Month));

    [Fact]
    public void Labels()
    {
        Assert.Equal("Sep 2026", Periods.Label(new DateOnly(2026, 9, 1), Granularity.Month));
        Assert.Equal("Aug 31", Periods.Label(new DateOnly(2026, 8, 31), Granularity.Week));
    }

    [Fact]
    public void ZeroFill_covers_every_period_in_order()
    {
        var rows = new[] { new PeriodBucket { Start = new DateOnly(2026, 8, 17), Plays = 3 }, new PeriodBucket { Start = new DateOnly(2026, 8, 31), Plays = 99 } };
        var filled = Periods.ZeroFill(rows, new DateOnly(2026, 8, 17), new DateOnly(2026, 9, 7), Granularity.Week);
        Assert.Equal(new[] { 3, 0, 99, 0 }, filled.Select(b => b.Plays));
        Assert.Equal(new DateOnly(2026, 8, 24), filled[1].Start);
    }
}
