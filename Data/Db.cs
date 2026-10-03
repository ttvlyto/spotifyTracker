using Dapper;
using Npgsql;

namespace SpotifyTracker.Data;

// Read-only query helpers. Each call opens a pooled connection, runs one statement, and returns it.
// Map columns with explicit "AS PascalCase" aliases in the SQL.
public sealed class Db(NpgsqlDataSource dataSource)
{
    public async Task<IReadOnlyList<T>> QueryAsync<T>(string sql, object? param = null, CancellationToken ct = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        var rows = await connection.QueryAsync<T>(new CommandDefinition(sql, param, cancellationToken: ct));
        return rows.AsList();
    }

    public async Task<T?> QuerySingleOrDefaultAsync<T>(string sql, object? param = null, CancellationToken ct = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        return await connection.QuerySingleOrDefaultAsync<T>(new CommandDefinition(sql, param, cancellationToken: ct));
    }
}
