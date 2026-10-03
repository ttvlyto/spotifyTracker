using SpotifyTracker.Domain;
using SpotifyTracker.Models;
using SpotifyTracker.Queries;

namespace SpotifyTracker.Services;

// The header of a detail page: catalog data shared by everyone.
public sealed record ItemHeader(ItemRef Item, string Name, string? ImageUrl,
    string? ArtistId, string? Artist, string? AlbumId, string? Album, string? Extra);

// Everything one detail page shows for one user.
public sealed record ItemDetailModel(ItemHeader Header, ItemStats Stats, IReadOnlyList<PeriodBucket> OverTime,
    IReadOnlyList<TopItem> TopTracks, IReadOnlyList<PlayRow> RecentPlays);

public sealed class ItemDetailData(CatalogQueries catalog, ItemQueries items, HistoryQueries history)
{
    public const int TopTracksLimit = 10;
    public const int RecentPlaysLimit = 20;

    // Null when the id isn't in the catalog.
    public async Task<ItemDetailModel?> LoadAsync(Guid userId, ItemRef item, Granularity by, TimeZoneInfo tz, DateTime nowUtc,
        CancellationToken ct = default)
    {
        var header = await HeaderAsync(item, ct);
        if (header is null) return null;

        var stats = await items.GetStatsAsync(userId, item, ct);
        if (stats.Plays == 0)
            return new ItemDetailModel(header, stats, [], [], []);

        var overTime = await items.GetOverTimeAsync(userId, item, by, tz, nowUtc, ct);
        IReadOnlyList<TopItem> topTracks = item.Kind == ItemKind.Track
            ? []
            : await items.GetTopTracksForAsync(userId, item, TopTracksLimit, ct);
        var recent = await history.GetPlaysAsync(userId, HistoryFilter.ForItem(item, nowUtc), null, null, RecentPlaysLimit, ct);
        return new ItemDetailModel(header, stats, overTime, topTracks, recent.Plays);
    }

    private async Task<ItemHeader?> HeaderAsync(ItemRef item, CancellationToken ct)
    {
        switch (item.Kind)
        {
            case ItemKind.Track:
                var track = await catalog.GetTrackAsync(item.Id, ct);
                return track is null ? null
                    : new ItemHeader(item, track.Name, track.ImageUrl, track.ArtistId, track.Artist, track.AlbumId, track.Album, null);
            case ItemKind.Artist:
                var artist = await catalog.GetArtistAsync(item.Id, ct);
                return artist is null ? null : new ItemHeader(item, artist.Name, artist.ImageUrl, null, null, null, null, null);
            default:
                var album = await catalog.GetAlbumAsync(item.Id, ct);
                if (album is null) return null;
                var albumArtist = await catalog.GetAlbumArtistAsync(item.Id, ct);
                var extra = string.Join(" · ", new[] { album.AlbumType, album.ReleaseDate }.Where(s => !string.IsNullOrEmpty(s)));
                return new ItemHeader(item, album.Name, album.ImageUrl, albumArtist?.Id, albumArtist?.Name, null, null,
                    extra.Length == 0 ? null : extra);
        }
    }
}
