using Npgsql;

namespace SpotifyTracker.Data;

public static class DbErrors
{
    // True when the database couldn't be reached or refused service. False when Postgres
    // answered with an error about the query itself (bad SQL, permission denied): that's a bug.
    public static bool IsUnavailable(Exception ex) => ex switch
    {
        PostgresException pg => pg.SqlState.StartsWith("08", StringComparison.Ordinal)
                                || pg.SqlState is "53300" or "57P01" or "57P02" or "57P03",
        NpgsqlException => true,
        TimeoutException => true,
        _ => false,
    };
}
