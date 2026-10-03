using SpotifyTracker.Domain;
using SpotifyTracker.Models;
using SpotifyTracker.Queries;
using SpotifyTracker.Tests.Fixtures;

namespace SpotifyTracker.Tests.Queries;

[Collection(DbCollection.Name)]
public class RankedPageTests(PostgresFixture pg)
{
    private static readonly TimeRange September = TimeRange.Month(2026, 9, TimeZoneInfo.FindSystemTimeZoneById("America/Los_Angeles"));
    private StatsQueries Stats => new(pg.Db);

    [Fact]
    public async Task Track_page_matches_the_dashboard_top_list_and_counts_everything()
    {
        var page = await Stats.GetTopTracksPageAsync(Seed.MainUserId, September, 1);
        var top = await Stats.GetTopTracksAsync(Seed.MainUserId, September, 50);
        Assert.Equal(top.Select(t => t.Id), page.Items.Select(t => t.Id));
        Assert.Equal(5, page.Total);
        Assert.Equal((1, 1), (page.PageCount, page.FirstRank));
    }

    [Fact]
    public async Task Artist_and_album_totals()
    {
        Assert.Equal(2, (await Stats.GetTopArtistsPageAsync(Seed.MainUserId, September, 1)).Total);
        Assert.Equal(1, (await Stats.GetTopAlbumsPageAsync(Seed.MainUserId, September, 1)).Total);
    }

    [Fact]
    public async Task Pages_past_the_end_are_empty_and_page_zero_means_one()
    {
        var past = await Stats.GetTopTracksPageAsync(Seed.MainUserId, September, 2);
        Assert.Empty(past.Items);
        Assert.Equal(5, past.Total);
        Assert.Equal(1, (await Stats.GetTopTracksPageAsync(Seed.MainUserId, September, 0)).Page);
    }

    [Theory]
    [InlineData(0, 1, 1)]
    [InlineData(50, 1, 1)]
    [InlineData(51, 2, 1)]
    [InlineData(120, 3, 1)]
    public void Page_count_math(int total, int pageCount, int firstRankOfPageOne)
    {
        var page = new RankedPage([], total, 1, 50);
        Assert.Equal((pageCount, firstRankOfPageOne), (page.PageCount, page.FirstRank));
        Assert.Equal(51, (page with { Page = 2 }).FirstRank);
    }
}
