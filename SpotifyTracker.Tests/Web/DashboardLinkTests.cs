using SpotifyTracker.Tests.Fixtures;

namespace SpotifyTracker.Tests.Web;

[Collection(DbCollection.Name)]
public class DashboardLinkTests(PostgresFixture pg) : AppTestBase(pg)
{
    [Fact]
    public async Task Dashboard_names_link_to_detail_pages_and_see_all_keeps_the_range()
    {
        var client = NewClient();
        Assert.Equal("/dashboard", RedirectPath(await LoginAsync(client, "main-user", MainPin)));
        var html = await TextOf(await client.GetAsync("/dashboard?from=2026-09-01&to=2026-09-30"));

        Assert.Contains("href=\"/track/t_full\"", html);
        Assert.Contains("href=\"/artist/ar_main\"", html);
        Assert.Contains("href=\"/album/al_main\"", html);
        Assert.Contains("href=\"/history/tracks?from=2026-09-01&to=2026-09-30\"", html);
        Assert.Contains("href=\"/history/artists?from=2026-09-01&to=2026-09-30\"", html);
        Assert.Contains("href=\"/history/albums?from=2026-09-01&to=2026-09-30\"", html);
        Assert.Contains("See all", html);
        Assert.Contains("<td>—</td>", html); // missing artist/album still render as a dash
    }
}
