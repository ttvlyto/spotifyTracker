using System.Globalization;
using SpotifyTracker.Models;

namespace SpotifyTracker.Domain;

// Small pure helpers shared by the dashboard charts and lists.
public static class ChartMath
{
    private static readonly string[] Weekdays = ["Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun"];

    // Index of the bucket with the most plays; ties go to the earliest. Null when every bucket is zero.
    public static int? PeakIndex(IReadOnlyList<Bucket> buckets)
    {
        int? best = null;
        for (var i = 0; i < buckets.Count; i++)
            if (buckets[i].Plays > 0 && (best is null || buckets[i].Plays > buckets[best.Value].Plays))
                best = i;
        return best;
    }

    public static string HourLabel(int hour) => hour switch
    {
        0 => "12am",
        12 => "12pm",
        < 12 => hour.ToString(CultureInfo.InvariantCulture) + "am",
        _ => (hour - 12).ToString(CultureInfo.InvariantCulture) + "pm",
    };

    // ISO weekday: 1 = Mon … 7 = Sun.
    public static string WeekdayLabel(int isoDay) => Weekdays[isoDay - 1];

    public static double Fraction(int value, int max) => max <= 0 ? 0 : (double)value / max;

    public static string PlaysLabel(int plays) => plays == 1 ? "play" : "plays";

    public static string PlaysText(int plays) =>
        plays == 1 ? "1 play" : plays.ToString(CultureInfo.InvariantCulture) + " plays";
}
