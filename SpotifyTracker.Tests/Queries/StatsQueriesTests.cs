using SpotifyTracker.Domain;
using SpotifyTracker.Queries;
using SpotifyTracker.Tests.Fixtures;

namespace SpotifyTracker.Tests.Queries;

[Collection(DbCollection.Name)]
public class StatsQueriesTests(PostgresFixture pg)
{
    private static readonly TimeZoneInfo La = TimeZoneInfo.FindSystemTimeZoneById("America/Los_Angeles");
    private static readonly TimeRange September = TimeRange.Month(2026, 9, La);
    private StatsQueries Stats => new(pg.Db);

    [Fact]
    public async Task Summary_counts_plays_tracks_primary_artists_and_listening_time()
    {
        var s = await Stats.GetSummaryAsync(Seed.MainUserId, September);
        Assert.Equal(55, s.Plays);
        Assert.Equal(5, s.DistinctTracks);
        Assert.Equal(2, s.DistinctArtists);
        Assert.Equal(10_055_000, s.ListeningMs);
    }

    [Fact]
    public async Task A_play_exactly_on_a_range_boundary_counts_once()
    {
        // main-user has a play at 2026-09-20 18:15:00Z: the start is inclusive, the end exclusive.
        var before = await Stats.GetSummaryAsync(Seed.MainUserId, new TimeRange(Utc(18, 0), Utc(18, 15)));
        var after = await Stats.GetSummaryAsync(Seed.MainUserId, new TimeRange(Utc(18, 15), Utc(18, 30)));
        Assert.Equal(3, before.Plays);
        Assert.Equal(1, after.Plays);
    }

    private static DateTime Utc(int hour, int minute) => new(2026, 9, 20, hour, minute, 0, DateTimeKind.Utc);

    [Fact]
    public void IanaId_maps_windows_ids_and_keeps_iana_ones()
    {
        Assert.Equal("America/Los_Angeles", StatsQueries.IanaId(TimeZoneInfo.FindSystemTimeZoneById("Pacific Standard Time")));
        Assert.Equal("America/Los_Angeles", StatsQueries.IanaId(La));
    }

    [Fact]
    public async Task Top_tracks_rank_by_plays_then_listening_time()
    {
        var top = await Stats.GetTopTracksAsync(Seed.MainUserId, September, 10);
        Assert.Equal(new[] { "t_full", "t_feat", "t_duo", "t_noprimary", "t_noalbum" }, top.Select(t => t.Id));
        Assert.Equal(51, top[0].Plays);
        Assert.Equal("Primary Artist", top[0].Detail);
        Assert.Equal("Duo A", top.Single(t => t.Id == "t_duo").Detail);
        Assert.Null(top.Single(t => t.Id == "t_noprimary").Detail);
    }

    [Fact]
    public async Task Top_artists_count_primary_artists_only()
    {
        var top = await Stats.GetTopArtistsAsync(Seed.MainUserId, September, 10);
        Assert.Equal(new[] { ("Primary Artist", 53), ("Duo A", 1) }, top.Select(a => (a.Name, a.Plays)));
    }

    [Fact]
    public async Task Top_albums_skip_tracks_without_an_album()
    {
        var album = Assert.Single(await Stats.GetTopAlbumsAsync(Seed.MainUserId, September, 10));
        Assert.Equal("Main Album", album.Name);
        Assert.Equal(54, album.Plays);
        Assert.Equal("Primary Artist", album.Detail);
    }

    [Fact]
    public async Task Limit_is_applied() =>
        Assert.Equal(2, (await Stats.GetTopTracksAsync(Seed.MainUserId, September, 2)).Count);

    [Fact]
    public async Task By_hour_groups_in_local_time_and_zero_fills()
    {
        var hours = await Stats.GetByHourAsync(Seed.MainUserId, September, La);
        Assert.Equal(Enumerable.Range(0, 24), hours.Select(h => h.Key));
        var nonZero = hours.Where(h => h.Plays > 0).Select(h => (h.Key, h.Plays));
        Assert.Equal(new[] { (0, 1), (11, 4), (17, 15), (18, 15), (19, 15), (20, 4), (23, 1) }, nonZero);
    }

    [Fact]
    public async Task By_weekday_groups_in_local_time_iso_numbered()
    {
        var days = await Stats.GetByWeekdayAsync(Seed.MainUserId, September, La);
        Assert.Equal(Enumerable.Range(1, 7), days.Select(d => d.Key));
        Assert.Equal(new[] { 0, 0, 0, 1, 50, 0, 4 }, days.Select(d => d.Plays));
    }

    [Fact]
    public async Task Range_end_is_exclusive_at_local_midnight()
    {
        // Sep 1–10 local ends at Sep 11 00:00 PDT: the 23:30 play is in, the 00:30 play is out.
        var range = TimeRange.LocalDates(new DateOnly(2026, 9, 1), new DateOnly(2026, 9, 10), La);
        Assert.Equal(50, (await Stats.GetSummaryAsync(Seed.MainUserId, range)).Plays);
    }

    [Fact]
    public async Task Stats_are_per_user()
    {
        var fresh = await Stats.GetTopTracksAsync(Seed.FreshUserId, September, 10);
        Assert.Equal(new[] { "t_fresh" }, fresh.Select(t => t.Id));
        Assert.DoesNotContain(await Stats.GetTopTracksAsync(Seed.MainUserId, September, 10), t => t.Id == "t_fresh");
    }

    [Fact]
    public async Task A_user_with_no_plays_gets_zeros_and_empty_lists()
    {
        var all = TimeRange.LocalDates(new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31), La);
        var s = await Stats.GetSummaryAsync(Seed.QuietUserId, all);
        Assert.Equal((0, 0, 0, 0L), (s.Plays, s.DistinctTracks, s.DistinctArtists, s.ListeningMs));
        Assert.Empty(await Stats.GetTopTracksAsync(Seed.QuietUserId, all, 10));
        Assert.All(await Stats.GetByHourAsync(Seed.QuietUserId, all, La), h => Assert.Equal(0, h.Plays));
    }

    [Fact]
    public async Task First_play_is_the_earliest_play()
    {
        Assert.Equal(new DateTime(2026, 8, 20, 10, 0, 0, DateTimeKind.Utc), await Stats.GetFirstPlayAtAsync(Seed.MainUserId));
        Assert.Null(await Stats.GetFirstPlayAtAsync(Seed.QuietUserId));
    }
}
