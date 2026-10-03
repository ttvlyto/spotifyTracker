using SpotifyTracker.Data;
using SpotifyTracker.Models;

namespace SpotifyTracker.Queries;

public sealed class UserQueries(Db db)
{
    // The poll-enabled user created first; otherwise the first user overall.
    private const string PrimaryUserSql = """
        SELECT id             AS Id,
               display_name   AS DisplayName,
               timezone       AS Timezone,
               last_polled_at AS LastPolledAt,
               last_played_at AS LastPlayedAt,
               poll_enabled   AS PollEnabled,
               last_error     AS LastError
          FROM users
         ORDER BY poll_enabled DESC, created_at ASC, id ASC
         LIMIT 1
        """;

    public Task<UserInfo?> GetPrimaryUserAsync(CancellationToken ct = default) =>
        db.QuerySingleOrDefaultAsync<UserInfo>(PrimaryUserSql, null, ct);
}
