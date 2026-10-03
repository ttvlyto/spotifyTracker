namespace SpotifyTracker.Services.Recap;

// One recap card's data. LoadAsync returns the card's model, or null to hide the card.
public interface IRecapCard
{
    string Key { get; }
    Task<object?> LoadAsync(RecapContext context, CancellationToken ct = default);
}

// Base for cards: a stable key (also the card's data-card attribute) and a typed model.
public abstract class RecapCard<TModel> : IRecapCard where TModel : class
{
    public abstract string Key { get; }

    public abstract Task<TModel?> LoadModelAsync(RecapContext context, CancellationToken ct);

    public async Task<object?> LoadAsync(RecapContext context, CancellationToken ct = default) =>
        await LoadModelAsync(context, ct);
}
