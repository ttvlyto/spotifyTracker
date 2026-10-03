using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using SpotifyTracker.Data;

namespace SpotifyTracker.Auth;

// Runs on every request with a profile cookie: the user must still exist and still have a PIN configured.
public sealed class SessionValidator(ProfileDirectory profiles, ILogger<SessionValidator> logger)
{
    public async Task ValidateAsync(CookieValidatePrincipalContext context)
    {
        Profile? profile;
        try
        {
            profile = ProfileClaims.GetUserId(context.Principal) is { } userId
                ? await profiles.FindByUserIdAsync(userId, context.HttpContext.RequestAborted)
                : null;
        }
        catch (Exception ex) when (DbErrors.IsUnavailable(ex))
        {
            // Keep the session; the page itself reports that the database is unreachable.
            logger.LogWarning(ex, "Database unavailable while validating a profile session");
            return;
        }

        if (profile is null || !PinUnchanged(context.Principal, profile))
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(ProfileClaims.Scheme);
        }
    }

    // A cookie issued before the PIN hash changed (or without a fingerprint) is no longer valid.
    private bool PinUnchanged(ClaimsPrincipal? principal, Profile profile) =>
        ProfileClaims.GetPinFingerprint(principal) is { } issued
        && profiles.PinHashFor(profile.SpotifyId) is { } hash
        && issued == ProfileClaims.Fingerprint(hash);
}
