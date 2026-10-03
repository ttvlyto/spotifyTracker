using SpotifyTracker.Domain;

namespace SpotifyTracker.Services.Recap.Cards;

public sealed record TotalTimeModel(long ListeningMs, int Plays)
{
    public string? DaysOfMusic => RecapText.DaysOfMusic(ListeningMs);
}

public sealed class TotalTimeCard : RecapCard<TotalTimeModel>
{
    public override string Key => "total-time";

    public override Task<TotalTimeModel?> LoadModelAsync(RecapContext context, CancellationToken ct) =>
        Task.FromResult<TotalTimeModel?>(new TotalTimeModel(context.Summary.ListeningMs, context.Summary.Plays));
}
