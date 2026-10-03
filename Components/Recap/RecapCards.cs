using Microsoft.AspNetCore.Components;
using SpotifyTracker.Components.Recap.Cards;
using SpotifyTracker.Services.Recap;
using SpotifyTracker.Services.Recap.Cards;

namespace SpotifyTracker.Components.Recap;

public sealed record RecapCardType(Type Loader, Type Model, Type View);

// Loaders are stateless singletons: take request data from RecapContext, never inject scoped services (e.g. UserContext).
// The recap's cards, in display order. To add a card: write a RecapCard<TModel> loader, its model
// record and an IRecapView<TModel> component, then add one Card<...>() line here.
public static class RecapCards
{
    public static readonly IReadOnlyList<RecapCardType> All =
    [
        Card<TotalTimeCard, TotalTimeModel, TotalTimeView>(),
        Card<ComparedCard, ComparedModel, ComparedView>(),
        Card<TopArtistCard, TopArtistModel, TopArtistView>(),
        Card<TopSongsCard, TopSongsModel, TopSongsView>(),
        Card<TopAlbumCard, TopAlbumModel, TopAlbumView>(),
        Card<ClockCard, ClockModel, ClockView>(),
        Card<BiggestDayCard, BiggestDayModel, BiggestDayView>(),
        Card<StreakCard, StreakModel, StreakView>(),
        Card<DiscoveriesCard, DiscoveriesModel, DiscoveriesView>(),
        Card<OnRepeatCard, OnRepeatModel, OnRepeatView>(),
        Card<VarietyCard, VarietyModel, VarietyView>(),
        Card<OutroCard, OutroModel, OutroView>(),
    ];

    public static RecapCardType Card<TLoader, TModel, TView>()
        where TLoader : RecapCard<TModel>
        where TModel : class
        where TView : IComponent, IRecapView<TModel> =>
        new(typeof(TLoader), typeof(TModel), typeof(TView));

    public static IServiceCollection AddRecapCards(this IServiceCollection services)
    {
        foreach (var card in All)
            services.AddSingleton(typeof(IRecapCard), card.Loader);
        services.AddSingleton<RecapService>();
        return services;
    }

    public static Type ViewFor(Type modelType) =>
        All.FirstOrDefault(c => c.Model == modelType)?.View
        ?? throw new InvalidOperationException($"No recap view is registered for {modelType.Name}.");
}
