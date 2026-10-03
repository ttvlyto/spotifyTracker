using System.Net;
using SpotifyTracker.Tests.Fixtures;

namespace SpotifyTracker.Tests.Web;

[Collection(DbCollection.Name)]
public class DetailFlowTests(PostgresFixture pg) : AppTestBase(pg)
{
    private async Task<HttpClient> SignedInAsync(string spotifyId = "main-user", string pin = MainPin)
    {
        var client = NewClient();
        Assert.Equal("/dashboard", RedirectPath(await LoginAsync(client, spotifyId, pin)));
        return client;
    }

    [Fact]
    public async Task Track_page_shows_header_links_totals_chart_and_recent_plays()
    {
        var html = await TextOf(await (await SignedInAsync()).GetAsync("/track/t_full"));
        Assert.Contains("<h1>Full Batch Song</h1>", html);
        Assert.Contains("href=\"/artist/ar_main\"", html);
        Assert.Contains("href=\"/album/al_main\"", html);
        Assert.Contains("src=\"https://i.scdn.co/image/test-album\"", html);
        Assert.Contains("href=\"https://open.spotify.com/track/t_full\"", html);
        Assert.Contains("<b>104</b>", html);
        Assert.Contains("Aug 2026", html);
        Assert.Contains("Peak: Aug 2026", html);
        Assert.Contains("href=\"/history?range=all&track=t_full\"", html);
        Assert.Contains("See all plays", html);
    }

    [Fact]
    public async Task By_week_switches_the_chart()
    {
        var html = await TextOf(await (await SignedInAsync()).GetAsync("/track/t_full?by=week"));
        Assert.Contains("Peak: Aug 31", html);
        Assert.Contains("href=\"/track/t_full?by=month\"", html);
    }

    [Fact]
    public async Task Artist_and_album_pages_show_totals_and_top_tracks()
    {
        var client = await SignedInAsync();
        var artist = await TextOf(await client.GetAsync("/artist/ar_main"));
        Assert.Contains("<b>106</b>", artist);
        Assert.Contains("src=\"https://i.scdn.co/image/test-artist\"", artist);
        Assert.Contains("Top tracks", artist);

        var album = await TextOf(await client.GetAsync("/album/al_main"));
        Assert.Contains("<b>107</b>", album);
        Assert.Contains("href=\"/artist/ar_main\"", album);
    }

    [Fact]
    public async Task Unplayed_items_say_so_and_insecure_artwork_is_not_rendered()
    {
        var client = await SignedInAsync();
        var unplayed = await TextOf(await client.GetAsync("/artist/ar_unplayed"));
        Assert.Contains("You haven't played this yet.", unplayed);

        var featured = await TextOf(await client.GetAsync("/artist/ar_feat")); // credited only as featured
        Assert.Contains("You haven't played this yet.", featured);
        Assert.Contains("artwork-placeholder", featured);
        Assert.DoesNotContain("insecure.example", featured);
    }

    [Fact]
    public async Task Unknown_ids_are_not_found() =>
        Assert.Equal(HttpStatusCode.NotFound, (await (await SignedInAsync()).GetAsync("/track/nope")).StatusCode);

    [Fact]
    public async Task Each_person_sees_their_own_counts_for_a_shared_track()
    {
        var fresh = await TextOf(await (await SignedInAsync("fresh-user", FreshPin)).GetAsync("/track/t_full"));
        Assert.Contains("You haven't played this yet.", fresh);
        Assert.DoesNotContain("<b>104</b>", fresh);
    }
}
