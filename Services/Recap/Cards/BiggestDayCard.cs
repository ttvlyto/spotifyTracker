using SpotifyTracker.Domain;
using SpotifyTracker.Models;
using SpotifyTracker.Queries;

namespace SpotifyTracker.Services.Recap.Cards;

public sealed record BiggestDayModel(DayTotal Day, TopItem? TopTrack);

public sealed class BiggestDayCard(RecapQueries recap, StatsQueries stats) : RecapCard<BiggestDayModel>
{
    public override string Key => "biggest-day";

    public override async Task<BiggestDayModel?> LoadModelAsync(RecapContext context, CancellationToken ct)
    {
        if (await recap.GetBiggestDayAsync(context.UserId, context.Range.Range, context.TimeZone, ct) is not { } day) return null;
        var top = await stats.GetTopTracksAsync(context.UserId, TimeRange.LocalDates(day.Day, day.Day, context.TimeZone), 1, ct);
        return new BiggestDayModel(day, top.FirstOrDefault());
    }
}
