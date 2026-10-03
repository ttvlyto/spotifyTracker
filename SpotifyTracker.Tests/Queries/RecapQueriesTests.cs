using SpotifyTracker.Domain;
using SpotifyTracker.Models;
using SpotifyTracker.Queries;
using SpotifyTracker.Tests.Fixtures;

namespace SpotifyTracker.Tests.Queries;

[Collection(DbCollection.Name)]
public class RecapQueriesTests(PostgresFixture pg)
{
    private static readonly TimeZoneInfo La = TimeZoneInfo.FindSystemTimeZoneById("America/Los_Angeles");
    private RecapQueries Recap => new(pg.Db);

    private static TimeRange Local(int m1, int d1, int m2, int d2) =>
        TimeRange.LocalDates(new DateOnly(2026, m1, d1), new DateOnly(2026, m2, d2), La);

    private static readonly TimeRange Sep = Local(9, 1, 9, 30);
    private static readonly TimeRange Aug = Local(8, 1, 8, 31);
    private static readonly TimeRange July = Local(7, 1, 7, 31);
    private static readonly TimeRange All = Local(8, 1, 10, 2);

    private static DateOnly D(int m, int d) => new(2026, m, d);

    [Fact]
    public async Task Biggest_day_is_the_local_day_with_the_most_listening()
    {
        Assert.Equal(new DayTotal(D(9, 4), 49, 8_820_000), await Recap.GetBiggestDayAsync(Seed.MainUserId, Sep, La));
        Assert.Equal(new DayTotal(D(8, 31), 50, 9_000_000), await Recap.GetBiggestDayAsync(Seed.MainUserId, All, La));
    }

    [Fact]
    public async Task Biggest_day_is_null_without_plays_and_per_user()
    {
        Assert.Null(await Recap.GetBiggestDayAsync(Seed.MainUserId, July, La));
        Assert.Equal(new DayTotal(D(9, 24), 50, 9_500_000), await Recap.GetBiggestDayAsync(Seed.FreshUserId, Sep, La));
    }

    [Fact]
    public async Task Play_days_are_distinct_local_days_ascending_for_this_user_only()
    {
        // 23:30 Sep 10 and 00:30 Sep 11 local are separate days; the disabled user's Sep 21 play never appears.
        Assert.Equal(new[] { D(8, 20), D(8, 31), D(9, 4), D(9, 10), D(9, 11), D(9, 20) },
            await Recap.GetPlayDaysAsync(Seed.MainUserId, All, La));
    }

    [Fact]
    public async Task New_artists_are_primary_artists_first_played_in_the_range()
    {
        var sep = await Recap.GetNewArtistsAsync(Seed.MainUserId, Sep);
        Assert.Equal(new[] { ("ar_a", "Duo A", 1, 220_000L) }, sep.Select(a => (a.Id, a.Name, a.Plays, a.ListeningMs)));

        var aug = await Recap.GetNewArtistsAsync(Seed.MainUserId, Aug);
        Assert.Equal(new[] { ("ar_main", 53, 9_540_000L) }, aug.Select(a => (a.Id, a.Plays, a.ListeningMs)));

        Assert.Empty(await Recap.GetNewArtistsAsync(Seed.MainUserId, July));
    }

    [Fact]
    public async Task New_artists_are_judged_by_this_users_own_first_play()
    {
        // ar_main is old for main-user but new for fresh-user.
        var fresh = await Recap.GetNewArtistsAsync(Seed.FreshUserId, Sep);
        Assert.Equal(new[] { ("ar_main", 50) }, fresh.Select(a => (a.Id, a.Plays)));
    }

    [Fact]
    public async Task On_repeat_is_the_most_plays_of_one_track_on_one_local_day()
    {
        var sep = (await Recap.GetOnRepeatAsync(Seed.MainUserId, Sep, La))!;
        Assert.Equal(("t_full", "Full Batch Song", "Primary Artist", 49, D(9, 4)),
            (sep.Track.Id, sep.Track.Name, sep.Track.Detail, sep.Track.Plays, sep.Day));

        var all = (await Recap.GetOnRepeatAsync(Seed.MainUserId, All, La))!;
        Assert.Equal((50, D(8, 31)), (all.Track.Plays, all.Day));

        Assert.Null(await Recap.GetOnRepeatAsync(Seed.MainUserId, July, La));
    }

    [Fact]
    public async Task Distinct_albums_ignore_tracks_without_an_album()
    {
        Assert.Equal(1, await Recap.GetDistinctAlbumsAsync(Seed.MainUserId, Sep)); // t_noalbum has none
        Assert.Equal(0, await Recap.GetDistinctAlbumsAsync(Seed.MainUserId, July));
    }
}
