using SpotifyTracker.Domain;
using SpotifyTracker.Queries;

namespace SpotifyTracker.Services.Recap.Cards;

// Peak local hour (0–23) and favorite ISO weekday (1 = Mon). Ties go to the earlier one.
public sealed record ClockModel(int PeakHour, int FavoriteWeekday)
{
    public string Label => ClockLabel.For(PeakHour);
}

public sealed class ClockCard(StatsQueries stats) : RecapCard<ClockModel>
{
    public override string Key => "clock";

    public override async Task<ClockModel?> LoadModelAsync(RecapContext context, CancellationToken ct)
    {
        var hours = await stats.GetByHourAsync(context.UserId, context.Range.Range, context.TimeZone, ct);
        var weekdays = await stats.GetByWeekdayAsync(context.UserId, context.Range.Range, context.TimeZone, ct);
        if (ChartMath.PeakIndex(hours) is not { } hour || ChartMath.PeakIndex(weekdays) is not { } day) return null;
        return new ClockModel(hours[hour].Key, weekdays[day].Key);
    }
}
