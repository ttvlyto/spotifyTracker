using SpotifyTracker.Themes;

namespace SpotifyTracker.Tests.Themes;

public class ThemeCssTests
{
    [Fact]
    public void Root_rule_lists_every_token_as_a_css_variable()
    {
        var css = ThemeCss.RootRule(ThemeCatalog.BuiltIn);
        Assert.StartsWith(":root{", css);
        Assert.Contains("--surface:#1e1e2e", css);
        Assert.Contains("--surface-raised:#313244", css);
        Assert.Contains("--text-muted:#a6adc8", css);
        Assert.Contains("--chart-bar:#89b4fa", css);
        Assert.Contains("color-scheme:dark", css);
        Assert.Contains("--bs-body-bg:var(--surface)", css);
        var tokens = new[] { "surface", "surface-raised", "border", "text", "text-muted", "accent", "chart-bar", "warning", "danger" };
        Assert.Equal(9, tokens.Count(t => css.Contains($"--{t}:#")));
    }
}
