namespace SpotifyTracker.Domain;

// Image URLs come from the database; only absolute https URLs are ever rendered.
public static class ArtworkUrl
{
    public static string? Safe(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps ? uri.AbsoluteUri : null;
}
