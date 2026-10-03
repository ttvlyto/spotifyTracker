using SpotifyTracker.Domain;

namespace SpotifyTracker.Models;

// What the play log shows: a time range plus optional search and one-item filters (catalog ids).
public sealed record HistoryFilter(TimeRange Range, string? Search = null, string? ArtistId = null, string? AlbumId = null, string? TrackId = null)
{
    // Every play of one item, regardless of date.
    public static HistoryFilter ForItem(ItemRef item, DateTime nowUtc)
    {
        var allTime = new TimeRange(new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc), nowUtc.AddDays(1));
        return item.Kind switch
        {
            ItemKind.Track => new HistoryFilter(allTime, TrackId: item.Id),
            ItemKind.Artist => new HistoryFilter(allTime, ArtistId: item.Id),
            _ => new HistoryFilter(allTime, AlbumId: item.Id),
        };
    }
}

public sealed record PlayPage(IReadOnlyList<PlayRow> Plays, bool HasOlder, bool HasNewer);
