using SpotifyTracker.Data;
using SpotifyTracker.Domain;
using SpotifyTracker.Models;

namespace SpotifyTracker.Queries;

// Per-item numbers for one user (all time): totals, plays per month/week, and top tracks of an artist or album.
public sealed class ItemQueries(Db db)
{
    private const string PlaysJoin = $"""
          FROM plays p
          JOIN tracks t ON t.id = p.track_id
          {SqlFragments.PrimaryArtist}
         WHERE p.user_id = @userId
        """;

    // Npgsql returns `date` columns as DateTime through Dapper; converted to DateOnly below.
    private sealed record PeriodRow
    {
        public DateTime Start { get; init; }
        public int Plays { get; init; }
        public long ListeningMs { get; init; }
    }

    public async Task<ItemStats> GetStatsAsync(Guid userId, ItemRef item, CancellationToken ct = default)
    {
        var sql = $"""
            SELECT count(*)::int                           AS Plays,
                   coalesce(sum(t.duration_ms), 0)::bigint AS ListeningMs,
                   min(p.played_at)                        AS FirstPlayedUtc,
                   max(p.played_at)                        AS LastPlayedUtc
            {PlaysJoin}
               AND {SqlFragments.ItemCondition(item.Kind)}
            """;
        return await db.QuerySingleOrDefaultAsync<ItemStats>(sql, new { userId, itemId = item.Id }, ct) ?? new ItemStats();
    }

    public async Task<IReadOnlyList<PeriodBucket>> GetOverTimeAsync(Guid userId, ItemRef item, Granularity by, TimeZoneInfo tz,
        DateTime nowUtc, CancellationToken ct = default)
    {
        var sql = $"""
            SELECT date_trunc(@by, p.played_at AT TIME ZONE @tz)::date AS Start,
                   count(*)::int                                       AS Plays,
                   sum(t.duration_ms)::bigint                          AS ListeningMs
            {PlaysJoin}
               AND {SqlFragments.ItemCondition(item.Kind)}
             GROUP BY 1
             ORDER BY 1
            """;
        var rows = await db.QueryAsync<PeriodRow>(sql,
            new { userId, itemId = item.Id, by = Periods.Key(by), tz = StatsQueries.IanaId(tz) }, ct);
        if (rows.Count == 0) return [];

        var buckets = rows.Select(r => new PeriodBucket
        {
            Start = DateOnly.FromDateTime(r.Start),
            Plays = r.Plays,
            ListeningMs = r.ListeningMs,
        }).ToList();
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(nowUtc, tz));
        var last = Periods.StartOf(today, by);
        return Periods.ZeroFill(buckets, buckets[0].Start, last < buckets[^1].Start ? buckets[^1].Start : last, by);
    }

    public Task<IReadOnlyList<TopItem>> GetTopTracksForAsync(Guid userId, ItemRef item, int limit, CancellationToken ct = default)
    {
        var sql = $"""
            SELECT t.id                       AS Id,
                   t.name                     AS Name,
                   max(a.name)                AS Detail,
                   count(*)::int              AS Plays,
                   sum(t.duration_ms)::bigint AS ListeningMs
            {PlaysJoin}
               AND {SqlFragments.ItemCondition(item.Kind)}
             GROUP BY t.id, t.name
             {SqlFragments.TopOrder}
             LIMIT @limit
            """;
        return db.QueryAsync<TopItem>(sql, new { userId, itemId = item.Id, limit = Math.Clamp(limit, 1, StatsQueries.MaxLimit) }, ct);
    }
}
