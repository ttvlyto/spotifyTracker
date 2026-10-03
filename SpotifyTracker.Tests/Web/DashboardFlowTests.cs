using SpotifyTracker.Tests.Fixtures;

namespace SpotifyTracker.Tests.Web;

[Collection(DbCollection.Name)]
public class DashboardFlowTests(PostgresFixture pg) : AppTestBase(pg)
{
    private async Task<HttpClient> SignedInAsync(string spotifyId, string pin)
    {
        var client = NewClient();
        Assert.Equal("/dashboard", RedirectPath(await LoginAsync(client, spotifyId, pin)));
        return client;
    }

    private static string Between(string html, string start, string end)
    {
        var from = html.IndexOf(start, StringComparison.Ordinal);
        var to = html.IndexOf(end, from + start.Length, StringComparison.Ordinal);
        return html[from..to];
    }

    [Fact]
    public async Task Custom_range_shows_totals_top_lists_and_charts()
    {
        var client = await SignedInAsync("main-user", MainPin);
        var html = await TextOf(await client.GetAsync("/dashboard?from=2026-09-01&to=2026-09-30"));

        Assert.Contains("Sep 1 – Sep 30, 2026", html);
        Assert.Contains("2h 47m", html);
        Assert.Contains("<b>55</b>", html);
        var topTracks = Between(html, "Top tracks", "Top artists");
        Assert.True(topTracks.IndexOf("Full Batch Song", StringComparison.Ordinal) < topTracks.IndexOf("Feature Song", StringComparison.Ordinal));
        Assert.Contains("Peak: 5pm", html);
        Assert.Contains("Peak: Fri", html);
        Assert.Contains("Show as table", html);
        Assert.Contains("Recently played", html);
    }

    [Fact]
    public async Task Invalid_range_shows_the_notice()
    {
        var client = await SignedInAsync("main-user", MainPin);
        Assert.Contains("Invalid range, showing last 30 days", await TextOf(await client.GetAsync("/dashboard?range=bogus")));
    }

    [Fact]
    public async Task This_month_round_trips_through_the_custom_form()
    {
        var client = await SignedInAsync("main-user", MainPin);
        var html = await (await client.GetAsync("/dashboard?range=month")).Content.ReadAsStringAsync();

        var from = System.Text.RegularExpressions.Regex.Match(html, "name=\"from\"[^>]*value=\"([^\"]*)\"|value=\"([^\"]*)\"[^>]*name=\"from\"");
        var to = System.Text.RegularExpressions.Regex.Match(html, "name=\"to\"[^>]*value=\"([^\"]*)\"|value=\"([^\"]*)\"[^>]*name=\"to\"");
        var fromValue = from.Groups[1].Success ? from.Groups[1].Value : from.Groups[2].Value;
        var toValue = to.Groups[1].Success ? to.Groups[1].Value : to.Groups[2].Value;

        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("America/Los_Angeles")));
        Assert.True(DateOnly.ParseExact(toValue, "yyyy-MM-dd") <= today, $"to={toValue} is after today {today}");
        Assert.Contains("max=\"", html);

        var next = await TextOf(await client.GetAsync($"/dashboard?from={fromValue}&to={toValue}"));
        Assert.DoesNotContain("Invalid range, showing last 30 days", next);
    }

    [Fact]
    public async Task Tabs_view_shows_only_the_selected_tab_and_is_remembered()
    {
        var client = await SignedInAsync("main-user", MainPin);

        var patterns = await client.GetAsync("/dashboard?from=2026-09-01&to=2026-09-30&view=tabs&tab=patterns");
        var html = await TextOf(patterns);
        Assert.Contains("By hour of day", html);
        Assert.DoesNotContain("Top tracks", html);
        Assert.Contains("/dashboard?range=7d&tab=patterns", html); // range links keep the tab

        var next = await TextOf(await client.GetAsync("/dashboard?from=2026-09-01&to=2026-09-30"));
        Assert.Contains("Top tracks", next);          // overview tab
        Assert.DoesNotContain("By hour of day", next); // still in tabs view, from the cookie
    }

    [Fact]
    public async Task One_page_view_shows_everything()
    {
        var client = await SignedInAsync("main-user", MainPin);
        var html = await TextOf(await client.GetAsync("/dashboard?from=2026-09-01&to=2026-09-30&view=page"));
        Assert.Contains("Top tracks", html);
        Assert.Contains("By hour of day", html);
        Assert.Contains("Recently played", html);
    }

    [Fact]
    public async Task Unknown_tab_falls_back_to_overview()
    {
        var client = await SignedInAsync("main-user", MainPin);
        Assert.Contains("Top tracks", await TextOf(await client.GetAsync("/dashboard?view=tabs&tab=nope")));
    }

    [Fact]
    public async Task A_user_with_no_plays_sees_empty_states()
    {
        var client = await SignedInAsync("quiet-user", QuietPin);
        var html = await TextOf(await client.GetAsync("/dashboard?range=all"));
        Assert.Contains("No plays in this range.", html);
        Assert.Contains("No plays yet.", html);
        Assert.Contains("<b>0</b>", html);
    }

    [Fact]
    public async Task Each_person_sees_only_their_own_stats()
    {
        var client = await SignedInAsync("fresh-user", FreshPin);
        var html = await TextOf(await client.GetAsync("/dashboard?from=2026-09-01&to=2026-09-30"));
        Assert.Contains("Fresh Song", html);
        Assert.DoesNotContain("Full Batch Song", html);
    }
}
