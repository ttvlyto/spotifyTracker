using SpotifyTracker.Domain;

namespace SpotifyTracker.Tests.Domain;

public class CursorTests
{
    [Fact]
    public void Round_trips_utc_instants_exactly()
    {
        var at = new DateTime(2026, 9, 20, 18, 15, 0, DateTimeKind.Utc).AddTicks(1230);
        var text = Cursor.Format(at);
        Assert.Equal("2026-09-20T18:15:00.0001230Z", text);
        var back = Cursor.Parse(text);
        Assert.Equal(at, back);
        Assert.Equal(DateTimeKind.Utc, back!.Value.Kind);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("yesterday")]
    [InlineData("2026-09-20T18:15:00")]        // no zone
    [InlineData("2026-09-20T18:15:00+02:00")]  // not UTC
    public void Anything_else_is_ignored(string? text) => Assert.Null(Cursor.Parse(text));
}
