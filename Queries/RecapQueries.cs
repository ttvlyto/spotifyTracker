using SpotifyTracker.Data;
using SpotifyTracker.Domain;
using SpotifyTracker.Models;

namespace SpotifyTracker.Queries;

// The recap's own aggregates; everything else on the recap reuses StatsQueries and CatalogQueries.
// Local days come from (played_at AT TIME ZONE @tz)::date. Npgsql returns `date` as DateTime through Dapper.
public sealed class RecapQueries(Db db)
{
    private const string InRange = "p.user_id = @userId AND p.played_at >= @startUtc AND p.played_at < @endUtc";

    private sealed record DayRow
    {
        public DateTime Day { get; init; }
        public int Plays { get; init; }
        public long ListeningMs { get; init; }
    }

    private sealed record RepeatRow
    {
        public DateTime Day { get; init; }
        public string Id { get; init; } = "";
        public string Name { get; init; } = "";
        public string? Detail { get; init; }
        public int Plays { get; init; }
        public long ListeningMs { get; init; }
    }

    private const string BiggestDaySql = $"""
        SELECT (p.played_at AT TIME ZONE @tz)::date     AS Day,
               count(*)::int                           AS Plays,
               coalesce(sum(t.duration_ms), 0)::bigint AS ListeningMs
          FROM plays p
          JOIN tracks t ON t.id = p.track_id
         WHERE {InRange}
         GROUP BY 1
         ORDER BY ListeningMs DESC, Plays DESC, Day ASC
         LIMIT 1
        """;

    private const string PlayDaysSql = $"""
        SELECT DISTINCT (p.played_at AT TIME ZONE @tz)::date AS Day
          FROM plays p
         WHERE {InRange}
         ORDER BY Day
        """;

    // Primary artists whose first-ever play by this user falls inside the range, ranked by plays in the range.
    private const string NewArtistsSql = $"""
        WITH firsts AS (
            SELECT a.id AS artist_id, min(p.played_at) AS first_at
              FROM plays p
              JOIN tracks t ON t.id = p.track_id
              {SqlFragments.PrimaryArtist}
             WHERE p.user_id = @userId
               AND a.id IS NOT NULL
             GROUP BY a.id
        )
        SELECT a.id                       AS Id,
               a.name                     AS Name,
               NULL::text                 AS Detail,
               count(*)::int              AS Plays,
               sum(t.duration_ms)::bigint AS ListeningMs
          FROM plays p
          JOIN tracks t ON t.id = p.track_id
          {SqlFragments.PrimaryArtist}
          JOIN firsts f ON f.artist_id = a.id
         WHERE {InRange}
           AND f.first_at >= @startUtc AND f.first_at < @endUtc
         GROUP BY a.id, a.name
         {SqlFragments.TopOrder}
        """;

    // Ties: the later day, then the dashboard's track order.
    private const string OnRepeatSql = $"""
        SELECT (p.played_at AT TIME ZONE @tz)::date AS Day,
               t.id                                AS Id,
               t.name                              AS Name,
               max(a.name)                         AS Detail,
               count(*)::int                       AS Plays,
               sum(t.duration_ms)::bigint          AS ListeningMs
          FROM plays p
          JOIN tracks t ON t.id = p.track_id
          {SqlFragments.PrimaryArtist}
         WHERE {InRange}
         GROUP BY 1, t.id, t.name
         ORDER BY Plays DESC, Day DESC, ListeningMs DESC, Name ASC, Id ASC
         LIMIT 1
        """;

    private const string DistinctAlbumsSql = $"""
        SELECT count(DISTINCT t.album_id)::int
          FROM plays p
          JOIN tracks t ON t.id = p.track_id
         WHERE {InRange}
        """;

    public async Task<DayTotal?> GetBiggestDayAsync(Guid userId, TimeRange range, TimeZoneInfo tz, CancellationToken ct = default) =>
        await db.QuerySingleOrDefaultAsync<DayRow>(BiggestDaySql, ZoneArgs(userId, range, tz), ct) is { } row
            ? new DayTotal(DateOnly.FromDateTime(row.Day), row.Plays, row.ListeningMs)
            : null;

    public async Task<IReadOnlyList<DateOnly>> GetPlayDaysAsync(Guid userId, TimeRange range, TimeZoneInfo tz, CancellationToken ct = default) =>
        (await db.QueryAsync<DateTime>(PlayDaysSql, ZoneArgs(userId, range, tz), ct)).Select(DateOnly.FromDateTime).ToList();

    public Task<IReadOnlyList<TopItem>> GetNewArtistsAsync(Guid userId, TimeRange range, CancellationToken ct = default) =>
        db.QueryAsync<TopItem>(NewArtistsSql, Args(userId, range), ct);

    public async Task<TrackDay?> GetOnRepeatAsync(Guid userId, TimeRange range, TimeZoneInfo tz, CancellationToken ct = default) =>
        await db.QuerySingleOrDefaultAsync<RepeatRow>(OnRepeatSql, ZoneArgs(userId, range, tz), ct) is { } row
            ? new TrackDay(new TopItem { Id = row.Id, Name = row.Name, Detail = row.Detail, Plays = row.Plays, ListeningMs = row.ListeningMs },
                DateOnly.FromDateTime(row.Day))
            : null;

    public Task<int> GetDistinctAlbumsAsync(Guid userId, TimeRange range, CancellationToken ct = default) =>
        db.QuerySingleOrDefaultAsync<int>(DistinctAlbumsSql, Args(userId, range), ct);

    private static object Args(Guid userId, TimeRange range) =>
        new { userId, startUtc = range.StartUtc, endUtc = range.EndUtc };

    private static object ZoneArgs(Guid userId, TimeRange range, TimeZoneInfo tz) =>
        new { userId, startUtc = range.StartUtc, endUtc = range.EndUtc, tz = StatsQueries.IanaId(tz) };
}
