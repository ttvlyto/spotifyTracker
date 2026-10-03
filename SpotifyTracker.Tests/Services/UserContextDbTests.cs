using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using SpotifyTracker.Auth;
using SpotifyTracker.Queries;
using SpotifyTracker.Services;
using SpotifyTracker.Tests.Fixtures;

namespace SpotifyTracker.Tests.Services;

[Collection(DbCollection.Name)]
public class UserContextDbTests(PostgresFixture pg)
{
    private UserContext NewContext(ClaimsPrincipal? principal)
    {
        var accessor = new HttpContextAccessor { HttpContext = new DefaultHttpContext { User = principal ?? new ClaimsPrincipal() } };
        return new UserContext(new UserQueries(pg.Db), accessor, NullLogger<UserContext>.Instance);
    }

    private static ClaimsPrincipal SignedIn(Guid userId) =>
        ProfileClaims.CreatePrincipal(new Profile(userId, "ignored", "Ignored"), "test");

    [Fact]
    public async Task Loads_the_signed_in_user_and_their_timezone()
    {
        var context = NewContext(SignedIn(Seed.FreshUserId));

        var user = await context.EnsureLoadedAsync();

        Assert.Equal(Seed.FreshUserId, user.Id);
        Assert.Same(user, context.User);
        Assert.Equal("America/Los_Angeles", context.TimeZone.Id);
        // 2026-10-03 02:40 UTC = 2026-10-02 19:40 PDT
        Assert.Equal(new DateTime(2026, 10, 2, 19, 40, 0),
            context.ToLocal(new DateTime(2026, 10, 3, 2, 40, 0, DateTimeKind.Utc)));
    }

    [Fact]
    public async Task Loading_twice_returns_the_same_user()
    {
        var context = NewContext(SignedIn(Seed.MainUserId));
        var first = await context.EnsureLoadedAsync();
        var second = await context.EnsureLoadedAsync();
        Assert.Same(first, second);
    }

    [Fact]
    public void Accessing_user_before_loading_throws()
    {
        var context = NewContext(SignedIn(Seed.MainUserId));
        Assert.Throws<InvalidOperationException>(() => context.User);
        Assert.Throws<InvalidOperationException>(() => context.TimeZone);
    }

    [Fact]
    public async Task No_signed_in_user_throws_NoUserException() =>
        await Assert.ThrowsAsync<NoUserException>(() => NewContext(null).EnsureLoadedAsync());

    [Fact]
    public async Task Unknown_user_id_throws_NoUserException() =>
        await Assert.ThrowsAsync<NoUserException>(() => NewContext(SignedIn(Guid.NewGuid())).EnsureLoadedAsync());
}
