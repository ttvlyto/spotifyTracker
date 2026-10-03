using SpotifyTracker.Domain;
using SpotifyTracker.Models;
using SpotifyTracker.Queries;

namespace SpotifyTracker.Services.Recap.Cards;

public sealed record TopArtistModel(TopItem Artist, string? ImageUrl, int TotalPlays, IReadOnlyList<TopItem> RunnersUp)
{
    public int SharePercent => (int)Math.Round(Artist.Plays * 100.0 / TotalPlays, MidpointRounding.AwayFromZero);
}

public sealed class TopArtistCard(StatsQueries stats, CatalogQueries catalog) : RecapCard<TopArtistModel>
{
    public override string Key => "top-artist";

    public override async Task<TopArtistModel?> LoadModelAsync(RecapContext context, CancellationToken ct)
    {
        var top = await stats.GetTopArtistsAsync(context.UserId, context.Range.Range, 3, ct);
        if (top.Count == 0) return null;
        var info = await catalog.GetArtistAsync(top[0].Id, ct);
        return new TopArtistModel(top[0], ArtworkUrl.Safe(info?.ImageUrl), context.Summary.Plays, top.Skip(1).ToList());
    }
}
