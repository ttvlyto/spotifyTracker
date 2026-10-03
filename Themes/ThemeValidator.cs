using System.Text.RegularExpressions;

namespace SpotifyTracker.Themes;

// Format checks only (no accessibility rules). They matter because theme values are written into a <style> block.
public static partial class ThemeValidator
{
    public static readonly IReadOnlyList<string> ColorNames = new ThemeColors().All().Select(c => c.Name).ToList();

    public static bool IsHex(string? value) =>
        value is { Length: 7 } && value[0] == '#' && value.AsSpan(1).ContainsAnyExcept(HexDigits) is false;

    public static IReadOnlyList<string> Validate(Theme theme, IEnumerable<string> takenIds)
    {
        var errors = new List<string>();
        var label = string.IsNullOrEmpty(theme.Id) ? "(no id)" : theme.Id;

        if (!IdPattern().IsMatch(theme.Id ?? ""))
            errors.Add($"Theme '{label}': Id must be 1–40 characters of a-z, 0-9 or '-'");
        else if (takenIds.Contains(theme.Id, StringComparer.Ordinal))
            errors.Add($"Theme '{label}': Id is a duplicate");

        if (string.IsNullOrWhiteSpace(theme.Name) || theme.Name.Length > 40)
            errors.Add($"Theme '{label}': Name must be 1–40 characters");

        foreach (var (name, value) in (theme.Colors ?? new ThemeColors()).All())
        {
            if (string.IsNullOrEmpty(value))
                errors.Add($"Theme '{label}': {name} is missing");
            else if (!IsHex(value))
                errors.Add($"Theme '{label}': {name} '{value}' is not #rrggbb");
        }
        return errors;
    }

    private static readonly System.Buffers.SearchValues<char> HexDigits =
        System.Buffers.SearchValues.Create("0123456789abcdefABCDEF");

    [GeneratedRegex(@"^[a-z0-9-]{1,40}\z")]
    private static partial Regex IdPattern();
}
