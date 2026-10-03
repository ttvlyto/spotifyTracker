using SpotifyTracker.Models;
using SpotifyTracker.Queries;

namespace SpotifyTracker.Services.Recap.Cards;

public sealed record TopSongsModel(IReadOnlyList<TopItem> Tracks);

public sealed class TopSongsCard(StatsQueries stats) : RecapCard<TopSongsModel>
{
    public const int Count = 5;

    public override string Key => "top-songs";

    public override async Task<TopSongsModel?> LoadModelAsync(RecapContext context, CancellationToken ct)
    {
        var tracks = await stats.GetTopTracksAsync(context.UserId, context.Range.Range, Count, ct);
        return tracks.Count == 0 ? null : new TopSongsModel(tracks);
    }
}
