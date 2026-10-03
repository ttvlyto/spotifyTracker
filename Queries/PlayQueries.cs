using SpotifyTracker.Data;
using SpotifyTracker.Domain;
using SpotifyTracker.Models;

namespace SpotifyTracker.Queries;

public sealed class PlayQueries(Db db)
{
    // Spotify's recently-played endpoint returns at most this many plays per poll.
    public const int FullPollBatch = 50;

    // LATERAL ... LIMIT 1 keeps one row per play even if a track has two position-0 artists.
    private const string RecentPlaysSql = """
        SELECT p.played_at    AS PlayedAtUtc,
               t.id           AS TrackId,
               t.name         AS Track,
               a.id           AS ArtistId,
               a.name         AS Artist,
               al.name        AS Album,
               t.duration_ms  AS DurationMs,
               p.context_type AS ContextType,
               p.context_uri  AS ContextUri
          FROM plays p
          JOIN tracks t ON t.id = p.track_id
          LEFT JOIN albums al ON al.id = t.album_id
          LEFT JOIN LATERAL (
                SELECT ar.id, ar.name
                  FROM track_artists ta
                  JOIN artists ar ON ar.id = ta.artist_id
                 WHERE ta.track_id = t.id AND ta.position = 0
                 ORDER BY ar.id
                 LIMIT 1
               ) a ON true
         WHERE p.user_id = @userId
         ORDER BY p.played_at DESC
         LIMIT @limit
        """;

    // Plays from one poll share inserted_at; a full batch means the window overflowed.
    // A user's first poll is skipped: a full first window means "new user", not lost plays.
    private const string PossibleGapsSql = """
        SELECT min(p.played_at) AS BeforeUtc,
               p.inserted_at    AS DetectedAtUtc
          FROM plays p
         WHERE p.user_id = @userId
           AND p.inserted_at > (SELECT min(f.inserted_at) FROM plays f WHERE f.user_id = @userId)
         GROUP BY p.inserted_at
        HAVING count(*) >= @fullBatch
         ORDER BY BeforeUtc DESC
        """;

    private const string PossibleGapsInRangeSql = """
        SELECT min(p.played_at) AS BeforeUtc,
               p.inserted_at    AS DetectedAtUtc
          FROM plays p
         WHERE p.user_id = @userId
           AND p.inserted_at > (SELECT min(f.inserted_at) FROM plays f WHERE f.user_id = @userId)
         GROUP BY p.inserted_at
        HAVING count(*) >= @fullBatch
           AND min(p.played_at) >= @startUtc
           AND min(p.played_at) <  @endUtc
         ORDER BY BeforeUtc DESC
        """;

    public static int ClampLimit(int limit) => Math.Clamp(limit, 1, 500);

    public Task<IReadOnlyList<PlayRow>> GetRecentPlaysAsync(Guid userId, int limit = 50, CancellationToken ct = default) =>
        db.QueryAsync<PlayRow>(RecentPlaysSql, new { userId, limit = ClampLimit(limit) }, ct);

    // Gaps whose BeforeUtc falls in range (all gaps when range is null), newest first.
    public Task<IReadOnlyList<PossibleGap>> GetPossibleGapsAsync(Guid userId, TimeRange? range = null, CancellationToken ct = default) =>
        range is null
            ? db.QueryAsync<PossibleGap>(PossibleGapsSql, new { userId, fullBatch = FullPollBatch }, ct)
            : db.QueryAsync<PossibleGap>(PossibleGapsInRangeSql,
                new { userId, fullBatch = FullPollBatch, startUtc = range.StartUtc, endUtc = range.EndUtc }, ct);
}
