using SpotifyTracker.Models;
using SpotifyTracker.Queries;
using SpotifyTracker.Services.Recap.Cards;
using SpotifyTracker.Tests.Fixtures;

namespace SpotifyTracker.Tests.Services;

[Collection(DbCollection.Name)]
public class RecapCardsOneTests(PostgresFixture pg)
{
    private StatsQueries Stats => new(pg.Db);
    private CatalogQueries Catalog => new(pg.Db);

    private Task<SpotifyTracker.Services.Recap.RecapContext> Sep() =>
        RecapTestContext.ForAsync(pg, Seed.MainUserId, from: "2026-09-01", to: "2026-09-30");

    [Fact]
    public async Task Total_time_comes_from_the_summary()
    {
        var m = (await new TotalTimeCard().LoadModelAsync(await Sep(), default))!;
        Assert.Equal((10_055_000L, 55), (m.ListeningMs, m.Plays));
        Assert.Null(m.DaysOfMusic);
    }

    [Fact]
    public async Task Compared_measures_listening_against_the_earlier_period()
    {
        var ctx = await RecapTestContext.ForAsync(pg, Seed.MainUserId, from: "2026-09-11", to: "2026-09-20");
        var m = (await new ComparedCard(Stats).LoadModelAsync(ctx, default))!;
        Assert.Equal((1_055_000L, 9_000_000L), (m.ListeningMs, m.PreviousMs));
        Assert.Equal(-88, m.PercentChange);
        Assert.Equal("88% less than Sep 1 – Sep 10", m.Text);
    }

    [Fact]
    public async Task Compared_is_hidden_without_a_fair_or_nonempty_earlier_period()
    {
        // Sep 1–30 compares with Aug 2–31, which starts before the first play (Aug 20).
        Assert.Null(await new ComparedCard(Stats).LoadModelAsync(await Sep(), default));
        // Sep 20 compares with Sep 19, which has no plays.
        var oneDay = await RecapTestContext.ForAsync(pg, Seed.MainUserId, from: "2026-09-20", to: "2026-09-20");
        Assert.Null(await new ComparedCard(Stats).LoadModelAsync(oneDay, default));
    }

    [Theory]
    [InlineData(118, 100, 18, "18% more than x")]
    [InlineData(1004, 1000, 0, "About the same as x")]
    [InlineData(50, 100, -50, "50% less than x")]
    [InlineData(1125, 1000, 13, "13% more than x")]
    [InlineData(875, 1000, -13, "13% less than x")]
    public void Compared_text_rounds_the_change(long now, long before, int percent, string text)
    {
        var m = new ComparedModel(now, before, "x");
        Assert.Equal((percent, text), (m.PercentChange, m.Text));
    }

    [Fact]
    public void Top_artist_share_rounds_midpoints_away_from_zero()
    {
        var m = new TopArtistModel(new TopItem { Id = "x", Name = "X", Plays = 1, ListeningMs = 1 }, null, 8, []);
        Assert.Equal(13, m.SharePercent);
    }

    [Fact]
    public async Task Top_artist_has_artwork_share_and_runners_up()
    {
        var m = (await new TopArtistCard(Stats, Catalog).LoadModelAsync(await Sep(), default))!;
        Assert.Equal(("ar_main", 53), (m.Artist.Id, m.Artist.Plays));
        Assert.Equal("https://i.scdn.co/image/test-artist", m.ImageUrl);
        Assert.Equal(96, m.SharePercent);
        Assert.Equal(new[] { "ar_a" }, m.RunnersUp.Select(r => r.Id));
    }

    [Fact]
    public async Task Top_songs_are_the_dashboard_top_five_including_tracks_without_artist_or_album()
    {
        var m = (await new TopSongsCard(Stats).LoadModelAsync(await Sep(), default))!;
        Assert.Equal(new[] { "t_full", "t_feat", "t_duo", "t_noprimary", "t_noalbum" }, m.Tracks.Select(t => t.Id));
        Assert.Equal(51, m.Tracks[0].Plays);
    }

    [Fact]
    public async Task Top_album_has_artwork_and_its_catalog_artist()
    {
        var m = (await new TopAlbumCard(Stats, Catalog).LoadModelAsync(await Sep(), default))!;
        Assert.Equal(("al_main", 54), (m.Album.Id, m.Album.Plays));
        Assert.Equal("https://i.scdn.co/image/test-album", m.ImageUrl);
        Assert.Equal("ar_main", m.Artist!.Id);
    }

    [Fact]
    public async Task Clock_picks_the_earliest_peak_hour_and_the_favorite_weekday()
    {
        var m = (await new ClockCard(Stats).LoadModelAsync(await Sep(), default))!;
        Assert.Equal((17, 5), (m.PeakHour, m.FavoriteWeekday));
        Assert.Equal("Evening listener", m.Label);
    }
}
