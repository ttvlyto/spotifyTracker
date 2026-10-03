using SpotifyTracker.Domain;

namespace SpotifyTracker.Tests.Domain;

public class RecapHelpersTests
{
    private static readonly TimeZoneInfo La = TimeZoneInfo.FindSystemTimeZoneById("America/Los_Angeles");
    private static readonly DateTime NowUtc = new(2026, 10, 3, 2, 40, 0, DateTimeKind.Utc); // Oct 2 local
    private static readonly DateTime FirstPlayUtc = new(2026, 8, 20, 10, 0, 0, DateTimeKind.Utc); // Aug 20 local
    private static readonly DateTime LongAgoUtc = new(2026, 6, 1, 12, 0, 0, DateTimeKind.Utc);

    private static DateOnly D(int y, int m, int d) => new(y, m, d);
    private static DateTime Utc(int y, int mo, int d, int h) => new(y, mo, d, h, 0, 0, DateTimeKind.Utc);

    private static ComparisonPeriod? Compare(string? range, string? from, string? to, DateTime? first, DateTime? nowUtc = null) =>
        ComparisonPeriod.For(RangeSelection.Parse(range, from, to, La, nowUtc ?? NowUtc, first), first, La);

    // --- DateSpan ---

    [Fact]
    public void Date_spans_drop_the_year_within_one_year_and_keep_it_across_years()
    {
        Assert.Equal("Sep 1 – Sep 10", DateSpan.Label(D(2026, 9, 1), D(2026, 9, 10)));
        Assert.Equal("Sep 4", DateSpan.Label(D(2026, 9, 4), D(2026, 9, 4)));
        Assert.Equal("Dec 29, 2026 – Jan 1, 2027", DateSpan.Label(D(2026, 12, 29), D(2027, 1, 1)));
    }

    // --- Streaks ---

    [Fact]
    public void No_days_means_no_streak() => Assert.Null(Streaks.Longest([]));

    [Fact]
    public void A_single_day_is_a_one_day_streak() =>
        Assert.Equal(new Streak(1, D(2026, 9, 4), D(2026, 9, 4)), Streaks.Longest([D(2026, 9, 4)]));

    [Fact]
    public void A_gap_day_breaks_the_run()
    {
        var days = new[] { D(2026, 9, 1), D(2026, 9, 2), D(2026, 9, 3), D(2026, 9, 5), D(2026, 9, 6) };
        Assert.Equal(new Streak(3, D(2026, 9, 1), D(2026, 9, 3)), Streaks.Longest(days));
    }

    [Fact]
    public void Equal_runs_go_to_the_latest()
    {
        var days = new[] { D(2026, 9, 1), D(2026, 9, 2), D(2026, 9, 10), D(2026, 9, 11) };
        Assert.Equal(new Streak(2, D(2026, 9, 10), D(2026, 9, 11)), Streaks.Longest(days));
    }

    [Fact]
    public void Runs_cross_month_ends()
    {
        var days = new[] { D(2026, 8, 30), D(2026, 8, 31), D(2026, 9, 1) };
        Assert.Equal(new Streak(3, D(2026, 8, 30), D(2026, 9, 1)), Streaks.Longest(days));
    }

    // --- ClockLabel ---

    [Theory]
    [InlineData(4, "Night owl")]
    [InlineData(5, "Early bird")]
    [InlineData(11, "Early bird")]
    [InlineData(12, "Afternoon listener")]
    [InlineData(16, "Afternoon listener")]
    [InlineData(17, "Evening listener")]
    [InlineData(20, "Evening listener")]
    [InlineData(21, "Night owl")]
    [InlineData(23, "Night owl")]
    [InlineData(0, "Night owl")]
    public void Clock_labels_follow_the_peak_hour(int hour, string label) => Assert.Equal(label, ClockLabel.For(hour));

    [Theory]
    [InlineData(1, "Mondays")]
    [InlineData(5, "Fridays")]
    [InlineData(7, "Sundays")]
    public void Weekdays_are_plural_full_names(int isoDay, string name) => Assert.Equal(name, ClockLabel.WeekdayPlural(isoDay));

    // --- ComparisonPeriod ---

    [Fact]
    public void Thirty_days_compare_with_the_thirty_days_before()
    {
        var c = Compare("30d", null, null, LongAgoUtc)!;
        Assert.Equal((D(2026, 8, 4), D(2026, 9, 2)), (c.FromLocal, c.ToLocal));
        Assert.Equal(Utc(2026, 8, 4, 7), c.Range.StartUtc);
        Assert.Equal(Utc(2026, 9, 3, 7), c.Range.EndUtc);
        Assert.Equal("Aug 4 – Sep 2", c.Label);
    }

    [Fact]
    public void This_month_compares_only_elapsed_days()
    {
        var c = Compare("month", null, null, LongAgoUtc)!; // Oct 1–2 elapsed
        Assert.Equal((D(2026, 9, 29), D(2026, 9, 30)), (c.FromLocal, c.ToLocal));
    }

    [Fact]
    public void A_custom_range_compares_with_the_same_number_of_days_before()
    {
        var c = Compare(null, "2026-09-11", "2026-09-20", FirstPlayUtc)!;
        Assert.Equal((D(2026, 9, 1), D(2026, 9, 10)), (c.FromLocal, c.ToLocal));
        Assert.Equal("Sep 1 – Sep 10", c.Label);
    }

    [Fact]
    public void Comparison_is_null_when_the_first_play_is_inside_it() =>
        Assert.Null(Compare("30d", null, null, FirstPlayUtc)); // Aug 4 – Sep 2 starts before Aug 20

    [Fact]
    public void A_first_play_on_the_comparison_start_day_still_compares() =>
        Assert.NotNull(Compare(null, "2026-09-11", "2026-09-20", Utc(2026, 9, 1, 10))); // Sep 1 03:00 local

    [Fact]
    public void All_time_and_no_plays_have_no_comparison()
    {
        Assert.Null(Compare("all", null, null, FirstPlayUtc));
        Assert.Null(Compare("30d", null, null, null));
    }

    [Fact]
    public void Comparison_ranges_are_dst_safe()
    {
        // Nov 2–11 (PST) compares with Oct 23 – Nov 1, which starts in PDT and ends at Nov 2 00:00 PST.
        var c = Compare(null, "2026-11-02", "2026-11-11", LongAgoUtc, Utc(2026, 11, 20, 20))!;
        Assert.Equal((D(2026, 10, 23), D(2026, 11, 1)), (c.FromLocal, c.ToLocal));
        Assert.Equal(Utc(2026, 10, 23, 7), c.Range.StartUtc);
        Assert.Equal(Utc(2026, 11, 2, 8), c.Range.EndUtc);
    }

    // --- RecapText ---

    [Theory]
    [InlineData(1, "artist", "1 artist")]
    [InlineData(2, "song", "2 songs")]
    [InlineData(0, "album", "0 albums")]
    [InlineData(1180, "play", "1,180 plays")]
    public void Counts_are_pluralized_with_separators(int n, string noun, string text) => Assert.Equal(text, RecapText.Count(n, noun));

    [Fact]
    public void Days_of_music_appear_from_24_hours()
    {
        Assert.Null(RecapText.DaysOfMusic(86_399_999));
        Assert.Equal("That's about 1.0 days of music.", RecapText.DaysOfMusic(86_400_000));
        Assert.Equal("That's about 1.1 days of music.", RecapText.DaysOfMusic(95_040_000));
    }
}
