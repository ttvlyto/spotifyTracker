using Microsoft.Extensions.Logging.Abstractions;
using SpotifyTracker.Services;

namespace SpotifyTracker.Tests.Services;

public class UserContextTests
{
    [Fact]
    public void Valid_iana_timezone_is_used() =>
        Assert.Equal("Asia/Tokyo", UserContext.ResolveTimeZone("Asia/Tokyo", NullLogger.Instance).Id);

    [Theory]
    [InlineData("Mars/Olympus_Mons")]
    [InlineData("")]
    [InlineData(null)]
    public void Invalid_timezone_falls_back_to_los_angeles(string? id) =>
        Assert.Equal(UserContext.FallbackTimeZoneId, UserContext.ResolveTimeZone(id, NullLogger.Instance).Id);

    [Fact]
    public void Conversion_uses_the_given_zone_not_the_servers()
    {
        // Tokyo has no DST and is unlikely to be the machine's zone, so ToLocalTime() can't pass this.
        var tokyo = TimeZoneInfo.FindSystemTimeZoneById("Asia/Tokyo");
        var local = UserContext.ConvertToLocal(new DateTime(2026, 10, 3, 2, 40, 0, DateTimeKind.Utc), tokyo);
        Assert.Equal(new DateTime(2026, 10, 3, 11, 40, 0), local);
    }

    [Fact]
    public void Conversion_rejects_non_utc_input()
    {
        var tokyo = TimeZoneInfo.FindSystemTimeZoneById("Asia/Tokyo");
        Assert.Throws<ArgumentException>(() =>
            UserContext.ConvertToLocal(new DateTime(2026, 10, 3, 2, 40, 0, DateTimeKind.Unspecified), tokyo));
    }
}
