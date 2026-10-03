namespace SpotifyTracker.Auth;

// Guards post-login redirects: only same-site paths like "/dashboard" are followed.
public static class LocalUrl
{
    public static bool IsLocal(string? url) =>
        !string.IsNullOrEmpty(url)
        && url[0] == '/'
        && (url.Length == 1 || (url[1] != '/' && url[1] != '\\'))
        && !url.Any(c => c < 0x20 || c == 0x7F);

    public static string OrDefault(string? url, string fallback) => IsLocal(url) ? url! : fallback;
}
