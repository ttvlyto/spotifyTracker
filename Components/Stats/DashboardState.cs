using System.Globalization;
using SpotifyTracker.Domain;

namespace SpotifyTracker.Components.Stats;

// The dashboard's current range, view and tab, plus the links that change one of them while keeping the rest.
public sealed record DashboardState(RangeSelection Range, string View, string Tab)
{
    public const string PageView = "page";
    public const string TabsView = "tabs";
    public const string OverviewTab = "overview";
    public const string PatternsTab = "patterns";
    public const string RecentTab = "recent";

    public static string? NormalizeView(string? view) => view is PageView or TabsView ? view : null;

    public static string NormalizeTab(string? tab) => tab is PatternsTab or RecentTab ? tab : OverviewTab;

    public string Href(string? rangeKey = null, string? view = null, string? tab = null)
    {
        var query = new List<string>();
        if (rangeKey is not null)
            query.Add("range=" + rangeKey);
        else if (Range.Key == RangeSelection.CustomKey)
        {
            query.Add("from=" + Range.FromLocal.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            query.Add("to=" + Range.ToLocal.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        }
        else
            query.Add("range=" + Range.Key);

        if (view is not null) query.Add("view=" + view);

        var effectiveTab = tab ?? Tab;
        if ((view ?? View) == TabsView && effectiveTab != OverviewTab) query.Add("tab=" + effectiveTab);

        return "/dashboard?" + string.Join("&", query);
    }
}
