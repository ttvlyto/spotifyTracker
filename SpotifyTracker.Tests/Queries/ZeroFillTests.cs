using SpotifyTracker.Models;
using SpotifyTracker.Queries;

namespace SpotifyTracker.Tests.Queries;

public class ZeroFillTests
{
    [Fact]
    public void Missing_keys_become_zero_buckets_in_key_order()
    {
        var filled = StatsQueries.ZeroFill([new Bucket { Key = 3, Plays = 2, ListeningMs = 9 }, new Bucket { Key = 1, Plays = 1 }], 1, 4);
        Assert.Equal(new[] { 1, 2, 3, 4 }, filled.Select(b => b.Key));
        Assert.Equal(new[] { 1, 0, 2, 0 }, filled.Select(b => b.Plays));
        Assert.Equal(9, filled[2].ListeningMs);
    }

    [Fact]
    public void No_rows_gives_all_zeros() =>
        Assert.All(StatsQueries.ZeroFill([], 0, 23), b => Assert.Equal(0, b.Plays));
}
