using SpotifyTracker.Domain;
using SpotifyTracker.Models;
using SpotifyTracker.Queries;

namespace SpotifyTracker.Services;

// Everything the dashboard shows for one user and one range.
public sealed record DashboardModel
{
    public required RangeSelection Range { get; init; }
    public required StatsSummary Summary { get; init; }
    public required IReadOnlyList<TopItem> TopTracks { get; init; }
    public required IReadOnlyList<TopItem> TopArtists { get; init; }
    public required IReadOnlyList<TopItem> TopAlbums { get; init; }
    public required IReadOnlyList<Bucket> ByHour { get; init; }
    public required IReadOnlyList<Bucket> ByWeekday { get; init; }
    public required IReadOnlyList<PlayRow> RecentPlays { get; init; }
    public DateTime? GapBeforeUtc { get; init; }
}

public sealed class DashboardData(StatsQueries stats, PlayQueries plays)
{
    public const int TopLimit = 10;

    public Task<DateTime?> GetFirstPlayAtAsync(Guid userId, CancellationToken ct = default) =>
        stats.GetFirstPlayAtAsync(userId, ct);

    // Queries run one after another; the data is tiny.
    public async Task<DashboardModel> LoadAsync(Guid userId, TimeZoneInfo tz, RangeSelection range, CancellationToken ct = default)
    {
        var r = range.Range;
        var gaps = await plays.GetPossibleGapsAsync(userId, r, ct);
        return new DashboardModel
        {
            Range = range,
            Summary = await stats.GetSummaryAsync(userId, r, ct),
            TopTracks = await stats.GetTopTracksAsync(userId, r, TopLimit, ct),
            TopArtists = await stats.GetTopArtistsAsync(userId, r, TopLimit, ct),
            TopAlbums = await stats.GetTopAlbumsAsync(userId, r, TopLimit, ct),
            ByHour = await stats.GetByHourAsync(userId, r, tz, ct),
            ByWeekday = await stats.GetByWeekdayAsync(userId, r, tz, ct),
            RecentPlays = await plays.GetRecentPlaysAsync(userId, ct: ct),
            GapBeforeUtc = gaps.Count > 0 ? gaps.Max(g => g.BeforeUtc) : null,
        };
    }
}
