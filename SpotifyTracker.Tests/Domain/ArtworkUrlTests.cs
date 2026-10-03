using SpotifyTracker.Domain;

namespace SpotifyTracker.Tests.Domain;

public class ArtworkUrlTests
{
    [Fact]
    public void Https_urls_are_kept() =>
        Assert.Equal("https://i.scdn.co/image/abc", ArtworkUrl.Safe("https://i.scdn.co/image/abc"));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("http://insecure.example/x")]
    [InlineData("javascript:alert(1)")]
    [InlineData("/relative/path.png")]
    [InlineData("data:image/png;base64,AAAA")]
    public void Anything_else_is_dropped(string? url) => Assert.Null(ArtworkUrl.Safe(url));
}
