using SpotifyTracker.Data;
using SpotifyTracker.Domain;
using SpotifyTracker.Models;

namespace SpotifyTracker.Queries;

// Aggregates for the stats dashboard. Every query is per user and per half-open UTC range;
// local hour and weekday grouping happens in SQL with the user's IANA timezone.
public sealed class StatsQueries(Db db)
{
    public const int MaxLimit = 50;

    private const string InRange = "p.user_id = @userId AND p.played_at >= @startUtc AND p.played_at < @endUtc";

    private const string SummarySql = $"""
        SELECT count(*)::int                           AS Plays,
               count(DISTINCT p.track_id)::int         AS DistinctTracks,
               count(DISTINCT a.id)::int               AS DistinctArtists,
               coalesce(sum(t.duration_ms), 0)::bigint AS ListeningMs
          FROM plays p
          JOIN tracks t ON t.id = p.track_id
          {SqlFragments.PrimaryArtist}
         WHERE {InRange}
        """;

    private const string TopTracksSql = $"""
        SELECT t.id                         AS Id,
               t.name                       AS Name,
               max(a.name)                  AS Detail,
               count(*)::int                AS Plays,
               sum(t.duration_ms)::bigint   AS ListeningMs
          FROM plays p
          JOIN tracks t ON t.id = p.track_id
          {SqlFragments.PrimaryArtist}
         WHERE {InRange}
         GROUP BY t.id, t.name
         {SqlFragments.TopOrder}
         LIMIT @limit OFFSET @offset
        """;

    private const string TopArtistsSql = $"""
        SELECT a.id                         AS Id,
               a.name                       AS Name,
               NULL::text                   AS Detail,
               count(*)::int                AS Plays,
               sum(t.duration_ms)::bigint   AS ListeningMs
          FROM plays p
          JOIN tracks t ON t.id = p.track_id
          {SqlFragments.PrimaryArtist}
         WHERE {InRange}
           AND a.id IS NOT NULL
         GROUP BY a.id, a.name
         {SqlFragments.TopOrder}
         LIMIT @limit OFFSET @offset
        """;

    // Detail = the album's most-played primary artist in the range (mode() ignores NULLs).
    private const string TopAlbumsSql = $"""
        SELECT al.id                                   AS Id,
               al.name                                 AS Name,
               mode() WITHIN GROUP (ORDER BY a.name)   AS Detail,
               count(*)::int                           AS Plays,
               sum(t.duration_ms)::bigint              AS ListeningMs
          FROM plays p
          JOIN tracks t ON t.id = p.track_id
          JOIN albums al ON al.id = t.album_id
          {SqlFragments.PrimaryArtist}
         WHERE {InRange}
         GROUP BY al.id, al.name
         {SqlFragments.TopOrder}
         LIMIT @limit OFFSET @offset
        """;

    public const int RankedPageSize = 50;

    private const string CountTracksSql = $"""
        SELECT count(DISTINCT p.track_id)::int
          FROM plays p
         WHERE {InRange}
        """;

    private const string CountArtistsSql = $"""
        SELECT count(DISTINCT a.id)::int
          FROM plays p
          JOIN tracks t ON t.id = p.track_id
          {SqlFragments.PrimaryArtist}
         WHERE {InRange}
        """;

    private const string CountAlbumsSql = $"""
        SELECT count(DISTINCT t.album_id)::int
          FROM plays p
          JOIN tracks t ON t.id = p.track_id
         WHERE {InRange}
        """;

    private const string ByHourSql = $"""
        SELECT extract(hour FROM p.played_at AT TIME ZONE @tz)::int AS Key,
               count(*)::int                                        AS Plays,
               coalesce(sum(t.duration_ms), 0)::bigint              AS ListeningMs
          FROM plays p
          JOIN tracks t ON t.id = p.track_id
         WHERE {InRange}
         GROUP BY 1
        """;

    private const string ByWeekdaySql = $"""
        SELECT extract(isodow FROM p.played_at AT TIME ZONE @tz)::int AS Key,
               count(*)::int                                          AS Plays,
               coalesce(sum(t.duration_ms), 0)::bigint                AS ListeningMs
          FROM plays p
          JOIN tracks t ON t.id = p.track_id
         WHERE {InRange}
         GROUP BY 1
        """;

    private const string FirstPlaySql = """
        SELECT min(played_at)
          FROM plays
         WHERE user_id = @userId
        """;

    public async Task<StatsSummary> GetSummaryAsync(Guid userId, TimeRange range, CancellationToken ct = default) =>
        await db.QuerySingleOrDefaultAsync<StatsSummary>(SummarySql, Args(userId, range), ct) ?? new StatsSummary();

    public Task<IReadOnlyList<TopItem>> GetTopTracksAsync(Guid userId, TimeRange range, int limit, CancellationToken ct = default) =>
        db.QueryAsync<TopItem>(TopTracksSql, TopArgs(userId, range, limit), ct);

    public Task<IReadOnlyList<TopItem>> GetTopArtistsAsync(Guid userId, TimeRange range, int limit, CancellationToken ct = default) =>
        db.QueryAsync<TopItem>(TopArtistsSql, TopArgs(userId, range, limit), ct);

    public Task<IReadOnlyList<TopItem>> GetTopAlbumsAsync(Guid userId, TimeRange range, int limit, CancellationToken ct = default) =>
        db.QueryAsync<TopItem>(TopAlbumsSql, TopArgs(userId, range, limit), ct);

    public Task<RankedPage> GetTopTracksPageAsync(Guid userId, TimeRange range, int page, CancellationToken ct = default) =>
        PageAsync(TopTracksSql, CountTracksSql, userId, range, page, ct);

    public Task<RankedPage> GetTopArtistsPageAsync(Guid userId, TimeRange range, int page, CancellationToken ct = default) =>
        PageAsync(TopArtistsSql, CountArtistsSql, userId, range, page, ct);

    public Task<RankedPage> GetTopAlbumsPageAsync(Guid userId, TimeRange range, int page, CancellationToken ct = default) =>
        PageAsync(TopAlbumsSql, CountAlbumsSql, userId, range, page, ct);

    private async Task<RankedPage> PageAsync(string itemsSql, string countSql, Guid userId, TimeRange range, int page, CancellationToken ct)
    {
        var current = Math.Max(1, page);
        var items = await db.QueryAsync<TopItem>(itemsSql, TopArgs(userId, range, RankedPageSize, (current - 1) * RankedPageSize), ct);
        var total = await db.QuerySingleOrDefaultAsync<int>(countSql, Args(userId, range), ct);
        return new RankedPage(items, total, current, RankedPageSize);
    }

    public async Task<IReadOnlyList<Bucket>> GetByHourAsync(Guid userId, TimeRange range, TimeZoneInfo tz, CancellationToken ct = default) =>
        ZeroFill(await db.QueryAsync<Bucket>(ByHourSql, ZoneArgs(userId, range, tz), ct), 0, 23);

    public async Task<IReadOnlyList<Bucket>> GetByWeekdayAsync(Guid userId, TimeRange range, TimeZoneInfo tz, CancellationToken ct = default) =>
        ZeroFill(await db.QueryAsync<Bucket>(ByWeekdaySql, ZoneArgs(userId, range, tz), ct), 1, 7);

    public Task<DateTime?> GetFirstPlayAtAsync(Guid userId, CancellationToken ct = default) =>
        db.QuerySingleOrDefaultAsync<DateTime?>(FirstPlaySql, new { userId }, ct);

    public static IReadOnlyList<Bucket> ZeroFill(IEnumerable<Bucket> rows, int firstKey, int lastKey)
    {
        var byKey = rows.ToDictionary(r => r.Key);
        return Enumerable.Range(firstKey, lastKey - firstKey + 1)
            .Select(key => byKey.GetValueOrDefault(key) ?? new Bucket { Key = key })
            .ToList();
    }

    private static object Args(Guid userId, TimeRange range) =>
        new { userId, startUtc = range.StartUtc, endUtc = range.EndUtc };

    private static object TopArgs(Guid userId, TimeRange range, int limit, int offset = 0) =>
        new { userId, startUtc = range.StartUtc, endUtc = range.EndUtc, limit = Math.Clamp(limit, 1, MaxLimit), offset };

    public static string IanaId(TimeZoneInfo tz) =>
        tz.HasIanaId ? tz.Id
        : TimeZoneInfo.TryConvertWindowsIdToIanaId(tz.Id, out var iana) ? iana
        : tz.Id;

    private static object ZoneArgs(Guid userId, TimeRange range, TimeZoneInfo tz) =>
        new { userId, startUtc = range.StartUtc, endUtc = range.EndUtc, tz = IanaId(tz) };
}
