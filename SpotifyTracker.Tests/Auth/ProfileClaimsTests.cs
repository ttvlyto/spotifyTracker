using System.Security.Claims;
using SpotifyTracker.Auth;

namespace SpotifyTracker.Tests.Auth;

public class ProfileClaimsTests
{
    [Fact]
    public void Principal_round_trips_the_user_id_and_name()
    {
        var id = Guid.NewGuid();
        var principal = ProfileClaims.CreatePrincipal(new Profile(id, "main-user", "Main User"));

        Assert.Equal(id, ProfileClaims.GetUserId(principal));
        Assert.Equal("Main User", principal.Identity!.Name);
        Assert.True(principal.Identity.IsAuthenticated);
        Assert.Equal(ProfileClaims.Scheme, principal.Identity.AuthenticationType);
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
