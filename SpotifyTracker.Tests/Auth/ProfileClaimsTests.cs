using System.Security.Claims;
using SpotifyTracker.Auth;

namespace SpotifyTracker.Tests.Auth;

public class ProfileClaimsTests
{
    [Fact]
    public void Principal_round_trips_the_user_id_and_name()
    {
        var id = Guid.NewGuid();
        var principal = ProfileClaims.CreatePrincipal(new Profile(id, "main-user", "Main User"), "test");

        Assert.Equal(id, ProfileClaims.GetUserId(principal));
        Assert.Equal("Main User", principal.Identity!.Name);
        Assert.True(principal.Identity.IsAuthenticated);
        Assert.Equal(ProfileClaims.Scheme, principal.Identity.AuthenticationType);
    }

    [Fact]
    public void Pin_fingerprint_round_trips_through_the_principal()
    {
        var principal = ProfileClaims.CreatePrincipal(new Profile(Guid.NewGuid(), "main-user", "Main User"), "abc123");

        Assert.Equal("abc123", ProfileClaims.GetPinFingerprint(principal));
        Assert.Null(ProfileClaims.GetPinFingerprint(new ClaimsPrincipal(new ClaimsIdentity())));
        Assert.Null(ProfileClaims.GetPinFingerprint(null));
    }

    [Fact]
    public void Fingerprint_is_16_hex_characters_stable_and_input_specific()
    {
        var one = ProfileClaims.Fingerprint("hash-one");

        Assert.Matches("^[0-9a-f]{16}$", one);
        Assert.Equal(one, ProfileClaims.Fingerprint("hash-one"));
        Assert.NotEqual(one, ProfileClaims.Fingerprint("hash-two"));
    }

    [Fact]
    public void Anonymous_principal_has_no_user_id()
    {
        Assert.Null(ProfileClaims.GetUserId(new ClaimsPrincipal(new ClaimsIdentity())));
        Assert.Null(ProfileClaims.GetUserId(null));
    }

    [Fact]
    public void Malformed_user_id_claim_is_ignored()
    {
        var identity = new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "not-a-guid")], ProfileClaims.Scheme);
        Assert.Null(ProfileClaims.GetUserId(new ClaimsPrincipal(identity)));
    }
}
