using Npgsql;
using SpotifyTracker.Data;

namespace SpotifyTracker.Tests.Data;

public class DbErrorsTests
{
    private static PostgresException Pg(string sqlState) => new("test", "ERROR", "ERROR", sqlState);

    [Fact]
    public void Connection_failures_and_timeouts_are_outages()
    {
        Assert.True(DbErrors.IsUnavailable(new NpgsqlException("connection refused")));
        Assert.True(DbErrors.IsUnavailable(new TimeoutException()));
    }

    [Theory]
    [InlineData("08006")] // connection failure
    [InlineData("57P01")] // admin shutdown
    [InlineData("57P02")] // crash shutdown
    [InlineData("57P03")] // cannot connect now
    [InlineData("53300")] // too many connections
    public void Server_side_availability_errors_are_outages(string sqlState) =>
        Assert.True(DbErrors.IsUnavailable(Pg(sqlState)));

    [Theory]
    [InlineData(PostgresErrorCodes.InsufficientPrivilege)] // 42501: e.g. selecting refresh_token
    [InlineData(PostgresErrorCodes.UndefinedColumn)]       // 42703: schema changed under us
    [InlineData(PostgresErrorCodes.SyntaxError)]           // 42601
    public void Postgres_errors_about_the_query_are_bugs_not_outages(string sqlState) =>
        Assert.False(DbErrors.IsUnavailable(Pg(sqlState)));

    [Fact]
    public void Unrelated_exceptions_are_not_outages() =>
        Assert.False(DbErrors.IsUnavailable(new InvalidOperationException()));
}
