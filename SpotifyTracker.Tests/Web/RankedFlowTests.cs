using System.Net;
using SpotifyTracker.Tests.Fixtures;

namespace SpotifyTracker.Tests.Web;

[Collection(DbCollection.Name)]
public class RankedFlowTests(PostgresFixture pg) : AppTestBase(pg)
{
    private async Task<HttpClient> SignedInAsync()
    {
        var client = NewClient();
        Assert.Equal("/dashboard", RedirectPath(await LoginAsync(client, "main-user", MainPin)));
        return client;
    }

    [Fact]
    public async Task All_tracks_for_a_range_are_ranked_and_linked()
    {
        var html = await TextOf(await (await SignedInAsync()).GetAsync("/history/tracks?from=2026-09-01&to=2026-09-30"));
        Assert.Contains("All tracks", html);
        Assert.Contains("href=\"/track/t_full\"", html);
        Assert.True(html.IndexOf("Full Batch Song", StringComparison.Ordinal) < html.IndexOf("Feature Song", StringComparison.Ordinal));
        Assert.Contains("Page 1 of 1", html);
    }

    [Fact]
    public async Task All_artists_and_albums()
    {
        var client = await SignedInAsync();
        var artists = await TextOf(await client.GetAsync("/history/artists?from=2026-09-01&to=2026-09-30"));
        Assert.Contains("All artists", artists);
        Assert.Contains("href=\"/artist/ar_a\"", artists);
        var albums = await TextOf(await client.GetAsync("/history/albums?from=2026-09-01&to=2026-09-30"));
        Assert.Contains("href=\"/album/al_main\"", albums);
    }

    [Fact]
    public async Task A_page_past_the_end_says_so()
    {
        var html = await TextOf(await (await SignedInAsync()).GetAsync("/history/tracks?from=2026-09-01&to=2026-09-30&page=2"));
        Assert.Contains("No more results.", html);
        Assert.Contains("href=\"/history/tracks?from=2026-09-01&to=2026-09-30\"", html);
    }

    [Fact]
    public async Task A_huge_page_number_is_clamped_and_says_no_more_results()
    {
        var response = await (await SignedInAsync()).GetAsync("/history/tracks?page=2147483647");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("No more results.", await TextOf(response));
    }

    [Fact]
    public async Task Unknown_lists_are_not_found() =>
        Assert.Equal(HttpStatusCode.NotFound, (await (await SignedInAsync()).GetAsync("/history/genres")).StatusCode);
}
