using System.Globalization;
using SpotifyTracker.Models;

namespace SpotifyTracker.Domain;

public enum Granularity { Month, Week }

// Month and week periods for the over-time charts. Weeks start on Monday (ISO, like Postgres date_trunc('week')).
public static class Periods
{
    public static Granularity Parse(string? by) => by == "week" ? Granularity.Week : Granularity.Month;

    public static string Key(Granularity by) => by == Granularity.Week ? "week" : "month";

    public static DateOnly StartOf(DateOnly day, Granularity by) => by == Granularity.Month
        ? new DateOnly(day.Year, day.Month, 1)
        : day.AddDays(-(((int)day.DayOfWeek + 6) % 7));

    public static DateOnly Next(DateOnly start, Granularity by) =>
        by == Granularity.Month ? start.AddMonths(1) : start.AddDays(7);

    public static string Label(DateOnly start, Granularity by) =>
        start.ToString(by == Granularity.Month ? "MMM yyyy" : "MMM d", CultureInfo.InvariantCulture);

    public static IReadOnlyList<PeriodBucket> ZeroFill(IEnumerable<PeriodBucket> rows, DateOnly firstStart, DateOnly lastStart, Granularity by)
    {
        var byStart = rows.ToDictionary(r => r.Start);
        var filled = new List<PeriodBucket>();
        for (var start = firstStart; start <= lastStart; start = Next(start, by))
            filled.Add(byStart.GetValueOrDefault(start) ?? new PeriodBucket { Start = start });
        return filled;
    }
}
