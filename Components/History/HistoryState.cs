using SpotifyTracker.Components.Stats;
using SpotifyTracker.Domain;
using SpotifyTracker.Models;

namespace SpotifyTracker.Components.History;

// An active one-item filter on the play log, with the catalog name for its chip.
public sealed record ItemFilter(ItemKind Kind, string Id, string Name);

// The play log's current range, search and filters, plus the links and form fields that change one part.
public sealed record HistoryState(RangeSelection Range, string? Search, IReadOnlyList<ItemFilter> Filters)
{
    public string Href(string? rangeKey = null, DateTime? before = null, DateTime? after = null, ItemKind? without = null)
    {
        var query = new List<string> { rangeKey is null ? Links.RangeQuery(Range) : "range=" + Uri.EscapeDataString(rangeKey) };
        query.AddRange(Others(includeSearch: true, without).Select(f => f.Name + "=" + Uri.EscapeDataString(f.Value)));
        if (before is { } b) query.Add("before=" + Uri.EscapeDataString(Cursor.Format(b)));
        if (after is { } a) query.Add("after=" + Uri.EscapeDataString(Cursor.Format(a)));
        return "/history?" + string.Join("&", query);
    }

    public IReadOnlyList<(string Name, string Value)> SearchFormFields() =>
        [.. Links.RangeFields(Range), .. Others(includeSearch: false, without: null)];

    public IReadOnlyList<(string Name, string Value)> RangeFormFields() =>
        [.. Others(includeSearch: true, without: null)];

    private IEnumerable<(string Name, string Value)> Others(bool includeSearch, ItemKind? without)
    {
        if (includeSearch && Search is not null) yield return ("q", Search);
        foreach (var filter in Filters)
            if (filter.Kind != without)
                yield return (Links.Path(filter.Kind), filter.Id);
    }
}
