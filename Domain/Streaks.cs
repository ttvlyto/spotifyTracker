namespace SpotifyTracker.Domain;

public sealed record Streak(int Days, DateOnly From, DateOnly To);

public static class Streaks
{
    // The longest run of consecutive days. Input must be ascending and distinct. Ties go to the latest run.
    public static Streak? Longest(IReadOnlyList<DateOnly> days)
    {
        Streak? best = null;
        var i = 0;
        while (i < days.Count)
        {
            var j = i;
            while (j + 1 < days.Count && days[j + 1] == days[j].AddDays(1)) j++;
            var run = new Streak(j - i + 1, days[i], days[j]);
            if (best is null || run.Days >= best.Days) best = run;
            i = j + 1;
        }
        return best;
    }
}
