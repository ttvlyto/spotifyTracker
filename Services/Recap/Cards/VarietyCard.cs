using SpotifyTracker.Queries;

namespace SpotifyTracker.Services.Recap.Cards;

public sealed record VarietyModel(int Artists, int Tracks, int Albums);

// Artists and tracks come from the summary (primary-artist rule); albums need one more count.
public sealed class VarietyCard(RecapQueries recap) : RecapCard<VarietyModel>
{
    public override string Key => "variety";

    public override async Task<VarietyModel?> LoadModelAsync(RecapContext context, CancellationToken ct) =>
        new VarietyModel(context.Summary.DistinctArtists, context.Summary.DistinctTracks,
            await recap.GetDistinctAlbumsAsync(context.UserId, context.Range.Range, ct));
}
