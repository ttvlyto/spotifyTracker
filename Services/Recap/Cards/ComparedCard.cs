using SpotifyTracker.Queries;

namespace SpotifyTracker.Services.Recap.Cards;

public sealed record ComparedModel(long ListeningMs, long PreviousMs, string PeriodLabel)
{
    public int PercentChange => (int)Math.Round((ListeningMs - PreviousMs) * 100.0 / PreviousMs, MidpointRounding.AwayFromZero);

    public string Badge => PercentChange switch
    {
        0 => "About the same",
        > 0 => $"+{PercentChange}%",
        _ => $"-{-PercentChange}%",
    };

    public string Text => PercentChange switch
    {
        0 => $"About the same as {PeriodLabel}",
        > 0 => $"{PercentChange}% more than {PeriodLabel}",
        _ => $"{-PercentChange}% less than {PeriodLabel}",
    };
}

// Hidden when there's no fair earlier period, or it had no listening.
public sealed class ComparedCard(StatsQueries stats) : RecapCard<ComparedModel>
{
    public override string Key => "compared";

    public override async Task<ComparedModel?> LoadModelAsync(RecapContext context, CancellationToken ct)
    {
        if (context.Comparison is not { } comparison) return null;
        var previous = await stats.GetSummaryAsync(context.UserId, comparison.Range, ct);
        return previous.ListeningMs <= 0 ? null : new ComparedModel(context.Summary.ListeningMs, previous.ListeningMs, comparison.Label);
    }
}
