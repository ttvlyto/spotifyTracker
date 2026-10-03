using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace SpotifyTracker.Auth;

// The profile cookie carries the users.id and the display name, nothing else.
public static class ProfileClaims
{
    public const string Scheme = CookieAuthenticationDefaults.AuthenticationScheme;

    public static ClaimsPrincipal CreatePrincipal(Profile profile) =>
        new(new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, profile.UserId.ToString()),
                new Claim(ClaimTypes.Name, profile.DisplayName),
            ],
            Scheme));

    public static Guid? GetUserId(ClaimsPrincipal? principal) =>
        principal?.Identity?.IsAuthenticated == true
        && Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : null;
}
