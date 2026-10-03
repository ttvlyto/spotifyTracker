using Npgsql;
using SpotifyTracker.Queries;
using SpotifyTracker.Tests.Fixtures;

namespace SpotifyTracker.Tests.Queries;

[Collection(DbCollection.Name)]
public class UserQueriesTests(PostgresFixture pg)
{
    [Fact]
    public async Task Primary_user_is_the_poll_enabled_one_even_when_a_disabled_user_is_older()
    {
        var user = await new UserQueries(pg.Db).GetPrimaryUserAsync();

        Assert.NotNull(user);
        Assert.Equal(Seed.MainUserId, user.Id);
        Assert.Equal("Main User", user.DisplayName);
        Assert.Equal("America/Los_Angeles", user.Timezone);
        Assert.True(user.PollEnabled);
        Assert.Null(user.LastError);
        Assert.Equal(new DateTime(2026, 9, 20, 19, 0, 0, DateTimeKind.Utc), user.LastPolledAt);
        Assert.Equal(DateTimeKind.Utc, user.LastPolledAt!.Value.Kind);
    }

    [Fact]
    public async Task App_role_cannot_read_refresh_token()
    {
        // Proves the fixture really applies the column grant the app is tested under.
        await using var cmd = pg.AppDataSource.CreateCommand("SELECT refresh_token FROM public.users");
        var ex = await Assert.ThrowsAsync<PostgresException>(() => cmd.ExecuteScalarAsync());
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, ex.SqlState);
    }
}
