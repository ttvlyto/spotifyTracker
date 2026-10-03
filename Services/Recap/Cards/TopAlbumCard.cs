using SpotifyTracker.Domain;
using SpotifyTracker.Models;
using SpotifyTracker.Queries;

namespace SpotifyTracker.Services.Recap.Cards;

// Artist = the album's catalog artist, the same as on the album page.
public sealed record TopAlbumModel(TopItem Album, string? ImageUrl, ArtistInfo? Artist);

public sealed class TopAlbumCard(StatsQueries stats, CatalogQueries catalog) : RecapCard<TopAlbumModel>
{
    public override string Key => "top-album";

    public override async Task<TopAlbumModel?> LoadModelAsync(RecapContext context, CancellationToken ct)
    {
        var top = await stats.GetTopAlbumsAsync(context.UserId, context.Range.Range, 1, ct);
        if (top.Count == 0) return null;
        var album = await catalog.GetAlbumAsync(top[0].Id, ct);
        var artist = await catalog.GetAlbumArtistAsync(top[0].Id, ct);
        return new TopAlbumModel(top[0], ArtworkUrl.Safe(album?.ImageUrl), artist);
    }
}
