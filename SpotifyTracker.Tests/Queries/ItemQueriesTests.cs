using SpotifyTracker.Domain;
using SpotifyTracker.Models;
using SpotifyTracker.Queries;
using SpotifyTracker.Tests.Fixtures;

namespace SpotifyTracker.Tests.Queries;

[Collection(DbCollection.Name)]
public class ItemQueriesTests(PostgresFixture pg)
{
    private static readonly TimeZoneInfo La = TimeZoneInfo.FindSystemTimeZoneById("America/Los_Angeles");
    private static readonly DateTime NowUtc = new(2026, 10, 3, 2, 40, 0, DateTimeKind.Utc); // Oct 2 local
    private ItemQueries Items => new(pg.Db);

    private static DateTime Utc(int mo, int d, int h, int mi = 0) => new(2026, mo, d, h, mi, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(ItemKind.Track, "t_full", 104, 18_720_000L, 8, 20, 10, 0, 9, 11, 7, 30)]
    [InlineData(ItemKind.Artist, "ar_main", 106, 19_165_000L, 8, 20, 10, 0, 9, 20, 18, 15)]
    [InlineData(ItemKind.Album, "al_main", 107, 19_395_000L, 8, 20, 10, 0, 9, 20, 18, 15)]
    public async Task Totals_and_first_last_play(ItemKind kind, string id, int plays, long ms,
        int fm, int fd, int fh, int fmi, int lm, int ld, int lh, int lmi)
    {
        var s = await Items.GetStatsAsync(Seed.MainUserId, new ItemRef(kind, id));
        Assert.Equal((plays, ms), (s.Plays, s.ListeningMs));
        Assert.Equal(Utc(fm, fd, fh, fmi), s.FirstPlayedUtc);
        Assert.Equal(Utc(lm, ld, lh, lmi), s.LastPlayedUtc);
    }

    [Fact]
    public async Task Unplayed_and_featured_only_artists_have_no_plays()
    {
        foreach (var id in new[] { "ar_unplayed", "ar_feat" })
        {
            var s = await Items.GetStatsAsync(Seed.MainUserId, new ItemRef(ItemKind.Artist, id));
            Assert.Equal(0, s.Plays);
            Assert.Null(s.FirstPlayedUtc);
        }
    }

    [Fact]
    public async Task Totals_are_per_user() =>
        Assert.Equal(0, (await Items.GetStatsAsync(Seed.FreshUserId, new ItemRef(ItemKind.Track, "t_full"))).Plays);

    [Fact]
    public async Task By_month_groups_in_local_time_through_the_current_month()
    {
        // The 50 plays on Aug 31 local are Sep 1 in UTC: local grouping puts them in August.
        var months = await Items.GetOverTimeAsync(Seed.MainUserId, new ItemRef(ItemKind.Track, "t_full"), Granularity.Month, La, NowUtc);
        Assert.Equal(new[] { new DateOnly(2026, 8, 1), new DateOnly(2026, 9, 1), new DateOnly(2026, 10, 1) }, months.Select(m => m.Start));
        Assert.Equal(new[] { 53, 51, 0 }, months.Select(m => m.Plays));
    }

    [Fact]
    public async Task By_week_starts_on_monday_and_zero_fills()
    {
        var weeks = await Items.GetOverTimeAsync(Seed.MainUserId, new ItemRef(ItemKind.Track, "t_full"), Granularity.Week, La, NowUtc);
        Assert.Equal(new DateOnly(2026, 8, 17), weeks[0].Start);
        Assert.Equal(new DateOnly(2026, 9, 28), weeks[^1].Start);
        Assert.Equal(new[] { 3, 0, 99, 2, 0, 0, 0 }, weeks.Select(w => w.Plays));
    }

    [Fact]
    public async Task Unplayed_items_have_no_buckets() =>
        Assert.Empty(await Items.GetOverTimeAsync(Seed.MainUserId, new ItemRef(ItemKind.Artist, "ar_unplayed"), Granularity.Month, La, NowUtc));

    [Fact]
    public async Task Top_tracks_of_an_artist_and_an_album()
    {
        var artist = await Items.GetTopTracksForAsync(Seed.MainUserId, new ItemRef(ItemKind.Artist, "ar_main"), 10);
        Assert.Equal(new[] { "t_full", "t_feat", "t_noalbum" }, artist.Select(t => t.Id));
        Assert.Equal(104, artist[0].Plays);

        var album = await Items.GetTopTracksForAsync(Seed.MainUserId, new ItemRef(ItemKind.Album, "al_main"), 10);
        Assert.Equal(new[] { "t_full", "t_feat", "t_duo", "t_noprimary" }, album.Select(t => t.Id));
    }
}
