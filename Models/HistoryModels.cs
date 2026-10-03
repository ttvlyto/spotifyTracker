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

// One item's all-time totals for one user. First/Last are null when the user never played it.
public sealed record ItemStats
{
    public int Plays { get; init; }
    public long ListeningMs { get; init; }
    public DateTime? FirstPlayedUtc { get; init; }
    public DateTime? LastPlayedUtc { get; init; }
}

// One over-time chart column: a local month or ISO week (Monday) and its plays.
public sealed record PeriodBucket
{
    public DateOnly Start { get; init; }
    public int Plays { get; init; }
    public long ListeningMs { get; init; }
}
