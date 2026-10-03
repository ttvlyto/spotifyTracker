namespace SpotifyTracker.Domain;

// The period a recap compares against: the same number of elapsed days immediately before the range.
public sealed record ComparisonPeriod(DateOnly FromLocal, DateOnly ToLocal, TimeRange Range)
{
    public string Label => DateSpan.Label(FromLocal, ToLocal);

    // Null when there's no fair comparison: all time, no plays yet, or a first play after the comparison starts
    // (the earlier period would be partly empty).
    public static ComparisonPeriod? For(RangeSelection range, DateTime? firstPlayUtc, TimeZoneInfo tz)
    {
        if (range.Key == "all" || firstPlayUtc is not { } first) return null;
        var elapsedTo = range.ToLocal < range.Today ? range.ToLocal : range.Today;
        if (elapsedTo < range.FromLocal) return null;

        var days = elapsedTo.DayNumber - range.FromLocal.DayNumber + 1;
        var from = range.FromLocal.AddDays(-days);
        var to = range.FromLocal.AddDays(-1);
        var firstDay = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(first, DateTimeKind.Utc), tz));
        if (firstDay > from) return null;
        return new ComparisonPeriod(from, to, TimeRange.LocalDates(from, to, tz));
    }
}
