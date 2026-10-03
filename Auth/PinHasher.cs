using Microsoft.AspNetCore.Identity;

namespace SpotifyTracker.Auth;

// PINs are 4–8 ASCII digits, stored only as PasswordHasher (PBKDF2, salted) hashes.
public static class PinHasher
{
    private sealed class ProfileUser;

    private static readonly PasswordHasher<ProfileUser> Hasher = new();
    private static readonly ProfileUser Marker = new();

    public static bool IsValidPin(string? pin) =>
        pin is { Length: >= 4 and <= 8 } && pin.All(char.IsAsciiDigit);

    // True when the string has PasswordHasher's V3 shape: base64, long enough, format marker 0x01.
    public static bool LooksValid(string? hash)
    {
        if (string.IsNullOrWhiteSpace(hash) || hash.Length > 512) return false;
        Span<byte> bytes = stackalloc byte[hash.Length];
        return Convert.TryFromBase64String(hash, bytes, out var written) && written > 13 && bytes[0] == 0x01;
    }

    public static string Hash(string pin)
    {
        if (!IsValidPin(pin)) throw new ArgumentException("PIN must be 4–8 digits.", nameof(pin));
        return Hasher.HashPassword(Marker, pin);
    }

    public static bool Verify(string? hash, string? pin) =>
        pin is not null
        && LooksValid(hash)
        && Hasher.VerifyHashedPassword(Marker, hash!, pin) != PasswordVerificationResult.Failed;
}
