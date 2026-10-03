using Microsoft.Extensions.Logging;
using Npgsql;
using SpotifyTracker.Components.Recap;
using SpotifyTracker.Domain;
using SpotifyTracker.Queries;
using SpotifyTracker.Services.Recap;
using SpotifyTracker.Tests.Fixtures;

namespace SpotifyTracker.Tests.Services;

[Collection(DbCollection.Name)]
public class RecapServiceTests(PostgresFixture pg)
{
    private sealed record FakeModel(string Name);

    private sealed class FakeCard(string key, Func<RecapContext, FakeModel?> load) : RecapCard<FakeModel>
    {
        public int Calls { get; private set; }
        public RecapContext? Seen { get; private set; }
        public override string Key => key;

        public override Task<FakeModel?> LoadModelAsync(RecapContext context, CancellationToken ct)
        {
            Calls++;
            Seen = context;
            return Task.FromResult(load(context));
        }
    }

    private sealed class ListLogger<T> : ILogger<T>
    {
        public List<(LogLevel Level, string Message)> Entries { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Entries.Add((logLevel, formatter(state, exception)));
    }

    private readonly ListLogger<RecapService> _logger = new();

    private RecapService Service(params IRecapCard[] cards) => new(new StatsQueries(pg.Db), cards, _logger);

    private static Task<RecapResult> LoadAsync(RecapService service, string? from, string? to) =>
        service.LoadAsync(Seed.MainUserId, RecapTestContext.La,
            RangeSelection.Parse(null, from, to, RecapTestContext.La, RecapTestContext.NowUtc, null),
            new DateTime(2026, 8, 20, 10, 0, 0, DateTimeKind.Utc), RecapTestContext.NowUtc);

    [Fact]
    public async Task Cards_render_in_order_and_null_cards_are_hidden()
    {
        var result = await LoadAsync(Service(
            new FakeCard("a", _ => new FakeModel("A")),
            new FakeCard("b", _ => null),
            new FakeCard("c", _ => new FakeModel("C"))), "2026-09-01", "2026-09-30");

        Assert.False(result.IsEmpty);
        Assert.Equal(new[] { "a", "c" }, result.Cards.Select(c => c.Key));
        Assert.Equal(new FakeModel("C"), result.Cards[1].Model);
    }

    [Fact]
    public async Task A_throwing_card_is_skipped_and_logged()
    {
        var result = await LoadAsync(Service(
            new FakeCard("a", _ => new FakeModel("A")),
            new FakeCard("broken", _ => throw new InvalidOperationException("boom")),
            new FakeCard("c", _ => new FakeModel("C"))), "2026-09-01", "2026-09-30");

        Assert.Equal(new[] { "a", "c" }, result.Cards.Select(c => c.Key));
        var error = Assert.Single(_logger.Entries, e => e.Level == LogLevel.Error);
        Assert.Contains("broken", error.Message);
    }

    [Fact]
    public async Task A_database_outage_inside_a_card_propagates() =>
        await Assert.ThrowsAsync<NpgsqlException>(() => LoadAsync(Service(
            new FakeCard("down", _ => throw new NpgsqlException("down"))), "2026-09-01", "2026-09-30"));

    [Fact]
    public async Task An_empty_range_runs_no_cards()
    {
        var card = new FakeCard("a", _ => new FakeModel("A"));
        var result = await LoadAsync(Service(card), "2026-07-01", "2026-07-31");

        Assert.True(result.IsEmpty);
        Assert.Empty(result.Cards);
        Assert.Equal(0, card.Calls);
    }

    [Fact]
    public async Task Cards_see_the_summary_and_the_comparison_period()
    {
        var card = new FakeCard("a", _ => new FakeModel("A"));
        await LoadAsync(Service(card), "2026-09-11", "2026-09-20");

        var ctx = card.Seen!;
        Assert.Equal(5, ctx.Summary.Plays);
        Assert.Equal(new DateOnly(2026, 9, 1), ctx.Comparison!.FromLocal);
        Assert.Equal(Seed.MainUserId, ctx.UserId);
    }

    [Fact]
    public void Unknown_model_types_have_no_view() =>
        Assert.Throws<InvalidOperationException>(() => RecapCards.ViewFor(typeof(string)));
}
