using SpotifyTracker.Components.History;
using SpotifyTracker.Domain;
using SpotifyTracker.Models;

namespace SpotifyTracker.Tests.Components;

public class HistoryStateTests
{
    private static readonly TimeZoneInfo La = TimeZoneInfo.FindSystemTimeZoneById("America/Los_Angeles");
    private static readonly DateTime NowUtc = new(2026, 10, 3, 2, 40, 0, DateTimeKind.Utc);

    private static HistoryState State(string? search = null, params ItemFilter[] filters) =>
        new(RangeSelection.Parse("all", null, null, La, NowUtc, null), search, filters);

    [Fact]
    public void Href_keeps_search_and_filters_and_escapes_them()
    {
        var s = State("don't & co", new ItemFilter(ItemKind.Artist, "ar/1", "A"));
        Assert.Equal("/history?range=all&q=don%27t%20%26%20co&artist=ar%2F1", s.Href());
    }

    [Fact]
    public void Href_can_drop_one_filter_and_change_range()
    {
        var s = State(null, new ItemFilter(ItemKind.Artist, "ar_main", "A"), new ItemFilter(ItemKind.Album, "al_main", "B"));
        Assert.Equal("/history?range=all&album=al_main", s.Href(without: ItemKind.Artist));
        Assert.Equal("/history?range=7d&artist=ar_main&album=al_main", s.Href(rangeKey: "7d"));
    }

    [Fact]
    public void Href_adds_cursors()
    {
        var at = new DateTime(2026, 9, 20, 18, 15, 0, DateTimeKind.Utc);
        Assert.Equal("/history?range=all&before=2026-09-20T18%3A15%3A00.0000000Z", State().Href(before: at));
        Assert.Equal("/history?range=all&after=2026-09-20T18%3A15%3A00.0000000Z", State().Href(after: at));
    }

    [Fact]
    public void Form_fields_carry_the_other_state()
    {
        var s = State("x", new ItemFilter(ItemKind.Track, "t1", "T"));
        Assert.Equal(new[] { ("range", "all"), ("track", "t1") }, s.SearchFormFields());
        Assert.Equal(new[] { ("q", "x"), ("track", "t1") }, s.RangeFormFields());
    }
}
