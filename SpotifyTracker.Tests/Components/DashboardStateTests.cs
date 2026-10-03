using SpotifyTracker.Components.Stats;
using SpotifyTracker.Domain;

namespace SpotifyTracker.Tests.Components;

public class DashboardStateTests
{
    private static readonly TimeZoneInfo La = TimeZoneInfo.FindSystemTimeZoneById("America/Los_Angeles");
    private static readonly DateTime NowUtc = new(2026, 10, 3, 2, 40, 0, DateTimeKind.Utc);

    private static RangeSelection Preset(string key) => RangeSelection.Parse(key, null, null, La, NowUtc, null);

    [Fact]
    public void Range_links_keep_the_current_tab_in_tabs_view() =>
        Assert.Equal("/dashboard?range=7d&tab=patterns",
            new DashboardState(Preset("30d"), DashboardState.TabsView, DashboardState.PatternsTab).Href(rangeKey: "7d"));

    [Fact]
    public void Custom_ranges_are_carried_as_dates()
    {
        var custom = RangeSelection.Parse(null, "2026-09-01", "2026-09-30", La, NowUtc, null);
        Assert.Equal("/dashboard?from=2026-09-01&to=2026-09-30&tab=recent",
            new DashboardState(custom, DashboardState.TabsView, DashboardState.RecentTab).Href());
    }

    [Fact]
    public void View_links_set_the_view_and_page_view_drops_the_tab()
    {
        var state = new DashboardState(Preset("month"), DashboardState.TabsView, DashboardState.PatternsTab);
        Assert.Equal("/dashboard?range=month&view=page", state.Href(view: DashboardState.PageView));
        Assert.Equal("/dashboard?range=month&view=tabs&tab=patterns", state.Href(view: DashboardState.TabsView));
    }

    [Fact]
    public void Overview_tab_is_left_out_of_links() =>
        Assert.Equal("/dashboard?range=30d",
            new DashboardState(Preset("30d"), DashboardState.TabsView, DashboardState.OverviewTab).Href());

    [Theory]
    [InlineData("page", "page")]
    [InlineData("tabs", "tabs")]
    [InlineData("TABS", null)]
    [InlineData("grid", null)]
    [InlineData(null, null)]
    public void NormalizeView_accepts_only_known_views(string? input, string? expected) =>
        Assert.Equal(expected, DashboardState.NormalizeView(input));

    [Theory]
    [InlineData("patterns", "patterns")]
    [InlineData("recent", "recent")]
    [InlineData("nope", "overview")]
    [InlineData(null, "overview")]
    public void NormalizeTab_falls_back_to_overview(string? input, string expected) =>
        Assert.Equal(expected, DashboardState.NormalizeTab(input));
}
