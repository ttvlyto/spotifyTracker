using SpotifyTracker.Domain;
using SpotifyTracker.Queries;

namespace SpotifyTracker.Services.Recap.Cards;

public sealed record StreakModel(Streak Streak);

// Hidden when the longest run is under 2 days.
public sealed class StreakCard(RecapQueries recap) : RecapCard<StreakModel>
{
    public const int MinDays = 2;

    public override string Key => "streak";

    public override async Task<StreakModel?> LoadModelAsync(RecapContext context, CancellationToken ct)
    {
        var days = await recap.GetPlayDaysAsync(context.UserId, context.Range.Range, context.TimeZone, ct);
        return Streaks.Longest(days) is { } streak && streak.Days >= MinDays ? new StreakModel(streak) : null;
    }
}
