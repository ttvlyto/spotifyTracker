using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace SpotifyTracker.Themes;

// Backs /themes/try: builds a preview theme from the query string (only strict #rrggbb values are taken) and
// renders it as a themes.json "List" entry. Nothing is ever stored.
public static partial class ThemePlayground
{
    public const string DefaultName = "My theme";

    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static string QueryKey(string colorName) => colorName.ToLowerInvariant();

    // Matches theme-try.js: lowercase, runs of non [a-z0-9] become '-', trim '-', at most 40 characters.
    public static string DeriveId(string name)
    {
        var id = NonIdChars().Replace(name.ToLowerInvariant(), "-").Trim('-');
        if (id.Length > 40) id = id[..40];
        return id.Length == 0 ? "my-theme" : id;
    }

    public static Theme Build(Func<string, string?> query, Theme current)
    {
        var rawName = query("name")?.Trim();
        var name = string.IsNullOrEmpty(rawName) ? DefaultName : rawName;
        if (name.Length > 40) name = name[..40];

        var dark = query("dark") switch { "true" => true, "false" => false, _ => current.Dark };
        var c = current.Colors;

        string Pick(string colorName, string fallback) =>
            query(QueryKey(colorName)) is { } value && ThemeValidator.IsHex(value) ? value.ToLowerInvariant() : fallback.ToLowerInvariant();

        return new Theme
        {
            Id = DeriveId(name),
            Name = name,
            Dark = dark,
            Colors = new ThemeColors
            {
                Surface = Pick(nameof(ThemeColors.Surface), c.Surface),
                SurfaceRaised = Pick(nameof(ThemeColors.SurfaceRaised), c.SurfaceRaised),
                Border = Pick(nameof(ThemeColors.Border), c.Border),
                Text = Pick(nameof(ThemeColors.Text), c.Text),
                TextMuted = Pick(nameof(ThemeColors.TextMuted), c.TextMuted),
                Accent = Pick(nameof(ThemeColors.Accent), c.Accent),
                ChartBar = Pick(nameof(ThemeColors.ChartBar), c.ChartBar),
                Warning = Pick(nameof(ThemeColors.Warning), c.Warning),
                Danger = Pick(nameof(ThemeColors.Danger), c.Danger),
            },
        };
    }

    public static string ToJson(Theme theme) => JsonSerializer.Serialize(new
    {
        theme.Id,
        theme.Name,
        theme.Dark,
        Colors = new
        {
            theme.Colors.Surface, theme.Colors.SurfaceRaised, theme.Colors.Border,
            theme.Colors.Text, theme.Colors.TextMuted, theme.Colors.Accent,
            theme.Colors.ChartBar, theme.Colors.Warning, theme.Colors.Danger,
        },
    }, Json);

    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex NonIdChars();
}
