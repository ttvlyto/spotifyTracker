using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace SpotifyTracker.Auth;

// The profile cookie carries the users.id, the display name and a fingerprint of the PIN hash it was issued against.
// Changing a profile's PIN hash changes the fingerprint, which signs out that profile's existing sessions.
public static class ProfileClaims
{
    public const string Scheme = CookieAuthenticationDefaults.AuthenticationScheme;

    public const string PinFingerprintClaim = "spotifytracker:pin";

    public static string Fingerprint(string pinHash) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(pinHash)))[..16];

    public static ClaimsPrincipal CreatePrincipal(Profile profile, string pinFingerprint) =>
        new(new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, profile.UserId.ToString()),
                new Claim(ClaimTypes.Name, profile.DisplayName),
                new Claim(PinFingerprintClaim, pinFingerprint),
            ],
            Scheme));

    public static string? GetPinFingerprint(ClaimsPrincipal? principal) =>
        principal?.FindFirstValue(PinFingerprintClaim);

    public static Guid? GetUserId(ClaimsPrincipal? principal) =>
        principal?.Identity?.IsAuthenticated == true
        && Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : null;
}
