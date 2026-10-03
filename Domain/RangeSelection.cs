using System.Globalization;

namespace SpotifyTracker.Domain;

// The dashboard's time range, parsed from the URL: a preset (?range=7d) or custom local dates
// (?from=2026-09-01&to=2026-09-30, both inclusive). Anything invalid falls back to the last 30 days with a notice.
public sealed record RangeSelection(TimeRange Range, string Key, string Label, string? Notice, DateOnly FromLocal, DateOnly ToLocal)
{
    public DateOnly Today { get; init; }

    public const string DefaultKey = "30d";
    public const string CustomKey = "custom";
    public const string InvalidNotice = "Invalid range, showing last 30 days";
    public const int MaxCustomYears = 20;

    public static readonly IReadOnlyList<(string Key, string Label)> Presets =
    [
        ("today", "Today"),
        ("7d", "Last 7 days"),
        ("30d", "Last 30 days"),
        ("month", "This month"),
        ("lastmonth", "Last month"),
        ("year", "This year"),
        ("all", "All time"),
    ];

    public static RangeSelection Parse(string? range, string? from, string? to, TimeZoneInfo tz, DateTime nowUtc, DateTime? firstPlayUtc)
    {
        if (nowUtc.Kind != DateTimeKind.Utc)
            throw new ArgumentException("nowUtc must have DateTimeKind.Utc.", nameof(nowUtc));
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(nowUtc, tz));

        if (!string.IsNullOrEmpty(range))
            return (Preset(range, today, tz, firstPlayUtc) ?? Invalid(today, tz)) with { Today = today };
        if (!string.IsNullOrEmpty(from) || !string.IsNullOrEmpty(to))
            return (Custom(from, to, today, tz) ?? Invalid(today, tz)) with { Today = today };
        return Preset(DefaultKey, today, tz, firstPlayUtc)! with { Today = today };
    }

    private static RangeSelection? Preset(string key, DateOnly today, TimeZoneInfo tz, DateTime? firstPlayUtc)
    {
        var label = Presets.FirstOrDefault(p => p.Key == key).Label;
        if (label is null) return null;

        (DateOnly From, DateOnly To) dates = key switch
        {
            "today" => (today, today),
            "7d" => (today.AddDays(-6), today),
            "30d" => (today.AddDays(-29), today),
            "month" => (new DateOnly(today.Year, today.Month, 1), new DateOnly(today.Year, today.Month, 1).AddMonths(1).AddDays(-1)),
            "lastmonth" => (new DateOnly(today.Year, today.Month, 1).AddMonths(-1), new DateOnly(today.Year, today.Month, 1).AddDays(-1)),
            "year" => (new DateOnly(today.Year, 1, 1), new DateOnly(today.Year, 12, 31)),
            _ => (FirstPlayDay(firstPlayUtc, today, tz), today), // "all"
        };
        return new RangeSelection(TimeRange.LocalDates(dates.From, dates.To, tz), key, label, null, dates.From, dates.To);
    }

    private static DateOnly FirstPlayDay(DateTime? firstPlayUtc, DateOnly today, TimeZoneInfo tz)
    {
        if (firstPlayUtc is not { } first) return today;
        var day = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(first, DateTimeKind.Utc), tz));
        return day > today ? today : day;
    }

    private static RangeSelection? Custom(string? from, string? to, DateOnly today, TimeZoneInfo tz)
    {
        if (!TryParseDate(from, out var f) || !TryParseDate(to, out var t)) return null;
        if (f > t || t > today || f.AddYears(MaxCustomYears) < t) return null;
        return new RangeSelection(TimeRange.LocalDates(f, t, tz), CustomKey, CustomLabel(f, t), null, f, t);
    }

    private static RangeSelection Invalid(DateOnly today, TimeZoneInfo tz) =>
        Preset(DefaultKey, today, tz, null)! with { Notice = InvalidNotice };

    private static bool TryParseDate(string? value, out DateOnly date) =>
        DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date);

    private static string CustomLabel(DateOnly from, DateOnly to)
    {
        var c = CultureInfo.InvariantCulture;
        if (from == to) return from.ToString("MMM d, yyyy", c);
        return from.Year == to.Year
            ? $"{from.ToString("MMM d", c)} – {to.ToString("MMM d, yyyy", c)}"
            : $"{from.ToString("MMM d, yyyy", c)} – {to.ToString("MMM d, yyyy", c)}";
    }
}
