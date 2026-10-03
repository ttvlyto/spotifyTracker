using System.Collections.Concurrent;

namespace SpotifyTracker.Themes;

// Themes come from configuration (themes.json, reloaded on change). Invalid entries are skipped with a warning;
// with no valid theme at all, the built-in Mocha theme is used so the site always renders.
public sealed class ThemeCatalog(IConfiguration configuration, ILogger<ThemeCatalog> logger)
{
    public const string SectionName = "Themes";

    public static readonly Theme BuiltIn = new()
    {
        Id = "builtin",
        Name = "Built-in (Mocha)",
        Dark = true,
        Colors = new ThemeColors
        {
            Surface = "#1e1e2e", SurfaceRaised = "#313244", Border = "#45475a",
            Text = "#cdd6f4", TextMuted = "#a6adc8", Accent = "#89b4fa",
            ChartBar = "#89b4fa", Warning = "#f9e2af", Danger = "#f38ba8",
        },
    };

    private readonly ConcurrentDictionary<string, byte> _logged = new(StringComparer.Ordinal);

    public IReadOnlyList<Theme> Valid => Load().Valid;

    public Theme Default => Load().Default;

    public Theme Resolve(string? id)
    {
        var (valid, fallback) = Load();
        return valid.FirstOrDefault(t => string.Equals(t.Id, id, StringComparison.Ordinal)) ?? fallback;
    }

    private (IReadOnlyList<Theme> Valid, Theme Default) Load()
    {
        var section = configuration.GetSection(SectionName);
        var valid = new List<Theme>();
        foreach (var child in section.GetSection("List").GetChildren())
        {
            Theme? theme;
            try
            {
                theme = child.Get<Theme>();
            }
            catch (InvalidOperationException ex)
            {
                LogOnce(LogLevel.Warning, $"Theme entry {child.Key} could not be read ({ex.Message}); skipped");
                continue;
            }
            if (theme is null) continue;

            var errors = ThemeValidator.Validate(theme, valid.Select(v => v.Id));
            if (errors.Count == 0)
                valid.Add(theme);
            else
                foreach (var error in errors) LogOnce(LogLevel.Warning, error);
        }

        if (valid.Count == 0)
        {
            LogOnce(LogLevel.Error, "No valid themes configured; using the built-in theme");
            return ([BuiltIn], BuiltIn);
        }

        var defaultId = section["Default"];
        var chosen = valid.FirstOrDefault(t => string.Equals(t.Id, defaultId, StringComparison.Ordinal));
        if (chosen is null)
        {
            LogOnce(LogLevel.Warning, $"Default theme '{defaultId}' is not a valid theme; using '{valid[0].Id}'");
            chosen = valid[0];
        }
        return (valid, chosen);
    }

    private void LogOnce(LogLevel level, string message)
    {
        if (_logged.TryAdd(message, 0))
            logger.Log(level, "{Message}", message);
    }
}
