namespace SpotifyTracker.Domain;

// Half-open UTC interval [StartUtc, EndUtc), usually built from dates in the user's timezone.
// Callers pass "now" in, so nothing here reads the clock.
public sealed record TimeRange
{
    public DateTime StartUtc { get; }
    public DateTime EndUtc { get; }
    public TimeSpan Duration => EndUtc - StartUtc;

    public TimeRange(DateTime startUtc, DateTime endUtc)
    {
        RequireUtc(startUtc, nameof(startUtc));
        RequireUtc(endUtc, nameof(endUtc));
        if (endUtc <= startUtc)
            throw new ArgumentException("endUtc must be after startUtc.", nameof(endUtc));
        StartUtc = startUtc;
        EndUtc = endUtc;
    }

    // From local midnight of fromInclusive to local midnight after toInclusive.
    public static TimeRange LocalDates(DateOnly fromInclusive, DateOnly toInclusive, TimeZoneInfo tz)
    {
        if (toInclusive < fromInclusive)
            throw new ArgumentException("toInclusive must not be before fromInclusive.", nameof(toInclusive));
        return new TimeRange(LocalMidnightToUtc(fromInclusive, tz), LocalMidnightToUtc(toInclusive.AddDays(1), tz));
    }

    public static TimeRange Today(TimeZoneInfo tz, DateTime nowUtc)
    {
        var today = LocalToday(tz, nowUtc);
        return LocalDates(today, today, tz);
    }

    // The last `days` local days, ending at the end of today.
    public static TimeRange LastDays(int days, TimeZoneInfo tz, DateTime nowUtc)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(days, 1);
        var today = LocalToday(tz, nowUtc);
        return LocalDates(today.AddDays(-(days - 1)), today, tz);
    }

    public static TimeRange ThisMonth(TimeZoneInfo tz, DateTime nowUtc)
    {
        var today = LocalToday(tz, nowUtc);
        return Month(today.Year, today.Month, tz);
    }

    public static TimeRange Month(int year, int month, TimeZoneInfo tz)
    {
        var first = new DateOnly(year, month, 1);
        return LocalDates(first, first.AddMonths(1).AddDays(-1), tz);
    }

    public static TimeRange ThisYear(TimeZoneInfo tz, DateTime nowUtc) => Year(LocalToday(tz, nowUtc).Year, tz);

    public static TimeRange Year(int year, TimeZoneInfo tz) =>
        LocalDates(new DateOnly(year, 1, 1), new DateOnly(year, 12, 31), tz);

    private static DateOnly LocalToday(TimeZoneInfo tz, DateTime nowUtc)
    {
        RequireUtc(nowUtc, nameof(nowUtc));
        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(nowUtc, tz));
    }

    // Local midnight as UTC. If midnight doesn't exist (DST gap), use the first valid local minute after it.
    // If it occurs twice (DST overlap), use the first occurrence.
    private static DateTime LocalMidnightToUtc(DateOnly date, TimeZoneInfo tz)
    {
        var local = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        while (tz.IsInvalidTime(local))
            local = local.AddMinutes(1);
        // Ambiguous midnight (DST overlap): ConvertTimeToUtc picks standard time, the later instant.
        // The first occurrence is the one with the larger offset.
        if (tz.IsAmbiguousTime(local))
            return DateTime.SpecifyKind(local - tz.GetAmbiguousTimeOffsets(local).Max(), DateTimeKind.Utc);
        return TimeZoneInfo.ConvertTimeToUtc(local, tz);
    }

    private static void RequireUtc(DateTime value, string paramName)
    {
        if (value.Kind != DateTimeKind.Utc)
            throw new ArgumentException($"{paramName} must have DateTimeKind.Utc.", paramName);
    }
}
