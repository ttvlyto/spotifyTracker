using SpotifyTracker.Domain;

namespace SpotifyTracker.Services.Recap.Cards;

public sealed record OutroModel(RangeSelection Range);

public sealed class OutroCard : RecapCard<OutroModel>
{
    public override string Key => "outro";

    public override Task<OutroModel?> LoadModelAsync(RecapContext context, CancellationToken ct) =>
        Task.FromResult<OutroModel?>(new OutroModel(context.Range));
}
