using SpotifyTracker.Auth;

namespace SpotifyTracker.Tests.Auth;

public class LocalUrlTests
{
    [Theory]
    [InlineData("/")]
    [InlineData("/dashboard")]
    [InlineData("/dashboard?x=1")]
    public void Local_paths_are_allowed(string url) => Assert.True(LocalUrl.IsLocal(url));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("dashboard")]
    [InlineData("//evil.example")]
    [InlineData("/\\evil.example")]
    [InlineData("https://evil.example/")]
    [InlineData("/\t/evil.example")]
    [InlineData("/\n/evil.example")]
    [InlineData("/\r/evil.example")]
    public void Anything_else_is_rejected(string? url) => Assert.False(LocalUrl.IsLocal(url));

    [Fact]
    public void OrDefault_falls_back_for_non_local_urls()
    {
        Assert.Equal("/dashboard", LocalUrl.OrDefault("https://evil.example/", "/dashboard"));
        Assert.Equal("/", LocalUrl.OrDefault("/", "/dashboard"));
    }
}
