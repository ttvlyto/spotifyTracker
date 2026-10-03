using System.Text;
using SpotifyTracker.Data;
using SpotifyTracker.Domain;
using SpotifyTracker.Models;

namespace SpotifyTracker.Queries;

// The play log: keyset-paged by played_at (unique per user), with optional search and one-item filters.
public sealed class HistoryQueries(Db db)
{
    public const int MaxPageSize = 200;

    private const string PlaySelect = $"""
        SELECT p.played_at    AS PlayedAtUtc,
               t.id           AS TrackId,
               t.name         AS Track,
               a.id           AS ArtistId,
               a.name         AS Artist,
               al.id          AS AlbumId,
               al.name        AS Album,
               t.duration_ms  AS DurationMs,
               p.context_type AS ContextType,
               p.context_uri  AS ContextUri
          FROM plays p
          JOIN tracks t ON t.id = p.track_id
          LEFT JOIN albums al ON al.id = t.album_id
          {SqlFragments.PrimaryArtist}
        """;

    private const string SearchCondition = """
         AND (t.name ILIKE @pattern ESCAPE '\'
              OR al.name ILIKE @pattern ESCAPE '\'
              OR EXISTS (SELECT 1
                           FROM track_artists sta
                           JOIN artists sar ON sar.id = sta.artist_id
                          WHERE sta.track_id = t.id
                            AND sar.name ILIKE @pattern ESCAPE '\'))
        """;

    public async Task<PlayPage> GetPlaysAsync(Guid userId, HistoryFilter filter, DateTime? beforeUtc, DateTime? afterUtc,
        int pageSize, CancellationToken ct = default)
    {
        var size = Math.Clamp(pageSize, 1, MaxPageSize);
        var where = Where(filter);
        var args = new PlayArgs(userId, filter.Range.StartUtc, filter.Range.EndUtc, filter.ArtistId, filter.AlbumId, filter.TrackId,
            filter.Search is null ? null : SearchText.ContainsPattern(filter.Search), beforeUtc, afterUtc, size + 1);

        if (afterUtc is not null)
        {
            var rows = await db.QueryAsync<PlayRow>(
                $"{PlaySelect} {where} AND p.played_at > @afterUtc ORDER BY p.played_at ASC LIMIT @take", args, ct);
            var plays = rows.Take(size).Reverse().ToList();
            var hasOlder = plays.Count > 0
                ? await ExistsAsync(where, "p.played_at < @edge", args, plays[^1].PlayedAtUtc, ct)
                : true;
            return new PlayPage(plays, hasOlder, rows.Count > size);
        }
        else
        {
            var cursor = beforeUtc is null ? "" : "AND p.played_at < @beforeUtc";
            var rows = await db.QueryAsync<PlayRow>(
                $"{PlaySelect} {where} {cursor} ORDER BY p.played_at DESC LIMIT @take", args, ct);
            var plays = rows.Take(size).ToList();
            var hasNewer = beforeUtc is not null && (plays.Count == 0
                || await ExistsAsync(where, "p.played_at > @edge", args, plays[0].PlayedAtUtc, ct));
            return new PlayPage(plays, rows.Count > size, hasNewer);
        }
    }

    private Task<bool> ExistsAsync(string where, string edgeCondition, PlayArgs args, DateTime edge, CancellationToken ct) =>
        db.QuerySingleOrDefaultAsync<bool>($"SELECT EXISTS ({PlaySelect} {where} AND {edgeCondition})", args with { edge = edge }, ct);

    // Query parameters. Property names match the SQL's @names; Dapper only sends the ones the SQL text uses.
    private sealed record PlayArgs(Guid userId, DateTime startUtc, DateTime endUtc, string? artistId, string? albumId,
        string? trackId, string? pattern, DateTime? beforeUtc, DateTime? afterUtc, int take, DateTime? edge = null);

    // Built only from constant fragments; every value is a parameter.
    private static string Where(HistoryFilter filter)
    {
        var sql = new StringBuilder("WHERE p.user_id = @userId AND p.played_at >= @startUtc AND p.played_at < @endUtc");
        if (filter.TrackId is not null) sql.Append(" AND t.id = @trackId");
        if (filter.AlbumId is not null) sql.Append(" AND t.album_id = @albumId");
        if (filter.ArtistId is not null) sql.Append(" AND a.id = @artistId");
        if (filter.Search is not null) sql.Append(SearchCondition);
        return sql.ToString();
    }
}
