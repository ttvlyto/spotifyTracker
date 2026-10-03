using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using SpotifyTracker.Tests.Fixtures;

namespace SpotifyTracker.Tests.Web;

[Collection(DbCollection.Name)]
public class ThemeFlowTests(PostgresFixture pg) : AppTestBase(pg)
{
    private static async Task<HttpResponseMessage> PostThemeAsync(HttpClient client, string id, bool withToken = true, string returnUrl = "/profiles")
    {
        var page = await client.GetAsync("/profiles");
        var fields = withToken ? HiddenFields(await page.Content.ReadAsStringAsync()) : new Dictionary<string, string>();
        fields["id"] = id;
        fields["returnUrl"] = returnUrl;
        return await client.PostAsync("/theme", new FormUrlEncodedContent(fields));
    }

    [Fact]
    public async Task Pages_use_the_default_mocha_theme()
    {
        var html = await (await NewClient().GetAsync("/profiles")).Content.ReadAsStringAsync();
        Assert.Contains("--surface:#1e1e2e", html);
        Assert.Contains("Catppuccin Latte", html); // offered in the picker
        Assert.Contains("data-bs-theme=\"dark\"", html);
    }

    [Fact]
    public async Task Picking_a_theme_is_remembered_and_applied()
    {
        var client = NewClient();
        Assert.Equal("/profiles", RedirectPath(await PostThemeAsync(client, "catppuccin-latte")));

        var html = await (await client.GetAsync("/profiles")).Content.ReadAsStringAsync();
        Assert.Contains("--surface:#eff1f5", html);
        Assert.DoesNotContain("--surface:#1e1e2e", html);
        Assert.Contains("data-bs-theme=\"light\"", html);
    }

    [Fact]
    public async Task Theme_post_with_a_non_local_return_url_redirects_home() =>
        Assert.Equal("/", RedirectPath(await PostThemeAsync(NewClient(), "catppuccin-latte", returnUrl: "//evil.example")));

    [Fact]
    public async Task Unknown_theme_is_rejected() =>
        Assert.Equal(HttpStatusCode.BadRequest, (await PostThemeAsync(NewClient(), "nope")).StatusCode);

    [Fact]
    public async Task Theme_post_without_an_antiforgery_token_is_rejected() =>
        Assert.Equal(HttpStatusCode.BadRequest, (await PostThemeAsync(NewClient(), "catppuccin-latte", withToken: false)).StatusCode);

    [Fact]
    public async Task A_forged_theme_cookie_falls_back_to_the_default()
    {
        var client = Factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = false });
        var request = new HttpRequestMessage(HttpMethod.Get, "/profiles");
        request.Headers.Add("Cookie", "stv-theme=forged-value");
        var html = await (await client.SendAsync(request)).Content.ReadAsStringAsync();
        Assert.Contains("--surface:#1e1e2e", html);
        Assert.DoesNotContain("forged-value", html);
    }

    [Fact]
    public async Task A_broken_theme_in_configuration_is_hidden_from_the_picker()
    {
        var settings = new Dictionary<string, string?>(TestProfiles)
        {
            ["Themes:List:5:Id"] = "broken-theme",
            ["Themes:List:5:Name"] = "Broken Theme",
            ["Themes:List:5:Colors:Surface"] = "not-a-color",
        };
        using var factory = new AppFactory(ConnectionString, settings);
        var html = await (await factory.CreateClient().GetAsync("/profiles")).Content.ReadAsStringAsync();
        Assert.DoesNotContain("Broken Theme", html);
        Assert.Contains("Catppuccin Mocha", html);
        Assert.Contains("Catppuccin Latte", html);
    }
}
