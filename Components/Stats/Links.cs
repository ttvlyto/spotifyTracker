using System.Globalization;
using SpotifyTracker.Domain;
using SpotifyTracker.Models;

namespace SpotifyTracker.Components.Stats;

// Every in-app and Spotify URL the history and dashboard pages render. Ids and values are always escaped.
public static class Links
{
    public static string Path(ItemKind kind) => kind switch
    {
        ItemKind.Track => "track",
        ItemKind.Artist => "artist",
        _ => "album",
    };

    public static string For(ItemKind kind, string id) => $"/{Path(kind)}/{Uri.EscapeDataString(id)}";

    public static string Spotify(ItemKind kind, string id) => $"https://open.spotify.com/{Path(kind)}/{Uri.EscapeDataString(id)}";

    public static IReadOnlyList<(string Name, string Value)> RangeFields(RangeSelection range) =>
        range.Key == RangeSelection.CustomKey
            ? [("from", Date(range.FromLocal)), ("to", Date(range.ToLocal))]
            : [("range", range.Key)];

    public static string RangeQuery(RangeSelection range) =>
        string.Join("&", RangeFields(range).Select(f => f.Name + "=" + Uri.EscapeDataString(f.Value)));

    public static string Ranked(string list, RangeSelection range, int page = 1) =>
        $"/history/{list}?{RangeQuery(range)}" + (page > 1 ? "&page=" + page.ToString(CultureInfo.InvariantCulture) : "");

    public static string AllPlaysOf(ItemKind kind, string id) => $"/history?range=all&{Path(kind)}={Uri.EscapeDataString(id)}";

    private static string Date(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
