namespace SpotifyTracker.Domain;

public static class ClockLabel
{
    private static readonly string[] Weekdays = ["Mondays", "Tuesdays", "Wednesdays", "Thursdays", "Fridays", "Saturdays", "Sundays"];

    // The recap's listening-clock label for the peak local hour (0–23).
    public static string For(int hour) => hour switch
    {
        >= 5 and <= 11 => "Early bird",
        >= 12 and <= 16 => "Afternoon listener",
        >= 17 and <= 20 => "Evening listener",
        _ => "Night owl",
    };

    // ISO weekday: 1 = Mon … 7 = Sun.
    public static string WeekdayPlural(int isoDay) => Weekdays[isoDay - 1];
}
