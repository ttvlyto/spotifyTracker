using SpotifyTracker.Components.Recap.Cards;
using SpotifyTracker.Models;
using SpotifyTracker.Services.Recap.Cards;

namespace SpotifyTracker.Tests.Components;

public class RecapViewsOneTests
{
    private static readonly TopItem MainArtist = new() { Id = "ar_main", Name = "Primary Artist", Plays = 53, ListeningMs = 1 };
    private static readonly TopItem DuoA = new() { Id = "ar_a", Name = "Duo A", Plays = 1, ListeningMs = 1 };

    [Fact]
    public async Task Total_time_shows_hours_plays_and_days_of_music()
    {
        var html = await RecapViewRenderer.RenderAsync<TotalTimeView>(new TotalTimeModel(95_040_000, 1180));
        Assert.Contains("26h 24m", html);
        Assert.Contains("1,180 plays", html);
        Assert.Contains("That's about 1.1 days of music.", html);
    }

    [Fact]
    public async Task Compared_shows_the_sentence() =>
        Assert.Contains("88% less than Sep 1 – Sep 10",
            await RecapViewRenderer.RenderAsync<ComparedView>(new ComparedModel(1_055_000, 9_000_000, "Sep 1 – Sep 10")));

    [Fact]
    public async Task Top_artist_links_and_shows_artwork_share_and_runners_up()
    {
        var html = await RecapViewRenderer.RenderAsync<TopArtistView>(
            new TopArtistModel(MainArtist, "https://i.scdn.co/image/test-artist", 55, [DuoA]));
        Assert.Contains("href=\"/artist/ar_main\"", html);
        Assert.Contains("src=\"https://i.scdn.co/image/test-artist\"", html);
        Assert.Contains("96% of your plays", html);
        Assert.Contains("href=\"/artist/ar_a\"", html);
    }

    [Fact]
    public async Task Top_artist_without_artwork_shows_the_placeholder()
    {
        var html = await RecapViewRenderer.RenderAsync<TopArtistView>(new TopArtistModel(MainArtist, null, 55, []));
        Assert.Contains("artwork-placeholder", html);
        Assert.DoesNotContain("<img", html);
        Assert.DoesNotContain("Then:", html);
    }

    [Fact]
    public async Task Top_songs_link_each_track()
    {
        var html = await RecapViewRenderer.RenderAsync<TopSongsView>(new TopSongsModel(
            [new TopItem { Id = "t_full", Name = "Full Batch Song", Detail = "Primary Artist", Plays = 51, ListeningMs = 1 }]));
        Assert.Contains("href=\"/track/t_full\"", html);
        Assert.Contains("Full Batch Song", html);
    }

    [Fact]
    public async Task Top_album_links_the_album_and_its_artist()
    {
        var html = await RecapViewRenderer.RenderAsync<TopAlbumView>(new TopAlbumModel(
            new TopItem { Id = "al_main", Name = "Main Album", Plays = 54, ListeningMs = 1 }, null,
            new ArtistInfo { Id = "ar_main", Name = "Primary Artist" }));
        Assert.Contains("href=\"/album/al_main\"", html);
        Assert.Contains("href=\"/artist/ar_main\"", html);
        Assert.Contains("54 plays", html);
    }

    [Fact]
    public async Task Clock_shows_the_label_peak_hour_and_weekday()
    {
        var html = await RecapViewRenderer.RenderAsync<ClockView>(new ClockModel(17, 5));
        Assert.Contains("Evening listener", html);
        Assert.Contains("5pm", html);
        Assert.Contains("Fridays", html);
    }
}
