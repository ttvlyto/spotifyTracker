using SpotifyTracker.Domain;
using SpotifyTracker.Queries;
using SpotifyTracker.Tests.Fixtures;

namespace SpotifyTracker.Tests.Queries;

[Collection(DbCollection.Name)]
public class PlayQueriesTests(PostgresFixture pg)
{
    private static readonly TimeZoneInfo La = TimeZoneInfo.FindSystemTimeZoneById("America/Los_Angeles");
    private PlayQueries Plays => new(pg.Db);

    [Fact]
    public async Task Recent_plays_are_newest_first_and_only_for_the_given_user()
    {
        var plays = await Plays.GetRecentPlaysAsync(Seed.MainUserId, 500);

        Assert.Equal(Seed.MainPlayCount, plays.Count);
        Assert.Equal(plays.Select(p => p.PlayedAtUtc).OrderDescending(), plays.Select(p => p.PlayedAtUtc));
        // The disabled user's play (2026-09-21 12:00 UTC) is the newest in the table.
        Assert.DoesNotContain(plays, p => p.PlayedAtUtc == new DateTime(2026, 9, 21, 12, 0, 0, DateTimeKind.Utc));
    }

    [Fact]
    public async Task Newest_play_has_primary_artist_album_duration_and_utc_time()
    {
        var newest = (await Plays.GetRecentPlaysAsync(Seed.MainUserId, 1)).Single();

        Assert.Equal("t_feat", newest.TrackId);
        Assert.Equal("Feature Song", newest.Track);
        Assert.Equal("ar_main", newest.ArtistId);
        Assert.Equal("Primary Artist", newest.Artist); // not the featured artist
        Assert.Equal("Main Album", newest.Album);
        Assert.Equal(245000, newest.DurationMs);
        Assert.Equal("album", newest.ContextType);
        Assert.Equal("spotify:album:al_main", newest.ContextUri);
        Assert.Equal(new DateTime(2026, 9, 20, 18, 15, 0, DateTimeKind.Utc), newest.PlayedAtUtc);
        Assert.Equal(DateTimeKind.Utc, newest.PlayedAtUtc.Kind);
        Assert.Equal("al_main", newest.AlbumId);
    }

    [Fact]
    public async Task Limit_is_respected()
    {
        var plays = await Plays.GetRecentPlaysAsync(Seed.MainUserId, 3);
        Assert.Equal(new[] { "t_feat", "t_duo", "t_noprimary" }, plays.Select(p => p.TrackId));
    }

    [Fact]
    public async Task Default_limit_is_50() =>
        Assert.Equal(50, (await Plays.GetRecentPlaysAsync(Seed.MainUserId)).Count);

    [Fact]
    public async Task Zero_limit_is_clamped_to_one() =>
        Assert.Single(await Plays.GetRecentPlaysAsync(Seed.MainUserId, 0));

    [Fact]
    public async Task Track_without_album_has_null_album()
    {
        var play = (await Plays.GetRecentPlaysAsync(Seed.MainUserId, 10)).Single(p => p.TrackId == "t_noalbum");
        Assert.Null(play.Album);
        Assert.Equal("Primary Artist", play.Artist);
    }

    [Fact]
    public async Task Track_without_primary_artist_still_appears_with_null_artist()
    {
        var play = (await Plays.GetRecentPlaysAsync(Seed.MainUserId, 10)).Single(p => p.TrackId == "t_noprimary");
        Assert.Null(play.ArtistId);
        Assert.Null(play.Artist);
    }

    [Fact]
    public async Task Track_with_two_primary_artists_gives_one_row_per_play()
    {
        var duo = (await Plays.GetRecentPlaysAsync(Seed.MainUserId, 10)).Where(p => p.TrackId == "t_duo").ToList();
        var play = Assert.Single(duo);
        Assert.Equal("ar_a", play.ArtistId); // lowest artist id wins, deterministically
    }

    [Fact]
    public async Task Unknown_user_has_no_plays() =>
        Assert.Empty(await Plays.GetRecentPlaysAsync(Guid.NewGuid()));

    [Fact]
    public async Task Only_a_full_50_play_poll_counts_as_a_possible_gap()
    {
        var gap = Assert.Single(await Plays.GetPossibleGapsAsync(Seed.MainUserId));
        Assert.Equal(new DateTime(2026, 9, 1, 0, 0, 0, DateTimeKind.Utc), gap.BeforeUtc);
        Assert.Equal(new DateTime(2026, 9, 1, 4, 0, 0, DateTimeKind.Utc), gap.DetectedAtUtc);
        Assert.Equal(DateTimeKind.Utc, gap.BeforeUtc.Kind);
    }

    [Fact]
    public async Task Gap_range_filters_on_local_dates()
    {
        // 2026-09-01 00:00 UTC is 2026-08-31 17:00 in Los Angeles.
        var aug31 = TimeRange.LocalDates(new DateOnly(2026, 8, 31), new DateOnly(2026, 8, 31), La);
        var september = TimeRange.Month(2026, 9, La);

        Assert.Single(await Plays.GetPossibleGapsAsync(Seed.MainUserId, aug31));
        Assert.Empty(await Plays.GetPossibleGapsAsync(Seed.MainUserId, september));
    }

    [Fact]
    public async Task Gaps_are_per_user() =>
        Assert.Empty(await Plays.GetPossibleGapsAsync(Seed.DisabledUserId));

    [Fact]
    public async Task A_new_users_full_first_poll_is_not_a_gap() =>
        Assert.Empty(await Plays.GetPossibleGapsAsync(Seed.FreshUserId));

    [Fact]
    public async Task A_new_users_full_first_poll_is_not_a_gap_within_a_range() =>
        Assert.Empty(await Plays.GetPossibleGapsAsync(Seed.FreshUserId, TimeRange.Month(2026, 9, La)));

    [Fact]
    public async Task A_user_with_no_plays_has_no_gaps() =>
        Assert.Empty(await Plays.GetPossibleGapsAsync(Seed.QuietUserId));
}
