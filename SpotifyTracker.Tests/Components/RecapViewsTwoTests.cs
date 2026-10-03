using SpotifyTracker.Components.Recap.Cards;
using SpotifyTracker.Domain;
using SpotifyTracker.Models;
using SpotifyTracker.Services.Recap.Cards;

namespace SpotifyTracker.Tests.Components;

public class RecapViewsTwoTests
{
    private static readonly TopItem FullBatch = new() { Id = "t_full", Name = "Full Batch Song", Detail = "Primary Artist", Plays = 49, ListeningMs = 8_820_000 };
    private static DateOnly D(int m, int d) => new(2026, m, d);

    [Fact]
    public async Task Biggest_day_shows_the_date_time_plays_and_top_track()
    {
        var html = await RecapViewRenderer.RenderAsync<BiggestDayView>(new BiggestDayModel(new DayTotal(D(9, 4), 49, 8_820_000), FullBatch));
        Assert.Contains("Friday, Sep 4", html);
        Assert.Contains("2h 27m", html);
        Assert.Contains("49 plays", html);
        Assert.Contains("href=\"/track/t_full\"", html);
    }

    [Fact]
    public async Task Streak_shows_days_in_a_row_and_the_span()
    {
        var html = await RecapViewRenderer.RenderAsync<StreakView>(new StreakModel(new Streak(2, D(9, 10), D(9, 11))));
        Assert.Contains("2 days in a row", html);
        Assert.Contains("Sep 10 – Sep 11", html);
    }

    [Fact]
    public async Task Discoveries_show_the_count_and_top_new_artist()
    {
        var html = await RecapViewRenderer.RenderAsync<DiscoveriesView>(
            new DiscoveriesModel(1, new TopItem { Id = "ar_a", Name = "Duo A", Plays = 1, ListeningMs = 220_000 }));
        Assert.Contains("1 new artist", html);
        Assert.Contains("href=\"/artist/ar_a\"", html);
    }

    [Fact]
    public async Task On_repeat_shows_the_track_count_and_day()
    {
        var html = await RecapViewRenderer.RenderAsync<OnRepeatView>(new OnRepeatModel(new TrackDay(FullBatch, D(9, 4))));
        Assert.Contains("href=\"/track/t_full\"", html);
        Assert.Contains("49 times on Sep 4", html);
    }

    [Fact]
    public async Task Variety_pluralizes_each_count()
    {
        var html = await RecapViewRenderer.RenderAsync<VarietyView>(new VarietyModel(2, 5, 1));
        Assert.Contains("2 artists", html);
        Assert.Contains("5 songs", html);
        Assert.Contains("1 album", html);
        Assert.DoesNotContain("1 albums", html);
    }

    [Fact]
    public async Task Outro_links_to_the_dashboard_and_play_log_for_the_same_range()
    {
        var la = TimeZoneInfo.FindSystemTimeZoneById("America/Los_Angeles");
        var range = RangeSelection.Parse(null, "2026-09-01", "2026-09-30", la, new DateTime(2026, 10, 3, 2, 40, 0, DateTimeKind.Utc), null);
        var html = await RecapViewRenderer.RenderAsync<OutroView>(new OutroModel(range));
        Assert.Contains("That's your recap.", html);
        Assert.Contains("href=\"/dashboard?from=2026-09-01&to=2026-09-30\"", html);
        Assert.Contains("href=\"/history?from=2026-09-01&to=2026-09-30\"", html);
    }
}
