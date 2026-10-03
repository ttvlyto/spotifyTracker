using SpotifyTracker.Components.Recap;
using SpotifyTracker.Components.Recap.Cards;
using SpotifyTracker.Queries;
using SpotifyTracker.Services.Recap;
using SpotifyTracker.Services.Recap.Cards;
using SpotifyTracker.Tests.Fixtures;

namespace SpotifyTracker.Tests.Services;

[Collection(DbCollection.Name)]
public class RecapCardsTwoTests(PostgresFixture pg)
{
    private RecapQueries Recap => new(pg.Db);
    private StatsQueries Stats => new(pg.Db);

    private Task<RecapContext> Main(string from, string to) => RecapTestContext.ForAsync(pg, Seed.MainUserId, from: from, to: to);
    private Task<RecapContext> Sep() => Main("2026-09-01", "2026-09-30");
    private static DateOnly D(int m, int d) => new(2026, m, d);

    [Fact]
    public async Task Biggest_day_includes_that_days_top_track()
    {
        var m = (await new BiggestDayCard(Recap, Stats).LoadModelAsync(await Sep(), default))!;
        Assert.Equal((D(9, 4), 49, 8_820_000L), (m.Day.Day, m.Day.Plays, m.Day.ListeningMs));
        Assert.Equal(("t_full", 49), (m.TopTrack!.Id, m.TopTrack.Plays));
    }

    [Fact]
    public async Task Streak_is_the_longest_run_of_local_days()
    {
        var m = (await new StreakCard(Recap).LoadModelAsync(await Sep(), default))!;
        Assert.Equal((2, D(9, 10), D(9, 11)), (m.Streak.Days, m.Streak.From, m.Streak.To));
    }

    [Fact]
    public async Task Streak_is_hidden_under_two_days() =>
        Assert.Null(await new StreakCard(Recap).LoadModelAsync(await Main("2026-09-01", "2026-09-09"), default)); // only Sep 4

    [Fact]
    public async Task Discoveries_count_new_primary_artists_and_name_the_top_one()
    {
        var m = (await new DiscoveriesCard(Recap).LoadModelAsync(await Sep(), default))!;
        Assert.Equal((1, "ar_a"), (m.Count, m.Top.Id));
    }

    [Fact]
    public async Task Discoveries_are_hidden_when_everything_would_be_new_or_nothing_is()
    {
        var card = new DiscoveriesCard(Recap);
        Assert.Null(await card.LoadModelAsync(await RecapTestContext.ForAsync(pg, Seed.MainUserId, range: "all"), default));
        Assert.Null(await card.LoadModelAsync(await Main("2026-08-01", "2026-08-31"), default)); // starts before the first play
        Assert.Null(await card.LoadModelAsync(await Main("2026-09-10", "2026-09-11"), default)); // only ar_main, not new
    }

    [Fact]
    public async Task On_repeat_names_the_track_day_and_count()
    {
        var m = (await new OnRepeatCard(Recap).LoadModelAsync(await Sep(), default))!;
        Assert.Equal(("t_full", 49, D(9, 4)), (m.Repeat.Track.Id, m.Repeat.Track.Plays, m.Repeat.Day));
    }

    [Fact]
    public async Task On_repeat_is_hidden_under_three_plays() =>
        Assert.Null(await new OnRepeatCard(Recap).LoadModelAsync(await Main("2026-09-20", "2026-09-20"), default));

    [Fact]
    public async Task Variety_counts_artists_tracks_and_albums()
    {
        var m = (await new VarietyCard(Recap).LoadModelAsync(await Sep(), default))!;
        Assert.Equal((2, 5, 1), (m.Artists, m.Tracks, m.Albums));
    }

    [Fact]
    public async Task Outro_carries_the_range()
    {
        var ctx = await Sep();
        Assert.Equal(ctx.Range, (await new OutroCard().LoadModelAsync(ctx, default))!.Range);
    }

    [Fact]
    public void All_twelve_cards_are_registered_in_display_order_with_views()
    {
        Assert.Equal(new[]
        {
            typeof(TotalTimeCard), typeof(ComparedCard), typeof(TopArtistCard), typeof(TopSongsCard),
            typeof(TopAlbumCard), typeof(ClockCard), typeof(BiggestDayCard), typeof(StreakCard),
            typeof(DiscoveriesCard), typeof(OnRepeatCard), typeof(VarietyCard), typeof(OutroCard),
        }, RecapCards.All.Select(c => c.Loader));
        Assert.All(RecapCards.All, c => Assert.Equal(c.View, RecapCards.ViewFor(c.Model)));
        Assert.Equal(typeof(OutroView), RecapCards.ViewFor(typeof(OutroModel)));
    }
}
