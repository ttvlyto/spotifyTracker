namespace SpotifyTracker.Domain;

public static class Durations
{
    // Listening time: "45s", "12m", "3h 12m". Hours are not rolled into days.
    public static string FormatLong(long ms)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(ms);
        var totalSeconds = ms / 1000;
        if (totalSeconds < 60) return $"{totalSeconds}s";
        var totalMinutes = totalSeconds / 60;
        if (totalMinutes < 60) return $"{totalMinutes}m";
        return $"{totalMinutes / 60}h {totalMinutes % 60}m";
    }

    // Track length as m:ss, e.g. "4:05".
    public static string FormatTrack(int ms)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(ms);
        var totalSeconds = ms / 1000;
        return $"{totalSeconds / 60}:{totalSeconds % 60:D2}";
    }
}
