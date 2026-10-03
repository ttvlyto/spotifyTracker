using SpotifyTracker.Domain;
using SpotifyTracker.Queries;
using SpotifyTracker.Services;
using SpotifyTracker.Tests.Fixtures;

namespace SpotifyTracker.Tests.Services;

[Collection(DbCollection.Name)]
public class DashboardDataTests(PostgresFixture pg)
{
    private static readonly TimeZoneInfo La = TimeZoneInfo.FindSystemTimeZoneById("America/Los_Angeles");
    private static readonly DateTime NowUtc = new(2026, 10, 3, 2, 40, 0, DateTimeKind.Utc);
    private DashboardData Data => new(new StatsQueries(pg.Db), new PlayQueries(pg.Db));

    private static RangeSelection Custom(string from, string to) => RangeSelection.Parse(null, from, to, La, NowUtc, null);

    [Fact]
    public async Task September_model_has_totals_lists_charts_and_recent_plays()
    {
        var m = await Data.LoadAsync(Seed.MainUserId, La, Custom("2026-09-01", "2026-09-30"));

        Assert.Equal(55, m.Summary.Plays);
        Assert.Equal("Full Batch Song", m.TopTracks[0].Name);
        Assert.Equal("Primary Artist", m.TopArtists[0].Name);
        Assert.Equal("Main Album", m.TopAlbums[0].Name);
        Assert.Equal(24, m.ByHour.Count);
        Assert.Equal(50, m.ByWeekday.Single(d => d.Key == 5).Plays);
        Assert.Equal(50, m.RecentPlays.Count);
        Assert.Equal("t_feat", m.RecentPlays[0].TrackId);
        Assert.Null(m.GapBeforeUtc); // the full batch falls on Aug 31 local
    }

    [Fact]
    public async Task August_model_reports_the_possible_gap()
    {
        var m = await Data.LoadAsync(Seed.MainUserId, La, Custom("2026-08-01", "2026-08-31"));
        Assert.Equal(new DateTime(2026, 9, 1, 0, 0, 0, DateTimeKind.Utc), m.GapBeforeUtc);
    }
}
