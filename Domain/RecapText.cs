using System.Globalization;

namespace SpotifyTracker.Domain;

public static class RecapText
{
    // "1 artist", "2 songs", "1,180 plays".
    public static string Count(int n, string noun) =>
        n.ToString("N0", CultureInfo.InvariantCulture) + " " + noun + (n == 1 ? "" : "s");

    // Shown on the total-time card once listening reaches a full day.
    public static string? DaysOfMusic(long ms) =>
        ms < 86_400_000 ? null
        : $"That's about {(ms / 86_400_000.0).ToString("0.0", CultureInfo.InvariantCulture)} days of music.";
}
