using Microsoft.Extensions.Logging.Abstractions;
using SpotifyTracker.Queries;
using SpotifyTracker.Services;
using SpotifyTracker.Tests.Fixtures;

namespace SpotifyTracker.Tests.Services;

[Collection(DbCollection.Name)]
public class UserContextDbTests(PostgresFixture pg)
{
    private UserContext NewContext() => new(new UserQueries(pg.Db), NullLogger<UserContext>.Instance);

    [Fact]
    public async Task Loads_the_primary_user_and_their_timezone()
    {
        var context = NewContext();

        var user = await context.EnsureLoadedAsync();

        Assert.Equal(Seed.MainUserId, user.Id);
        Assert.Same(user, context.User);
        Assert.Equal("America/Los_Angeles", context.TimeZone.Id);
        // 2026-10-03 02:40 UTC = 2026-10-02 19:40 PDT
        Assert.Equal(new DateTime(2026, 10, 2, 19, 40, 0),
            context.ToLocal(new DateTime(2026, 10, 3, 2, 40, 0, DateTimeKind.Utc)));
    }

    [Fact]
    public async Task Loading_twice_returns_the_same_user()
    {
        var context = NewContext();
        var first = await context.EnsureLoadedAsync();
        var second = await context.EnsureLoadedAsync();
        Assert.Same(first, second);
    }

    [Fact]
    public void Accessing_user_before_loading_throws()
    {
        var context = NewContext();
        Assert.Throws<InvalidOperationException>(() => context.User);
        Assert.Throws<InvalidOperationException>(() => context.TimeZone);
    }
}
