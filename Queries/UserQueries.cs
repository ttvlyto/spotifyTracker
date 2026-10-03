using SpotifyTracker.Data;
using SpotifyTracker.Models;

namespace SpotifyTracker.Queries;

public sealed class UserQueries(Db db)
{
    // Every column the web app may read from users (the OAuth token column is not one of them).
    private const string UserColumns = """
id             AS Id,
       spotify_id     AS SpotifyId,
       display_name   AS DisplayName,
       timezone       AS Timezone,
       last_polled_at AS LastPolledAt,
       last_played_at AS LastPlayedAt,
       poll_enabled   AS PollEnabled,
       last_error     AS LastError
""";

    // The poll-enabled user created first; otherwise the first user overall.
    private const string PrimaryUserSql = $"""
        SELECT {UserColumns}
          FROM users
         ORDER BY poll_enabled DESC, created_at ASC, id ASC
         LIMIT 1
        """;

    private const string UserByIdSql = $"""
        SELECT {UserColumns}
          FROM users
         WHERE id = @userId
        """;

    // Dapper/Npgsql: use ANY for better array parameter handling. Callers never send an empty list (see below).
    private const string UsersBySpotifyIdsSql = $"""
        SELECT {UserColumns}
          FROM users
         WHERE spotify_id = ANY(@spotifyIds)
        """;

    private const string AllUsersSql = $"""
        SELECT {UserColumns}
          FROM users
         ORDER BY display_name NULLS LAST, spotify_id
        """;

    public Task<UserInfo?> GetPrimaryUserAsync(CancellationToken ct = default) =>
        db.QuerySingleOrDefaultAsync<UserInfo>(PrimaryUserSql, null, ct);

    public Task<UserInfo?> GetUserByIdAsync(Guid userId, CancellationToken ct = default) =>
        db.QuerySingleOrDefaultAsync<UserInfo>(UserByIdSql, new { userId }, ct);

    // An empty list short-circuits: Dapper would otherwise send an untyped NULL parameter Postgres can't type.
    public Task<IReadOnlyList<UserInfo>> GetUsersBySpotifyIdsAsync(IReadOnlyCollection<string> spotifyIds, CancellationToken ct = default) =>
        spotifyIds.Count == 0
            ? Task.FromResult<IReadOnlyList<UserInfo>>([])
            : db.QueryAsync<UserInfo>(UsersBySpotifyIdsSql, new { spotifyIds }, ct);

    public Task<IReadOnlyList<UserInfo>> ListUsersAsync(CancellationToken ct = default) =>
        db.QueryAsync<UserInfo>(AllUsersSql, null, ct);
}
