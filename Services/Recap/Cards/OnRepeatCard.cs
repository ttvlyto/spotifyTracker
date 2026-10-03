using SpotifyTracker.Models;
using SpotifyTracker.Queries;

namespace SpotifyTracker.Services.Recap.Cards;

public sealed record OnRepeatModel(TrackDay Repeat);

// Hidden when no track was played at least 3 times on one day.
public sealed class OnRepeatCard(RecapQueries recap) : RecapCard<OnRepeatModel>
{
    public const int MinPlays = 3;

    public override string Key => "on-repeat";

    public override async Task<OnRepeatModel?> LoadModelAsync(RecapContext context, CancellationToken ct) =>
        await recap.GetOnRepeatAsync(context.UserId, context.Range.Range, context.TimeZone, ct) is { } repeat && repeat.Track.Plays >= MinPlays
            ? new OnRepeatModel(repeat)
            : null;
}
