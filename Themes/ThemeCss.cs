using System.Text.RegularExpressions;

namespace SpotifyTracker.Themes;

// Turns a validated theme into CSS custom properties. Only call with themes that passed ThemeValidator:
// the values go into a <style> block or a style attribute as-is.
public static partial class ThemeCss
{
    public static string CssName(string colorName) =>
        "--" + WordBoundary().Replace(colorName, "-").ToLowerInvariant();

    public static string Variables(Theme theme) =>
        string.Join(";", theme.Colors.All().Select(c => $"{CssName(c.Name)}:{c.Value}"))
        + $";color-scheme:{(theme.Dark ? "dark" : "light")}";

    public static string RootRule(Theme theme) => ":root{" + Variables(theme) + "}";

    [GeneratedRegex("(?<=[a-z])(?=[A-Z])")]
    private static partial Regex WordBoundary();
}
