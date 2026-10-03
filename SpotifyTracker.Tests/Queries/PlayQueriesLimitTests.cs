using SpotifyTracker.Queries;

namespace SpotifyTracker.Tests.Queries;

public class PlayQueriesLimitTests
{
    [Theory]
    [InlineData(-5, 1)]
    [InlineData(0, 1)]
    [InlineData(1, 1)]
    [InlineData(50, 50)]
    [InlineData(500, 500)]
    [InlineData(501, 500)]
    [InlineData(int.MaxValue, 500)]
    public void ClampLimit_keeps_limit_between_1_and_500(int requested, int expected) =>
        Assert.Equal(expected, PlayQueries.ClampLimit(requested));
}
