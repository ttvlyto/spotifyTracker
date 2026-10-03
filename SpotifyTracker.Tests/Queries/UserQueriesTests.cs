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

    [Fact]
    public async Task GetUserById_returns_the_user()
    {
        var user = await new UserQueries(pg.Db).GetUserByIdAsync(Seed.FreshUserId);
        Assert.NotNull(user);
        Assert.Equal("fresh-user", user.SpotifyId);
        Assert.Equal("Fresh User", user.DisplayName);
        Assert.Equal("America/Los_Angeles", user.Timezone);
    }

    [Fact]
    public async Task GetUserById_returns_null_for_an_unknown_id() =>
        Assert.Null(await new UserQueries(pg.Db).GetUserByIdAsync(Guid.NewGuid()));

    [Fact]
    public async Task GetUsersBySpotifyIds_returns_only_the_requested_users()
    {
        var users = await new UserQueries(pg.Db).GetUsersBySpotifyIdsAsync(["main-user", "fresh-user", "nobody"]);
        Assert.Equal(new[] { "fresh-user", "main-user" }, users.Select(u => u.SpotifyId).Order());
    }

    [Fact]
    public async Task GetUsersBySpotifyIds_with_no_ids_returns_nothing() =>
        Assert.Empty(await new UserQueries(pg.Db).GetUsersBySpotifyIdsAsync([]));

    [Fact]
    public async Task ListUsers_returns_everyone_by_display_name_then_unnamed()
    {
        var users = await new UserQueries(pg.Db).ListUsersAsync();
        Assert.Equal(new[] { "disabled-user", "fresh-user", "main-user", "quiet-user" }, users.Select(u => u.SpotifyId));
    }
}
