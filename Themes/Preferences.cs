namespace SpotifyTracker.Themes;

// Per-device display preferences, kept in cookies because the database is read-only.
// Cookie values are only ever compared against known values, never echoed into pages.
public static class Preferences
{
    public const string ThemeCookie = "stv-theme";
    public const string ViewCookie = "stv-view";

    public static CookieOptions CookieOptions() => new()
    {
        Path = "/",
        SameSite = SameSiteMode.Lax,
        HttpOnly = true,
        IsEssential = true,
        MaxAge = TimeSpan.FromDays(365),
    };
}
