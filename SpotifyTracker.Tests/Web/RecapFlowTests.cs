using SpotifyTracker.Tests.Fixtures;

namespace SpotifyTracker.Tests.Web;

[Collection(DbCollection.Name)]
public class RecapFlowTests(PostgresFixture pg) : AppTestBase(pg)
{
    private async Task<HttpClient> SignedInAsync(string spotifyId = "main-user", string pin = MainPin)
    {
        var client = NewClient();
        Assert.Equal("/dashboard", RedirectPath(await LoginAsync(client, spotifyId, pin)));
        return client;
    }

    private static string Card(string key) => $"data-card=\"{key}\"";

    [Fact]
    public async Task September_recap_shows_the_cards_in_order_with_links()
    {
        var html = await TextOf(await (await SignedInAsync()).GetAsync("/recap?from=2026-09-01&to=2026-09-30"));

        string[] shown = ["total-time", "top-artist", "top-songs", "top-album", "clock", "biggest-day", "streak", "discoveries", "on-repeat", "variety", "outro"];
        var positions = shown.Select(k => html.IndexOf(Card(k), StringComparison.Ordinal)).ToList();
        Assert.All(positions, p => Assert.True(p >= 0));
        Assert.Equal(positions.Order(), positions);
        Assert.DoesNotContain(Card("compared"), html); // Aug 2–31 starts before the first play

        Assert.Contains("2h 47m", html);
        Assert.Contains("href=\"/artist/ar_main\"", html);
        Assert.Contains("96% of your plays", html);
        Assert.Contains("Evening listener", html);
        Assert.Contains("Friday, Sep 4", html);
        Assert.Contains("2 days in a row", html);
        Assert.Contains("href=\"/artist/ar_a\"", html);
        Assert.Contains("49 times on Sep 4", html);
        Assert.Contains("That's your recap.", html);
        Assert.Contains("href=\"/dashboard?from=2026-09-01&to=2026-09-30\"", html);
    }

    [Fact]
    public async Task A_fair_earlier_period_shows_the_comparison()
    {
        var html = await TextOf(await (await SignedInAsync()).GetAsync("/recap?from=2026-09-11&to=2026-09-20"));
        Assert.Contains(Card("compared"), html);
        Assert.Contains("88% less than Sep 1 – Sep 10", html);
    }

    [Fact]
    public async Task Each_person_sees_only_their_own_recap()
    {
        var html = await TextOf(await (await SignedInAsync("fresh-user", FreshPin)).GetAsync("/recap?from=2026-09-01&to=2026-09-30"));
        Assert.Contains("2h 38m", html);
        Assert.Contains("Fresh Song", html);
        Assert.DoesNotContain("Full Batch Song", html);
        Assert.DoesNotContain(Card("streak"), html);      // one day of plays
        Assert.DoesNotContain(Card("discoveries"), html); // the range starts before their first play
        Assert.DoesNotContain(Card("compared"), html);
    }

    [Fact]
    public async Task An_empty_range_says_so()
    {
        var html = await TextOf(await (await SignedInAsync()).GetAsync("/recap?from=2026-07-01&to=2026-07-31"));
        Assert.Contains("Nothing to recap for this period yet.", html);
        Assert.DoesNotContain("data-card=", html);
    }

    [Fact]
    public async Task Last_month_is_a_preset_on_the_recap()
    {
        var html = await TextOf(await (await SignedInAsync()).GetAsync("/recap?range=lastmonth"));
        Assert.Contains("aria-current=\"page\">Last month</a>", html);
        Assert.Contains("href=\"/recap?range=30d\"", html);
    }

    [Fact]
    public async Task The_nav_links_to_the_recap()
    {
        var html = await TextOf(await (await SignedInAsync()).GetAsync("/dashboard"));
        Assert.Contains("href=\"recap\"", html);
    }

    [Fact]
    public async Task Recap_requires_sign_in() =>
        Assert.StartsWith("/profiles", RedirectPath(await NewClient().GetAsync("/recap")));
}
