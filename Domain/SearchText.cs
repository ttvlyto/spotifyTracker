namespace SpotifyTracker.Domain;

// Free-text search input for the play log.
public static class SearchText
{
    public const int MaxLength = 100;

    public static string? Normalize(string? raw)
    {
        var text = raw?.Trim();
        if (string.IsNullOrEmpty(text)) return null;
        return text.Length > MaxLength ? text[..MaxLength] : text;
    }

    // A "contains" pattern for ILIKE ... ESCAPE '\': the user's \, % and _ match literally.
    public static string ContainsPattern(string text) =>
        "%" + text.Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_") + "%";
}
