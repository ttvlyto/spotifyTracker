using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using SpotifyTracker.Themes;

namespace SpotifyTracker.Tests.Themes;

public class ThemeCatalogTests
{
    private static ThemeCatalog Catalog(Dictionary<string, string?> settings) =>
        new(new ConfigurationBuilder().AddInMemoryCollection(settings).Build(), NullLogger<ThemeCatalog>.Instance);

    private static Dictionary<string, string?> ThemeSettings(int index, Theme theme)
    {
        var settings = new Dictionary<string, string?>
        {
            [$"Themes:List:{index}:Id"] = theme.Id,
            [$"Themes:List:{index}:Name"] = theme.Name,
            [$"Themes:List:{index}:Dark"] = theme.Dark ? "true" : "false",
        };
        foreach (var (name, value) in theme.Colors.All())
            settings[$"Themes:List:{index}:Colors:{name}"] = value;
        return settings;
    }

    private static Dictionary<string, string?> Merge(params Dictionary<string, string?>[] parts) =>
        parts.SelectMany(p => p).ToDictionary(kv => kv.Key, kv => kv.Value);

    [Fact]
    public void Valid_themes_are_listed_and_the_default_is_resolved()
    {
        var catalog = Catalog(Merge(
            ThemeSettings(0, ThemeValidatorTests.Valid("one")),
            ThemeSettings(1, ThemeValidatorTests.Valid("two")),
            new() { ["Themes:Default"] = "two" }));

        Assert.Equal(new[] { "one", "two" }, catalog.Valid.Select(t => t.Id));
        Assert.Equal("two", catalog.Default.Id);
    }

    [Fact]
    public void An_invalid_default_falls_back_to_the_first_valid_theme()
    {
        var catalog = Catalog(Merge(ThemeSettings(0, ThemeValidatorTests.Valid("one")), new() { ["Themes:Default"] = "missing" }));
        Assert.Equal("one", catalog.Default.Id);
    }

    [Fact]
    public void No_valid_themes_means_the_built_in_theme()
    {
        var catalog = Catalog(new());
        Assert.Equal(new[] { ThemeCatalog.BuiltIn }, catalog.Valid);
        Assert.Equal(ThemeCatalog.BuiltIn, catalog.Default);
    }

    [Fact]
    public void Unbindable_configuration_means_the_built_in_theme()
    {
        var settings = ThemeSettings(0, ThemeValidatorTests.Valid("one"));
        settings["Themes:List:0:Dark"] = "maybe";
        Assert.Equal(ThemeCatalog.BuiltIn, Catalog(settings).Default);
    }

    [Fact]
    public void One_unbindable_theme_does_not_drop_the_others()
    {
        var settings = Merge(ThemeSettings(0, ThemeValidatorTests.Valid("one")), ThemeSettings(1, ThemeValidatorTests.Valid("two")));
        settings["Themes:List:1:Dark"] = "maybe";
        Assert.Equal(new[] { "one" }, Catalog(settings).Valid.Select(t => t.Id));
    }

    [Fact]
    public void Invalid_and_duplicate_themes_are_excluded()
    {
        var broken = ThemeValidatorTests.Valid("broken") with { Colors = ThemeCatalog.BuiltIn.Colors with { Surface = "nope" } };
        var catalog = Catalog(Merge(
            ThemeSettings(0, ThemeValidatorTests.Valid("one")),
            ThemeSettings(1, broken),
            ThemeSettings(2, ThemeValidatorTests.Valid("one") with { Name = "Second one" })));
        Assert.Equal(new[] { "one" }, catalog.Valid.Select(t => t.Id));
        Assert.Equal("Test", catalog.Valid[0].Name);
    }

    [Fact]
    public void Resolve_returns_the_named_theme_or_the_default()
    {
        var catalog = Catalog(Merge(ThemeSettings(0, ThemeValidatorTests.Valid("one")), ThemeSettings(1, ThemeValidatorTests.Valid("two"))));
        Assert.Equal("two", catalog.Resolve("two").Id);
        Assert.Equal("one", catalog.Resolve("nope").Id);
        Assert.Equal("one", catalog.Resolve(null).Id);
    }

    [Fact]
    public void The_shipped_themes_file_is_valid()
    {
        var root = FindAppRoot();
        var config = new ConfigurationBuilder().AddJsonFile(Path.Combine(root, "themes.json"), optional: false).Build();
        var catalog = new ThemeCatalog(config, NullLogger<ThemeCatalog>.Instance);

        Assert.Equal(new[] { "catppuccin-mocha", "catppuccin-latte" }, catalog.Valid.Select(t => t.Id));
        Assert.Equal("catppuccin-mocha", catalog.Default.Id);
        Assert.Equal("#1e1e2e", catalog.Default.Colors.Surface);
    }

    private static string FindAppRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "SpotifyTracker.csproj")))
                return dir.FullName;
        throw new InvalidOperationException("Could not find SpotifyTracker.csproj above " + AppContext.BaseDirectory);
    }
}
