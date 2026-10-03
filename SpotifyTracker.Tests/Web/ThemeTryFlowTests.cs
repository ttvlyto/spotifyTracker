using System.Text.RegularExpressions;
using SpotifyTracker.Tests.Fixtures;

namespace SpotifyTracker.Tests.Web;

[Collection(DbCollection.Name)]
public class ThemeTryFlowTests(PostgresFixture pg) : AppTestBase(pg)
{
    private async Task<HttpClient> SignedInAsync()
    {
        var client = NewClient();
        Assert.Equal("/dashboard", RedirectPath(await LoginAsync(client, "main-user", MainPin)));
        return client;
    }

    // The style attribute of the preview panel itself (App.razor's site-wide :root style also carries --surface).
    private static string PreviewStyle(string raw)
    {
        var tag = Regex.Match(raw, "<div[^>]*id=\"theme-preview\"[^>]*>");
        Assert.True(tag.Success, "preview panel not found");
        var style = Regex.Match(tag.Value, "style=\"([^\"]*)\"");
        Assert.True(style.Success, "preview panel has no style attribute");
        return style.Groups[1].Value;
    }

    [Fact]
    public async Task Playground_requires_sign_in() =>
        Assert.StartsWith("/profiles", RedirectPath(await NewClient().GetAsync("/themes/try")));

    [Fact]
    public async Task Query_colors_drive_the_preview_and_the_json()
    {
        var client = await SignedInAsync();
        var response = await client.GetAsync("/themes/try?surface=%23000000&name=Night%20Owl");
        var raw = await response.Content.ReadAsStringAsync();
        Assert.Contains("--surface:#000000", raw);
        Assert.Contains("--surface:#000000", PreviewStyle(raw));

        var text = await TextOf(response);
        Assert.Contains("\"Surface\": \"#000000\"", text);
        Assert.Contains("\"Id\": \"night-owl\"", text);
    }

    [Fact]
    public async Task Non_hex_values_never_reach_the_style()
    {
        var client = await SignedInAsync();
        var raw = await (await client.GetAsync("/themes/try?surface=javascript:alert(1)")).Content.ReadAsStringAsync();
        // The query string itself appears in the theme picker's returnUrl; only the style value matters here.
        Assert.DoesNotContain("--surface:javascript", raw);
        Assert.Contains("--surface:#1e1e2e", raw);
        var style = PreviewStyle(raw);
        Assert.Contains("--surface:#1e1e2e", style);
        Assert.DoesNotContain("javascript", style);
        Assert.DoesNotContain("\"Surface\": \"javascript", await TextOf(await client.GetAsync("/themes/try?surface=javascript:alert(1)")));
    }

    [Fact]
    public async Task Playground_shows_the_sample_dashboard_pieces()
    {
        var client = await SignedInAsync();
        var html = await TextOf(await client.GetAsync("/themes/try"));
        Assert.Contains("Top tracks", html);
        Assert.Contains("Peak:", html);
        Assert.Contains("Wrong PIN.", html);
        Assert.Contains("Send this to the owner", html);
    }
}
