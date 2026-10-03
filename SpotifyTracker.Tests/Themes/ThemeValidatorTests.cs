using SpotifyTracker.Themes;

namespace SpotifyTracker.Tests.Themes;

public class ThemeValidatorTests
{
    internal static Theme Valid(string id = "test-theme") => ThemeCatalog.BuiltIn with { Id = id, Name = "Test" };

    [Fact]
    public void A_complete_theme_is_valid() => Assert.Empty(ThemeValidator.Validate(Valid(), []));

    [Fact]
    public void The_built_in_theme_is_valid() => Assert.Empty(ThemeValidator.Validate(ThemeCatalog.BuiltIn, []));

    [Fact]
    public void A_missing_color_is_reported()
    {
        var theme = Valid() with { Colors = Valid().Colors with { TextMuted = "" } };
        Assert.Equal(new[] { "Theme 'test-theme': TextMuted is missing" }, ThemeValidator.Validate(theme, []));
    }

    [Theory]
    [InlineData("blue")]
    [InlineData("#12345")]
    [InlineData("#12345g")]
    public void A_non_hex_color_is_reported(string value)
    {
        var theme = Valid() with { Colors = Valid().Colors with { Accent = value } };
        Assert.Equal(new[] { $"Theme 'test-theme': Accent '{value}' is not #rrggbb" }, ThemeValidator.Validate(theme, []));
    }

    [Theory]
    [InlineData("")]
    [InlineData("Has Caps")]
    [InlineData("abc\n")]
    [InlineData("this-id-is-far-too-long-to-be-accepted-ok")]
    public void A_bad_id_is_reported(string id) =>
        Assert.Contains(ThemeValidator.Validate(Valid() with { Id = id }, []),
            e => e.EndsWith("Id must be 1–40 characters of a-z, 0-9 or '-'", StringComparison.Ordinal));

    [Fact]
    public void A_duplicate_id_is_reported() =>
        Assert.Equal(new[] { "Theme 'test-theme': Id is a duplicate" }, ThemeValidator.Validate(Valid(), ["test-theme"]));

    [Theory]
    [InlineData("")]
    [InlineData("A name that is much longer than forty characters")]
    public void A_bad_name_is_reported(string name) =>
        Assert.Equal(new[] { "Theme 'test-theme': Name must be 1–40 characters" }, ThemeValidator.Validate(Valid() with { Name = name }, []));
}
