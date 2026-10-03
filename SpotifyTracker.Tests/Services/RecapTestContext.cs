using SpotifyTracker.Domain;
using SpotifyTracker.Queries;
using SpotifyTracker.Services.Recap;
using SpotifyTracker.Tests.Fixtures;

namespace SpotifyTracker.Tests.Services;

// Builds the RecapContext a card sees, against the seeded database. "Now" is Oct 2 local.
public static class RecapTestContext
{
    public static readonly TimeZoneInfo La = TimeZoneInfo.FindSystemTimeZoneById("America/Los_Angeles");
    public static readonly DateTime NowUtc = new(2026, 10, 3, 2, 40, 0, DateTimeKind.Utc);

    public static async Task<RecapContext> ForAsync(PostgresFixture pg, Guid userId, string? range = null, string? from = null,
        string? to = null, DateTime? firstPlayUtc = null)
    {
        var stats = new StatsQueries(pg.Db);
        var first = firstPlayUtc ?? await stats.GetFirstPlayAtAsync(userId);
        var selection = RangeSelection.Parse(range, from, to, La, NowUtc, first);
        var summary = await stats.GetSummaryAsync(userId, selection.Range);
        return new RecapContext(userId, La, NowUtc, selection, first, ComparisonPeriod.For(selection, first, La), summary);
    }
}
