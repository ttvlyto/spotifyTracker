using SpotifyTracker.Domain;

namespace SpotifyTracker.Tests.Domain;

public class TimeRangeTests
{
    private static readonly TimeZoneInfo La = TimeZoneInfo.FindSystemTimeZoneById("America/Los_Angeles");

    // 2026-10-03 02:40 UTC is still Oct 2 (19:40) in Los Angeles.
    private static readonly DateTime NowUtc = new(2026, 10, 3, 2, 40, 0, DateTimeKind.Utc);

    private static DateTime Utc(int y, int mo, int d, int h = 0, int mi = 0) =>
        new(y, mo, d, h, mi, 0, DateTimeKind.Utc);

    [Fact]
    public void Normal_local_day_is_24_hours_offset_to_utc()
    {
        var r = TimeRange.LocalDates(new DateOnly(2026, 10, 2), new DateOnly(2026, 10, 2), La);
        Assert.Equal(Utc(2026, 10, 2, 7), r.StartUtc);
        Assert.Equal(Utc(2026, 10, 3, 7), r.EndUtc);
        Assert.Equal(TimeSpan.FromHours(24), r.Duration);
        Assert.Equal(DateTimeKind.Utc, r.StartUtc.Kind);
        Assert.Equal(DateTimeKind.Utc, r.EndUtc.Kind);
    }

    [Fact]
    public void Fall_back_day_is_25_hours()
    {
        var r = TimeRange.LocalDates(new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 1), La);
        Assert.Equal(Utc(2026, 11, 1, 7), r.StartUtc);
        Assert.Equal(Utc(2026, 11, 2, 8), r.EndUtc);
        Assert.Equal(TimeSpan.FromHours(25), r.Duration);
    }

    [Fact]
    public void Spring_forward_day_is_23_hours()
    {
        var r = TimeRange.LocalDates(new DateOnly(2027, 3, 14), new DateOnly(2027, 3, 14), La);
        Assert.Equal(Utc(2027, 3, 14, 8), r.StartUtc);
        Assert.Equal(Utc(2027, 3, 15, 7), r.EndUtc);
        Assert.Equal(TimeSpan.FromHours(23), r.Duration);
    }

    [Fact]
    public void Midnight_inside_a_dst_gap_moves_to_the_first_valid_local_time()
    {
        // Synthetic zone: UTC-5, DST (+1h) starts at 00:00 on the 2nd Sunday of March,
        // so local 2027-03-14 00:00–00:59 doesn't exist and the day starts at 01:00 (UTC-4).
        var rule = TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(
            new DateTime(2000, 1, 1), new DateTime(2099, 12, 31), TimeSpan.FromHours(1),
            TimeZoneInfo.TransitionTime.CreateFloatingDateRule(new DateTime(1, 1, 1, 0, 0, 0), 3, 2, DayOfWeek.Sunday),
            TimeZoneInfo.TransitionTime.CreateFloatingDateRule(new DateTime(1, 1, 1, 1, 0, 0), 11, 1, DayOfWeek.Sunday));
        var tz = TimeZoneInfo.CreateCustomTimeZone("Test/MidnightDst", TimeSpan.FromHours(-5),
            "Midnight DST", "MST", "MDT", [rule]);

        var r = TimeRange.LocalDates(new DateOnly(2027, 3, 14), new DateOnly(2027, 3, 14), tz);

        Assert.Equal(Utc(2027, 3, 14, 5), r.StartUtc);
    }

    [Fact]
    public void Midnight_inside_a_dst_overlap_uses_the_first_occurrence()
    {
        // Synthetic zone: UTC-5, DST (+1h) ends at 01:00 DST on the 1st Sunday of November,
        // so local 2026-11-01 00:00–00:59 happens twice: first at UTC-4, then again at UTC-5.
        var rule = TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(
            new DateTime(2000, 1, 1), new DateTime(2099, 12, 31), TimeSpan.FromHours(1),
            TimeZoneInfo.TransitionTime.CreateFloatingDateRule(new DateTime(1, 1, 1, 2, 0, 0), 3, 2, DayOfWeek.Sunday),
            TimeZoneInfo.TransitionTime.CreateFloatingDateRule(new DateTime(1, 1, 1, 1, 0, 0), 11, 1, DayOfWeek.Sunday));
        var tz = TimeZoneInfo.CreateCustomTimeZone("Test/MidnightOverlap", TimeSpan.FromHours(-5),
            "Midnight overlap", "MST", "MDT", [rule]);
        Assert.True(tz.IsAmbiguousTime(new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Unspecified)));

        var r = TimeRange.LocalDates(new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 1), tz);

        Assert.Equal(Utc(2026, 11, 1, 4), r.StartUtc); // 00:00 at UTC-4, the earlier instant
    }

    [Fact]
    public void Today_uses_the_local_date_not_the_utc_date()
    {
        var r = TimeRange.Today(La, NowUtc);
        Assert.Equal(Utc(2026, 10, 2, 7), r.StartUtc);
        Assert.Equal(Utc(2026, 10, 3, 7), r.EndUtc);
    }

    [Fact]
    public void LastDays_7_covers_exactly_seven_local_days_ending_today()
    {
        var r = TimeRange.LastDays(7, La, NowUtc);
        Assert.Equal(Utc(2026, 9, 26, 7), r.StartUtc);
        Assert.Equal(Utc(2026, 10, 3, 7), r.EndUtc);
    }

    [Fact]
    public void LastDays_requires_at_least_one_day() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => TimeRange.LastDays(0, La, NowUtc));

    [Fact]
    public void ThisMonth_runs_from_local_first_to_local_first_of_next_month()
    {
        var r = TimeRange.ThisMonth(La, NowUtc);
        Assert.Equal(Utc(2026, 10, 1, 7), r.StartUtc);
        Assert.Equal(Utc(2026, 11, 1, 7), r.EndUtc);
    }

    [Fact]
    public void Month_in_winter_uses_standard_time()
    {
        var r = TimeRange.Month(2026, 2, La);
        Assert.Equal(Utc(2026, 2, 1, 8), r.StartUtc);
        Assert.Equal(Utc(2026, 3, 1, 8), r.EndUtc);
    }

    [Theory]
    [InlineData(DateTimeKind.Local)]
    [InlineData(DateTimeKind.Unspecified)]
    public void Non_utc_now_is_rejected(DateTimeKind kind)
    {
        var now = DateTime.SpecifyKind(NowUtc, kind);
        Assert.Throws<ArgumentException>(() => TimeRange.Today(La, now));
    }

    [Fact]
    public void Non_utc_bounds_are_rejected() =>
        Assert.Throws<ArgumentException>(() =>
            new TimeRange(new DateTime(2026, 1, 1), Utc(2026, 1, 2)));

    [Fact]
    public void End_must_be_after_start()
    {
        Assert.Throws<ArgumentException>(() => new TimeRange(Utc(2026, 1, 2), Utc(2026, 1, 1)));
        Assert.Throws<ArgumentException>(() => new TimeRange(Utc(2026, 1, 1), Utc(2026, 1, 1)));
        Assert.Throws<ArgumentException>(() =>
            TimeRange.LocalDates(new DateOnly(2026, 1, 2), new DateOnly(2026, 1, 1), La));
    }

    [Fact]
    public void Year_runs_from_local_new_year_to_the_next()
    {
        var r = TimeRange.Year(2026, La);
        Assert.Equal(Utc(2026, 1, 1, 8), r.StartUtc);
        Assert.Equal(Utc(2027, 1, 1, 8), r.EndUtc);
    }
}
