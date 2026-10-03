using SpotifyTracker.Components.Stats;
using SpotifyTracker.Domain;
using SpotifyTracker.Models;

namespace SpotifyTracker.Tests.Components;

public class LinksTests
{
    private static readonly TimeZoneInfo La = TimeZoneInfo.FindSystemTimeZoneById("America/Los_Angeles");
    private static readonly DateTime NowUtc = new(2026, 10, 3, 2, 40, 0, DateTimeKind.Utc);

    [Fact]
    public void Detail_links_escape_ids()
    {
        Assert.Equal("/track/t_full", Links.For(ItemKind.Track, "t_full"));
        Assert.Equal("/artist/a%2Fb%3Fc%26d", Links.For(ItemKind.Artist, "a/b?c&d"));
        Assert.Equal("https://open.spotify.com/album/x%20y", Links.Spotify(ItemKind.Album, "x y"));
    }

    [Fact]
    public void Range_query_and_fields_for_presets_and_custom()
    {
        var preset = RangeSelection.Parse("7d", null, null, La, NowUtc, null);
        var custom = RangeSelection.Parse(null, "2026-09-01", "2026-09-30", La, NowUtc, null);
        Assert.Equal("range=7d", Links.RangeQuery(preset));
        Assert.Equal("from=2026-09-01&to=2026-09-30", Links.RangeQuery(custom));
        Assert.Equal(new[] { ("from", "2026-09-01"), ("to", "2026-09-30") }, Links.RangeFields(custom));
    }

    [Fact]
    public void Ranked_and_all_plays_links()
    {
        var custom = RangeSelection.Parse(null, "2026-09-01", "2026-09-30", La, NowUtc, null);
        Assert.Equal("/history/tracks?from=2026-09-01&to=2026-09-30", Links.Ranked("tracks", custom));
        Assert.Equal("/history/artists?range=30d&page=2", Links.Ranked("artists", RangeSelection.Parse(null, null, null, La, NowUtc, null), 2));
        Assert.Equal("/history?range=all&album=al_main", Links.AllPlaysOf(ItemKind.Album, "al_main"));
    }
}
