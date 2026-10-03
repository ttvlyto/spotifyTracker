using SpotifyTracker.Domain;

namespace SpotifyTracker.Tests.Domain;

public class RangeSelectionTests
{
    private static readonly TimeZoneInfo La = TimeZoneInfo.FindSystemTimeZoneById("America/Los_Angeles");

    // 2026-10-03 02:40 UTC is 2026-10-02 19:40 in Los Angeles: "today" is Oct 2.
    private static readonly DateTime NowUtc = new(2026, 10, 3, 2, 40, 0, DateTimeKind.Utc);
    private static readonly DateTime FirstPlayUtc = new(2026, 8, 20, 10, 0, 0, DateTimeKind.Utc);

    private static RangeSelection Parse(string? range = null, string? from = null, string? to = null, DateTime? first = null) =>
        RangeSelection.Parse(range, from, to, La, NowUtc, first);

    private static DateTime Utc(int y, int mo, int d, int h = 0) => new(y, mo, d, h, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void No_query_means_the_last_30_days()
    {
        var s = Parse();
        Assert.Equal("30d", s.Key);
        Assert.Equal("Last 30 days", s.Label);
        Assert.Null(s.Notice);
        Assert.Equal(new DateOnly(2026, 9, 3), s.FromLocal);
        Assert.Equal(new DateOnly(2026, 10, 2), s.ToLocal);
        Assert.Equal(Utc(2026, 9, 3, 7), s.Range.StartUtc);
        Assert.Equal(Utc(2026, 10, 3, 7), s.Range.EndUtc);
    }

    [Fact]
    public void Every_selection_carries_the_local_today()
    {
        Assert.Equal(new DateOnly(2026, 10, 2), Parse("month").Today);
        Assert.Equal(new DateOnly(2026, 10, 2), Parse("bogus").Today);
        Assert.Equal(new DateOnly(2026, 10, 2), Parse(from: "2026-09-01", to: "2026-09-30").Today);
    }

    [Fact]
    public void Today_is_the_local_day()
    {
        var s = Parse("today");
        Assert.Equal("Today", s.Label);
        Assert.Equal(Utc(2026, 10, 2, 7), s.Range.StartUtc);
        Assert.Equal(Utc(2026, 10, 3, 7), s.Range.EndUtc);
    }

    [Fact]
    public void Last_7_days_includes_today()
    {
        var s = Parse("7d");
        Assert.Equal(new DateOnly(2026, 9, 26), s.FromLocal);
        Assert.Equal(new DateOnly(2026, 10, 2), s.ToLocal);
    }

    [Fact]
    public void This_month_is_the_whole_calendar_month()
    {
        var s = Parse("month");
        Assert.Equal(new DateOnly(2026, 10, 1), s.FromLocal);
        Assert.Equal(new DateOnly(2026, 10, 31), s.ToLocal);
        Assert.Equal(Utc(2026, 11, 1, 7), s.Range.EndUtc);
    }

    [Fact]
    public void This_month_across_the_fall_back_change()
    {
        var s = RangeSelection.Parse("month", null, null, La, Utc(2026, 11, 15, 20), null);
        Assert.Equal(Utc(2026, 11, 1, 7), s.Range.StartUtc);
        Assert.Equal(Utc(2026, 12, 1, 8), s.Range.EndUtc);
    }

    [Fact]
    public void This_year_is_the_whole_calendar_year()
    {
        var s = Parse("year");
        Assert.Equal("This year", s.Label);
        Assert.Equal(Utc(2026, 1, 1, 8), s.Range.StartUtc);
        Assert.Equal(Utc(2027, 1, 1, 8), s.Range.EndUtc);
    }

    [Fact]
    public void All_time_starts_at_the_local_day_of_the_first_play()
    {
        var s = Parse("all", first: FirstPlayUtc);
        Assert.Equal("All time", s.Label);
        Assert.Equal(new DateOnly(2026, 8, 20), s.FromLocal);
        Assert.Equal(new DateOnly(2026, 10, 2), s.ToLocal);
    }

    [Fact]
    public void All_time_without_plays_is_just_today()
    {
        var s = Parse("all");
        Assert.Equal(new DateOnly(2026, 10, 2), s.FromLocal);
        Assert.Equal(new DateOnly(2026, 10, 2), s.ToLocal);
    }

    [Fact]
    public void All_time_with_a_first_play_in_the_future_is_just_today()
    {
        var s = Parse("all", first: Utc(2027, 1, 1));
        Assert.Equal(new DateOnly(2026, 10, 2), s.FromLocal);
    }

    [Fact]
    public void Custom_range_is_inclusive_local_dates()
    {
        var s = Parse(from: "2026-09-01", to: "2026-09-30");
        Assert.Equal("custom", s.Key);
        Assert.Equal("Sep 1 – Sep 30, 2026", s.Label);
        Assert.Null(s.Notice);
        Assert.Equal(Utc(2026, 9, 1, 7), s.Range.StartUtc);
        Assert.Equal(Utc(2026, 10, 1, 7), s.Range.EndUtc);
    }

    [Fact]
    public void Custom_single_day_label() =>
        Assert.Equal("Sep 5, 2026", Parse(from: "2026-09-05", to: "2026-09-05").Label);

    [Fact]
    public void Custom_range_across_years_label() =>
        Assert.Equal("Dec 30, 2025 – Jan 2, 2026", Parse(from: "2025-12-30", to: "2026-01-02").Label);

    [Theory]
    [InlineData("2026-09-30", "2026-09-01")] // reversed
    [InlineData("2026-09-01", "2026-10-03")] // ends after today
    [InlineData("2026-13-01", "2026-09-30")] // not a date
    [InlineData("2026-09-01", null)]         // half a range
    [InlineData(null, "2026-09-30")]
    [InlineData("2000-01-01", "2026-09-30")] // longer than 20 years
    public void Invalid_custom_ranges_fall_back_to_30_days_with_a_notice(string? from, string? to)
    {
        var s = Parse(from: from, to: to);
        Assert.Equal("30d", s.Key);
        Assert.Equal(RangeSelection.InvalidNotice, s.Notice);
        Assert.Equal(new DateOnly(2026, 9, 3), s.FromLocal);
    }

    [Fact]
    public void Unknown_preset_falls_back_with_a_notice()
    {
        var s = Parse("fortnight");
        Assert.Equal("30d", s.Key);
        Assert.Equal("Invalid range, showing last 30 days", s.Notice);
    }

    [Fact]
    public void A_preset_wins_over_custom_dates()
    {
        var s = Parse("7d", "2026-09-01", "2026-09-30");
        Assert.Equal("7d", s.Key);
        Assert.Null(s.Notice);
    }

    [Fact]
    public void Non_utc_now_is_rejected() =>
        Assert.Throws<ArgumentException>(() =>
            RangeSelection.Parse(null, null, null, La, DateTime.SpecifyKind(NowUtc, DateTimeKind.Unspecified), null));

    [Fact]
    public void Last_month_is_the_previous_full_calendar_month()
    {
        var s = Parse("lastmonth");
        Assert.Equal(("lastmonth", "Last month"), (s.Key, s.Label));
        Assert.Equal((new DateOnly(2026, 9, 1), new DateOnly(2026, 9, 30)), (s.FromLocal, s.ToLocal));
        Assert.Equal(Utc(2026, 9, 1, 7), s.Range.StartUtc);
        Assert.Equal(Utc(2026, 10, 1, 7), s.Range.EndUtc);
    }

    [Fact]
    public void Last_month_in_january_is_december_of_the_previous_year()
    {
        var s = RangeSelection.Parse("lastmonth", null, null, La, new DateTime(2027, 1, 15, 20, 0, 0, DateTimeKind.Utc), null);
        Assert.Equal((new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31)), (s.FromLocal, s.ToLocal));
    }

    [Fact]
    public void Last_month_is_listed_after_this_month() =>
        Assert.Equal(new[] { "today", "7d", "30d", "month", "lastmonth", "year", "all" }, RangeSelection.Presets.Select(p => p.Key));
}
