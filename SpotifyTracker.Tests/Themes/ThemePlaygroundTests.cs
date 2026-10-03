using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using SpotifyTracker.Themes;

namespace SpotifyTracker.Tests.Themes;

public class ThemePlaygroundTests
{
    private static Func<string, string?> Query(Dictionary<string, string> values) =>
        key => values.TryGetValue(key, out var v) ? v : null;

    [Theory]
    [InlineData("Night Owl", "night-owl")]
    [InlineData("  Café ☕ Latte!! ", "caf-latte")]
    [InlineData("!!!", "my-theme")]
    [InlineData("A very long theme name that keeps going on", "a-very-long-theme-name-that-keeps-going-")]
    public void Ids_are_derived_from_names(string name, string id) => Assert.Equal(id, ThemePlayground.DeriveId(name));

    [Fact]
    public void Valid_query_colors_are_used_and_others_fall_back_to_the_current_theme()
    {
        var theme = ThemePlayground.Build(Query(new() { ["surface"] = "#000000", ["text"] = "javascript:alert(1)" }), ThemeCatalog.BuiltIn);
        Assert.Equal("#000000", theme.Colors.Surface);
        Assert.Equal(ThemeCatalog.BuiltIn.Colors.Text, theme.Colors.Text);
    }

    [Fact]
    public void Name_defaults_and_dark_follows_the_query_or_the_current_theme()
    {
        var unnamed = ThemePlayground.Build(Query(new()), ThemeCatalog.BuiltIn);
        Assert.Equal("My theme", unnamed.Name);
        Assert.Equal("my-theme", unnamed.Id);
        Assert.True(unnamed.Dark);

        var light = ThemePlayground.Build(Query(new() { ["name"] = "Night Owl", ["dark"] = "false" }), ThemeCatalog.BuiltIn);
        Assert.Equal(("Night Owl", "night-owl", false), (light.Name, light.Id, light.Dark));
    }

    [Fact]
    public void Json_output_loads_back_through_the_real_theme_catalog()
    {
        var theme = ThemePlayground.Build(Query(new() { ["name"] = "Night Owl", ["surface"] = "#000000" }), ThemeCatalog.BuiltIn);
        var json = $$"""{ "Themes": { "Default": "night-owl", "List": [ {{ThemePlayground.ToJson(theme)}} ] } }""";

        var config = new ConfigurationBuilder().AddJsonStream(new MemoryStream(System.Text.Encoding.UTF8.GetBytes(json))).Build();
        var catalog = new ThemeCatalog(config, NullLogger<ThemeCatalog>.Instance);

        Assert.Equal("night-owl", catalog.Default.Id);
        Assert.Equal("#000000", catalog.Default.Colors.Surface);
    }
}
