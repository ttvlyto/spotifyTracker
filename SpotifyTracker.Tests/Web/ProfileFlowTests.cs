using System.Net;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SpotifyTracker.Auth;
using SpotifyTracker.Tests.Fixtures;

namespace SpotifyTracker.Tests.Web;

[Collection(DbCollection.Name)]
public class ProfileFlowTests(PostgresFixture pg) : AppTestBase(pg)
{
    [Fact]
    public async Task Anonymous_dashboard_redirects_to_the_picker_and_keeps_the_return_url()
    {
        var client = NewClient();

        var path = RedirectPath(await client.GetAsync("/dashboard"));
        Assert.StartsWith("/profiles", path);

        var picker = await TextOf(await client.GetAsync(path));
        Assert.Contains("/profiles/main-user?returnUrl=%2Fdashboard", picker);
    }

    [Fact]
    public async Task Picker_lists_exactly_the_usable_profiles_sorted_by_name()
    {
        var html = await TextOf(await NewClient().GetAsync("/profiles"));

        var fresh = html.IndexOf("Fresh User", StringComparison.Ordinal);
        var main = html.IndexOf("Main User", StringComparison.Ordinal);
        var quiet = html.IndexOf(">quiet-user<", StringComparison.Ordinal); // no display name → spotify_id
        Assert.True(fresh >= 0 && main > fresh && quiet > main, "expected Fresh User, Main User, quiet-user in that order");
        Assert.DoesNotContain("Disabled User", html);
        Assert.DoesNotContain("ghost-user", html);
    }

    [Fact]
    public async Task Unknown_profile_redirects_to_the_picker() =>
        Assert.Equal("/profiles", RedirectPath(await NewClient().GetAsync("/profiles/nobody")));

    [Fact]
    public async Task Wrong_pin_is_rejected_and_nothing_is_signed_in()
    {
        var client = NewClient();

        var response = await LoginAsync(client, "main-user", "0000");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Wrong PIN.", await TextOf(response));
        Assert.StartsWith("/profiles", RedirectPath(await client.GetAsync("/dashboard")));
    }

    [Fact]
    public async Task Correct_pin_signs_in_and_goes_to_the_dashboard()
    {
        var client = NewClient();
        Assert.Equal("/dashboard", RedirectPath(await LoginAsync(client, "main-user", MainPin)));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/dashboard")).StatusCode);
    }

    [Fact]
    public async Task Pin_with_surrounding_spaces_signs_in() =>
        Assert.Equal("/dashboard", RedirectPath(await LoginAsync(NewClient(), "main-user", $" {MainPin} ")));

    [Fact]
    public async Task Badly_formed_pin_is_not_counted_toward_the_lockout()
    {
        var client = NewClient();
        for (var i = 0; i < 4; i++) await LoginAsync(client, "main-user", "0000");

        Assert.Contains("PIN is 4–8 digits.", await TextOf(await LoginAsync(client, "main-user", "12ab")));
        Assert.Equal("/dashboard", RedirectPath(await LoginAsync(client, "main-user", MainPin)));
    }

    [Fact]
    public async Task Five_wrong_pins_lock_that_profile_only()
    {
        var client = NewClient();
        for (var i = 0; i < 5; i++) await LoginAsync(client, "main-user", "0000");

        var locked = await LoginAsync(client, "main-user", MainPin);
        Assert.Equal(HttpStatusCode.OK, locked.StatusCode);
        Assert.Contains("Too many tries. Try again in 15 minutes.", await TextOf(locked));

        Assert.Equal("/dashboard", RedirectPath(await LoginAsync(NewClient(), "fresh-user", FreshPin)));
    }

    [Fact]
    public async Task Parallel_wrong_pins_count_exactly_five_failures()
    {
        var client = NewClient();
        var form = await client.GetAsync("/profiles/main-user");
        var fields = HiddenFields(await form.Content.ReadAsStringAsync());
        fields["Pin"] = "0000";

        var responses = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ =>
            client.PostAsync("/profiles/main-user", new FormUrlEncodedContent(new Dictionary<string, string>(fields)))));
        var bodies = await Task.WhenAll(responses.Select(TextOf));

        Assert.Equal(5, bodies.Count(b => b.Contains("Wrong PIN.")));
        Assert.Equal(5, bodies.Count(b => b.Contains("Too many tries.")));
        Assert.Contains("Too many tries.", await TextOf(await LoginAsync(client, "main-user", MainPin)));
    }

    [Fact]
    public async Task Each_person_sees_only_their_own_plays()
    {
        var main = NewClient();
        await LoginAsync(main, "main-user", MainPin);
        var mainPage = await TextOf(await main.GetAsync("/dashboard"));
        Assert.Contains("Signed in as Main User", mainPage);
        Assert.Contains("Feature Song", mainPage);
        Assert.DoesNotContain("Fresh Song", mainPage);

        var fresh = NewClient();
        await LoginAsync(fresh, "fresh-user", FreshPin);
        var freshPage = await TextOf(await fresh.GetAsync("/dashboard"));
        Assert.Contains("Signed in as Fresh User", freshPage);
        Assert.Contains("Fresh Song", freshPage);
        Assert.DoesNotContain("Feature Song", freshPage);
        Assert.DoesNotContain("Full Batch Song", freshPage);
    }

    [Fact]
    public async Task Missing_artist_or_album_renders_a_dash()
    {
        var client = NewClient();
        await LoginAsync(client, "main-user", MainPin);
        Assert.Contains("<td>—</td>", await TextOf(await client.GetAsync("/dashboard")));
    }

    [Fact]
    public async Task A_user_with_no_plays_sees_no_plays_yet()
    {
        var client = NewClient();
        await LoginAsync(client, "quiet-user", QuietPin);
        var page = await TextOf(await client.GetAsync("/dashboard"));
        Assert.Contains("Signed in as quiet-user", page);
        Assert.Contains("No plays yet.", page);
        Assert.Contains("Last synced: never", page);
    }

    [Fact]
    public async Task Failing_another_profiles_pin_keeps_you_signed_in_as_yourself()
    {
        var client = NewClient();
        await LoginAsync(client, "main-user", MainPin);
        await LoginAsync(client, "fresh-user", "0000");
        Assert.Contains("Signed in as Main User", await TextOf(await client.GetAsync("/dashboard")));
    }

    [Fact]
    public async Task Switch_profile_signs_out()
    {
        var client = NewClient();
        await LoginAsync(client, "main-user", MainPin);
        var dashboard = await client.GetAsync("/dashboard");
        var fields = HiddenFields(await dashboard.Content.ReadAsStringAsync());

        var logout = await client.PostAsync("/logout", new FormUrlEncodedContent(fields));

        Assert.Equal("/profiles", RedirectPath(logout));
        Assert.StartsWith("/profiles", RedirectPath(await client.GetAsync("/dashboard")));
    }

    [Fact]
    public async Task Logout_without_an_antiforgery_token_is_rejected()
    {
        var client = NewClient();
        await LoginAsync(client, "main-user", MainPin);
        var response = await client.PostAsync("/logout", new FormUrlEncodedContent(new Dictionary<string, string>()));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Removing_a_profiles_pin_signs_them_out_on_the_next_request()
    {
        var client = NewClient();
        await LoginAsync(client, "main-user", MainPin);

        Factory.Services.GetRequiredService<IConfiguration>()["Profiles:main-user:PinHash"] = "";

        Assert.StartsWith("/profiles", RedirectPath(await client.GetAsync("/dashboard")));
    }

    [Fact]
    public async Task Changing_a_profiles_pin_signs_out_existing_sessions()
    {
        var client = NewClient();
        Assert.Equal("/dashboard", RedirectPath(await LoginAsync(client, "main-user", MainPin)));

        // A new hash of the same PIN: re-hashing signs out every device.
        Factory.Services.GetRequiredService<IConfiguration>()["Profiles:main-user:PinHash"] = PinHasher.Hash(MainPin);

        Assert.StartsWith("/profiles", RedirectPath(await client.GetAsync("/dashboard")));
        Assert.Equal("/dashboard", RedirectPath(await LoginAsync(client, "main-user", MainPin)));
    }

    [Fact]
    public async Task Return_url_is_followed_only_when_local()
    {
        Assert.Equal("/", RedirectPath(await LoginAsync(NewClient(), "main-user", MainPin, returnUrl: "/")));
        Assert.Equal("/dashboard", RedirectPath(await LoginAsync(NewClient(), "main-user", MainPin, returnUrl: "https://evil.example/")));
        Assert.Equal("/dashboard", RedirectPath(await LoginAsync(NewClient(), "main-user", MainPin, returnUrl: "//evil.example/dashboard")));
        Assert.Equal("/dashboard", RedirectPath(await LoginAsync(NewClient(), "main-user", MainPin, returnUrl: "/\\evil.example")));
    }

    [Fact]
    public async Task Picker_reports_an_unreachable_database()
    {
        using var down = new AppFactory("Host=127.0.0.1;Port=1;Database=x;Username=x;Password=x;Timeout=3", TestProfiles);
        var html = await TextOf(await down.CreateClient().GetAsync("/profiles"));
        Assert.Contains("Can't reach the database right now. Try reloading.", html);
    }
}
