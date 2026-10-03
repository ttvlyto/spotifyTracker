using System.Text.RegularExpressions;
using SpotifyTracker.Tests.Fixtures;

namespace SpotifyTracker.Tests.Web;

[Collection(DbCollection.Name)]
public partial class HistoryFlowTests(PostgresFixture pg) : AppTestBase(pg)
{
    private async Task<HttpClient> SignedInAsync(string spotifyId = "main-user", string pin = MainPin)
    {
        var client = NewClient();
        Assert.Equal("/dashboard", RedirectPath(await LoginAsync(client, spotifyId, pin)));
        return client;
    }

    private static int Rows(string html) => Regex.Matches(html, "<tr>").Count - 1; // minus the header row

    // The "Played" column, in page order: identifies exactly which plays a page shows.
    private static string[] PlayedTimes(string html) =>
        Regex.Matches(html, @"<td>([A-Z][a-z]{2} \d{1,2}, \d{1,2}:\d{2} [AP]M)</td>").Select(m => m.Groups[1].Value).ToArray();

    private static string? LinkTo(string html, string text) =>
        LinkWithText().Matches(html).FirstOrDefault(m => m.Groups[2].Value == text)?.Groups[1].Value;

    [GeneratedRegex("<a[^>]*href=\"([^\"]*)\"[^>]*>([^<]*)</a>")]
    private static partial Regex LinkWithText();

    [Fact]
    public async Task First_page_shows_50_newest_with_an_older_link_only()
    {
        var html = await TextOf(await (await SignedInAsync()).GetAsync("/history?range=all"));
        Assert.Equal(50, Rows(html));
        Assert.Contains("Feature Song", html);
        Assert.NotNull(LinkTo(html, "Older"));
        Assert.Null(LinkTo(html, "Newer"));
    }

    [Fact]
    public async Task Older_then_newer_returns_to_the_first_page()
    {
        var client = await SignedInAsync();
        var first = await TextOf(await client.GetAsync("/history?range=all"));
        var older = await TextOf(await client.GetAsync(LinkTo(first, "Older")!));
        var back = await TextOf(await client.GetAsync(LinkTo(older, "Newer")!));
        Assert.Equal(PlayedTimes(first), PlayedTimes(back));
        Assert.NotEqual(PlayedTimes(first), PlayedTimes(older));
        Assert.Null(LinkTo(back, "Newer"));
    }

    [Fact]
    public async Task Search_narrows_the_log()
    {
        var html = await TextOf(await (await SignedInAsync()).GetAsync("/history?range=all&q=duo"));
        Assert.Equal(1, Rows(html));
        Assert.Contains("Duo Song", html);
    }

    [Fact]
    public async Task Search_with_wildcards_or_quotes_matches_nothing_but_works()
    {
        var client = await SignedInAsync();
        Assert.Contains("No plays match.", await TextOf(await client.GetAsync("/history?range=all&q=%25")));
        Assert.Contains("No plays match.", await TextOf(await client.GetAsync("/history?range=all&q=don%27t")));
    }

    [Fact]
    public async Task Artist_filter_shows_a_removable_chip()
    {
        var html = await TextOf(await (await SignedInAsync()).GetAsync("/history?range=all&artist=ar_main"));
        Assert.Contains("Artist: Primary Artist", html);
        Assert.DoesNotContain("Duo Song", html);
        Assert.Contains("href=\"/history?range=all\"", html); // the chip's remove link
    }

    [Fact]
    public async Task Unknown_filter_ids_are_dropped_with_a_notice()
    {
        var html = await TextOf(await (await SignedInAsync()).GetAsync("/history?range=all&album=nope"));
        Assert.Contains("Unknown album, showing all plays", html);
        Assert.Equal(50, Rows(html));
    }

    [Fact]
    public async Task Bad_cursor_is_ignored_and_past_the_end_says_so()
    {
        var client = await SignedInAsync();
        Assert.Equal(50, Rows(await TextOf(await client.GetAsync("/history?range=all&before=yesterday"))));
        var past = await TextOf(await client.GetAsync("/history?range=all&before=2000-01-01T00%3A00%3A00.0000000Z"));
        Assert.Contains("No more plays.", past);
        Assert.NotNull(LinkTo(past, "Newer"));
    }

    [Fact]
    public async Task After_cursor_past_the_newest_play_links_back_to_the_newest_page()
    {
        var html = await TextOf(await (await SignedInAsync()).GetAsync("/history?range=all&after=2099-01-01T00%3A00%3A00.0000000Z"));
        Assert.Contains("No more plays.", html);
        Assert.Equal("/history?range=all", LinkTo(html, "Newer"));
    }

    [Fact]
    public async Task Other_peoples_plays_never_appear()
    {
        var html = await TextOf(await (await SignedInAsync("fresh-user", FreshPin)).GetAsync("/history?range=all&q=song"));
        Assert.Contains("Fresh Song", html);
        Assert.DoesNotContain("Feature Song", html);
    }

    [Fact]
    public async Task History_requires_sign_in() =>
        Assert.StartsWith("/profiles", RedirectPath(await NewClient().GetAsync("/history")));
}
