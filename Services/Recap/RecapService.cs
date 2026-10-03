using SpotifyTracker.Data;
using SpotifyTracker.Domain;
using SpotifyTracker.Models;
using SpotifyTracker.Queries;

namespace SpotifyTracker.Services.Recap;

public sealed record RecapEntry(string Key, object Model);

public sealed record RecapResult(StatsSummary Summary, IReadOnlyList<RecapEntry> Cards)
{
    public bool IsEmpty => Summary.Plays == 0;
}

// Runs the registered cards in order. A card that fails for any reason other than the database
// being unreachable is logged and skipped, so one broken card can't take the recap down.
public sealed class RecapService(StatsQueries stats, IEnumerable<IRecapCard> cards, ILogger<RecapService> logger)
{
    public async Task<RecapResult> LoadAsync(Guid userId, TimeZoneInfo tz, RangeSelection range, DateTime? firstPlayUtc,
        DateTime nowUtc, CancellationToken ct = default)
    {
        var summary = await stats.GetSummaryAsync(userId, range.Range, ct);
        if (summary.Plays == 0) return new RecapResult(summary, []);

        var context = new RecapContext(userId, tz, nowUtc, range, firstPlayUtc, ComparisonPeriod.For(range, firstPlayUtc, tz), summary);
        var entries = new List<RecapEntry>();
        foreach (var card in cards)
        {
            object? model;
            try
            {
                model = await card.LoadAsync(context, ct);
            }
            catch (Exception ex) when (!DbErrors.IsUnavailable(ex) && ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Recap card {Card} failed; skipping it", card.Key);
                continue;
            }
            if (model is not null) entries.Add(new RecapEntry(card.Key, model));
        }
        return new RecapResult(summary, entries);
    }
}
