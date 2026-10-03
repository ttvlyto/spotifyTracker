using SpotifyTracker.Domain;
using SpotifyTracker.Models;
using SpotifyTracker.Queries;
using SpotifyTracker.Tests.Fixtures;

namespace SpotifyTracker.Tests.Queries;

[Collection(DbCollection.Name)]
public class HistoryQueriesTests(PostgresFixture pg)
{
    private static readonly TimeZoneInfo La = TimeZoneInfo.FindSystemTimeZoneById("America/Los_Angeles");
    private static readonly TimeRange Year2026 = TimeRange.LocalDates(new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31), La);
    private HistoryQueries History => new(pg.Db);

    private Task<PlayPage> Page(HistoryFilter filter, DateTime? before = null, DateTime? after = null, int size = 50, Guid? user = null) =>
        History.GetPlaysAsync(user ?? Seed.MainUserId, filter, before, after, size);

    private static HistoryFilter All(string? search = null, string? artist = null, string? album = null, string? track = null) =>
        new(Year2026, search, artist, album, track);

    [Fact]
    public async Task First_page_is_newest_first_with_older_pages_only()
    {
        var page = await Page(All());
        Assert.Equal(50, page.Plays.Count);
        Assert.Equal("t_feat", page.Plays[0].TrackId);
        Assert.Equal("al_main", page.Plays[0].AlbumId);
        Assert.Equal(page.Plays.Select(p => p.PlayedAtUtc).OrderDescending(), page.Plays.Select(p => p.PlayedAtUtc));
        Assert.True(page.HasOlder);
        Assert.False(page.HasNewer);
    }

    [Fact]
    public async Task Walking_older_visits_every_play_exactly_once()
    {
        var seen = new List<DateTime>();
        DateTime? before = null;
        PlayPage page;
        do
        {
            page = await Page(All(), before, size: 10);
            seen.AddRange(page.Plays.Select(p => p.PlayedAtUtc));
            before = page.Plays.Count > 0 ? page.Plays[^1].PlayedAtUtc : null;
        } while (page.HasOlder);

        Assert.Equal(Seed.MainPlayCount, seen.Count);
        Assert.Equal(seen.Count, seen.Distinct().Count());
        Assert.False(page.HasOlder);
    }

    [Fact]
    public async Task Older_then_newer_returns_the_starting_page()
    {
        var first = await Page(All(), size: 10);
        var second = await Page(All(), before: first.Plays[^1].PlayedAtUtc, size: 10);
        Assert.True(second.HasNewer);
        var back = await Page(All(), after: second.Plays[0].PlayedAtUtc, size: 10);

        Assert.Equal(first.Plays.Select(p => p.PlayedAtUtc), back.Plays.Select(p => p.PlayedAtUtc));
        Assert.False(back.HasNewer);
        Assert.True(back.HasOlder);
    }

    [Fact]
    public async Task Paging_back_from_page_three_returns_page_two_in_order()
    {
        var first = await Page(All(), size: 10);
        var second = await Page(All(), before: first.Plays[^1].PlayedAtUtc, size: 10);
        var third = await Page(All(), before: second.Plays[^1].PlayedAtUtc, size: 10);

        var back = await Page(All(), after: third.Plays[0].PlayedAtUtc, size: 10);

        Assert.Equal(second.Plays.Select(p => p.PlayedAtUtc), back.Plays.Select(p => p.PlayedAtUtc));
        Assert.True(back.HasNewer);
        Assert.True(back.HasOlder);
    }

    [Fact]
    public async Task A_cursor_past_the_end_gives_an_empty_page_that_can_go_newer()
    {
        var page = await Page(All(), before: new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        Assert.Empty(page.Plays);
        Assert.True(page.HasNewer);
        Assert.False(page.HasOlder);
    }

    [Theory]
    [InlineData("feature song", new[] { "t_feat" })]              // track name, case-insensitive
    [InlineData("FEATURED", new[] { "t_feat", "t_noprimary" })]    // featured (position 1) artist name
    [InlineData("duo b", new[] { "t_duo" })]                       // a non-lowest primary artist
    public async Task Search_matches_tracks_and_any_credited_artist(string search, string[] tracks)
    {
        var page = await Page(All(search: search));
        Assert.Equal(tracks.Order(), page.Plays.Select(p => p.TrackId).Distinct().Order());
    }

    [Fact]
    public async Task Search_matches_album_names() =>
        Assert.Equal(107, (await Page(All(search: "main album"), size: 200)).Plays.Count);

    [Theory]
    [InlineData("%")]
    [InlineData("_")]
    [InlineData("don't")]
    public async Task Wildcards_and_quotes_are_literal(string search) =>
        Assert.Empty((await Page(All(search: search))).Plays);

    [Fact]
    public async Task Artist_album_and_track_filters_use_the_catalog_ids()
    {
        Assert.Equal(106, (await Page(All(artist: "ar_main"), size: 200)).Plays.Count); // primary artist only
        Assert.Empty((await Page(All(artist: "ar_feat"))).Plays);                      // only ever featured
        Assert.Equal(107, (await Page(All(album: "al_main"), size: 200)).Plays.Count);
        Assert.Single((await Page(All(track: "t_duo"))).Plays);
        Assert.Single((await Page(All(search: "duo", album: "al_main"))).Plays);
    }

    [Fact]
    public async Task Range_combines_with_filters()
    {
        var september = new HistoryFilter(TimeRange.Month(2026, 9, La), ArtistId: "ar_main");
        Assert.Equal(53, (await Page(september, size: 200)).Plays.Count); // matches the dashboard's top artist count
    }

    [Fact]
    public async Task Other_users_plays_never_appear()
    {
        var fresh = await Page(All(search: "song"), user: Seed.FreshUserId, size: 200);
        Assert.All(fresh.Plays, p => Assert.Equal("t_fresh", p.TrackId));
    }

    [Fact]
    public void ForItem_filters_by_the_items_id_over_all_time()
    {
        var now = new DateTime(2026, 10, 3, 2, 40, 0, DateTimeKind.Utc);
        var f = HistoryFilter.ForItem(new ItemRef(ItemKind.Album, "al_main"), now);
        Assert.Equal("al_main", f.AlbumId);
        Assert.Null(f.ArtistId);
        Assert.True(f.Range.StartUtc < new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        Assert.True(f.Range.EndUtc > now);
    }
}
