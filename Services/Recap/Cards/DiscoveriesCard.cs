using SpotifyTracker.Models;
using SpotifyTracker.Queries;

namespace SpotifyTracker.Services.Recap.Cards;

public sealed record DiscoveriesModel(int Count, TopItem Top);

// Hidden when there are none, or when the range starts on or before the user's first-ever play day
// (everything would count as new).
public sealed class DiscoveriesCard(RecapQueries recap) : RecapCard<DiscoveriesModel>
{
    public override string Key => "discoveries";

    public override async Task<DiscoveriesModel?> LoadModelAsync(RecapContext context, CancellationToken ct)
    {
        if (context.FirstPlayUtc is not { } first) return null;
        var firstDay = DateOnly.FromDateTime(UserContext.ConvertToLocal(DateTime.SpecifyKind(first, DateTimeKind.Utc), context.TimeZone));
        if (context.Range.FromLocal <= firstDay) return null;

        var found = await recap.GetNewArtistsAsync(context.UserId, context.Range.Range, ct);
        return found.Count == 0 ? null : new DiscoveriesModel(found.Count, found[0]);
    }
}
