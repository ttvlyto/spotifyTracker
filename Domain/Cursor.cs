using System.Globalization;

namespace SpotifyTracker.Domain;

// Play-log page edges in the URL: round-trip ("O") UTC instants. Anything else is ignored.
public static class Cursor
{
    public static string Format(DateTime utc) => utc.ToString("O", CultureInfo.InvariantCulture);

    public static DateTime? Parse(string? value) =>
        DateTime.TryParseExact(value, "O", CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var at)
        && at.Kind == DateTimeKind.Utc
            ? at
            : null;
}
