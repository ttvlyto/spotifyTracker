using System.Globalization;

namespace SpotifyTracker.Domain;

public static class DateSpan
{
    // "Sep 4", "Sep 1 – Sep 10", or with years when the span crosses one: "Dec 29, 2026 – Jan 1, 2027".
    public static string Label(DateOnly from, DateOnly to)
    {
        var format = from.Year == to.Year ? "MMM d" : "MMM d, yyyy";
        string F(DateOnly d) => d.ToString(format, CultureInfo.InvariantCulture);
        return from == to ? F(from) : $"{F(from)} – {F(to)}";
    }
}
