using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;
using SpotifyTracker.Auth;
using SpotifyTracker.Tests.Fixtures;

namespace SpotifyTracker.Tests.Web;

public abstract partial class AppTestBase : IDisposable
{
    protected const string MainPin = "1234";
    protected const string FreshPin = "5678";
    protected const string QuietPin = "2468";

    // main/fresh/quiet are real profiles; the rest must stay hidden.
    protected static readonly IReadOnlyDictionary<string, string?> TestProfiles = new Dictionary<string, string?>
    {
        ["Profiles:main-user:PinHash"] = PinHasher.Hash(MainPin),
        ["Profiles:fresh-user:PinHash"] = PinHasher.Hash(FreshPin),
        ["Profiles:quiet-user:PinHash"] = PinHasher.Hash(QuietPin),
        ["Profiles:disabled-user:PinHash"] = "",            // blank
        ["Profiles:ghost-user:PinHash"] = PinHasher.Hash("1111"), // no DB row
    };

    protected readonly AppFactory Factory;

    protected readonly string ConnectionString;

    protected AppTestBase(PostgresFixture pg)
    {
        ConnectionString = pg.AppConnectionString;
        Factory = new AppFactory(ConnectionString, TestProfiles);
    }

    public void Dispose() => Factory.Dispose();

    protected HttpClient NewClient() =>
        Factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    // Response body with HTML entities decoded (Blazor encodes non-ASCII such as "—" and "–").
    protected static async Task<string> TextOf(HttpResponseMessage response) =>
        WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());

    protected static string RedirectPath(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var location = response.Headers.Location ?? throw new InvalidOperationException("No Location header");
        if (!location.IsAbsoluteUri) return location.OriginalString;
        Assert.Equal("localhost", location.Host);
        return location.PathAndQuery;
    }

    // All hidden inputs in the page (antiforgery token, Blazor's _handler), decoded.
    protected static Dictionary<string, string> HiddenFields(string rawHtml)
    {
        var fields = new Dictionary<string, string>();
        foreach (Match input in HiddenInput().Matches(rawHtml))
        {
            var name = NameAttr().Match(input.Value);
            var value = ValueAttr().Match(input.Value);
            if (name.Success)
                fields[WebUtility.HtmlDecode(name.Groups[1].Value)] = WebUtility.HtmlDecode(value.Success ? value.Groups[1].Value : "");
        }
        return fields;
    }

    protected static async Task<HttpResponseMessage> LoginAsync(HttpClient client, string spotifyId, string pin, string? returnUrl = null)
    {
        var url = $"/profiles/{spotifyId}" + (returnUrl is null ? "" : $"?returnUrl={Uri.EscapeDataString(returnUrl)}");
        var form = await client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, form.StatusCode);
        var fields = HiddenFields(await form.Content.ReadAsStringAsync());
        fields["Pin"] = pin;
        return await client.PostAsync(url, new FormUrlEncodedContent(fields));
    }

    [GeneratedRegex("<input\\b[^>]*\\btype=\"hidden\"[^>]*>")]
    private static partial Regex HiddenInput();

    [GeneratedRegex("\\bname=\"([^\"]*)\"")]
    private static partial Regex NameAttr();

    [GeneratedRegex("\\bvalue=\"([^\"]*)\"")]
    private static partial Regex ValueAttr();
}
