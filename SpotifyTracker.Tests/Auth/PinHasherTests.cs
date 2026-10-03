using SpotifyTracker.Auth;

namespace SpotifyTracker.Tests.Auth;

public class PinHasherTests
{
    [Theory]
    [InlineData("1234")]
    [InlineData("12345678")]
    [InlineData("0000")]
    public void Valid_pins(string pin) => Assert.True(PinHasher.IsValidPin(pin));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("123")]
    [InlineData("123456789")]
    [InlineData("12a4")]
    [InlineData("１２３４")] // full-width digits are not ASCII
    [InlineData(" 1234")]   // callers trim; the validator itself is strict
    public void Invalid_pins(string? pin) => Assert.False(PinHasher.IsValidPin(pin));

    [Fact]
    public void Hash_then_verify_round_trips()
    {
        var hash = PinHasher.Hash("2468");
        Assert.True(PinHasher.Verify(hash, "2468"));
        Assert.True(PinHasher.LooksValid(hash));
    }

    [Fact]
    public void Wrong_pin_does_not_verify() =>
        Assert.False(PinHasher.Verify(PinHasher.Hash("2468"), "2469"));

    [Fact]
    public void Same_pin_hashes_differently_each_time() =>
        Assert.NotEqual(PinHasher.Hash("2468"), PinHasher.Hash("2468"));

    [Fact]
    public void Hashing_an_invalid_pin_is_rejected() =>
        Assert.Throws<ArgumentException>(() => PinHasher.Hash("12"));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not base64!")]
    [InlineData("AQ==")] // V3 marker but far too short
    public void Unusable_hashes_never_verify(string? hash) => Assert.False(PinHasher.Verify(hash, "1234"));

    [Theory]
    [InlineData("")]
    [InlineData("not base64!")]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAAAA")] // base64 of zero bytes: wrong format marker
    public void LooksValid_rejects_malformed_hashes(string hash) => Assert.False(PinHasher.LooksValid(hash));
}
