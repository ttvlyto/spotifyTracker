using System.Collections.Concurrent;
using SpotifyTracker.Models;
using SpotifyTracker.Queries;

namespace SpotifyTracker.Auth;

// Profiles = users with a usable PIN hash under Profiles:<spotify_id>:PinHash.
// Configuration is read on every call, so adding or removing a PIN takes effect without a restart.
public sealed class ProfileDirectory(UserQueries users, IConfiguration configuration, ILogger<ProfileDirectory> logger)
{
    public const string SectionName = "Profiles";

    private readonly ConcurrentDictionary<string, byte> _warned = new(StringComparer.Ordinal);

    public IReadOnlyDictionary<string, string> ConfiguredHashes()
    {
        var hashes = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var entry in configuration.GetSection(SectionName).GetChildren())
        {
            var hash = entry["PinHash"];
            if (PinHasher.LooksValid(hash))
                hashes[entry.Key] = hash!;
            else
                WarnOnce($"hash:{entry.Key}", "Profile {SpotifyId} has a blank or malformed PIN hash; it is hidden", entry.Key);
        }
        return hashes;
    }

    public string? PinHashFor(string spotifyId) => ConfiguredHashes().GetValueOrDefault(spotifyId);

    public async Task<IReadOnlyList<Profile>> ListAsync(CancellationToken ct = default)
    {
        var configured = ConfiguredHashes().Keys.ToList();
        if (configured.Count == 0) return [];

        var found = await users.GetUsersBySpotifyIdsAsync(configured, ct);
        foreach (var missing in configured.Except(found.Select(u => u.SpotifyId), StringComparer.Ordinal))
            WarnOnce($"user:{missing}", "Profile {SpotifyId} has no matching user in the database; it is hidden", missing);

        return found.Select(ToProfile)
            .OrderBy(p => p.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(p => p.SpotifyId, StringComparer.Ordinal)
            .ToList();
    }

    public async Task<Profile?> FindAsync(string spotifyId, CancellationToken ct = default)
    {
        if (PinHashFor(spotifyId) is null) return null;
        var found = await users.GetUsersBySpotifyIdsAsync([spotifyId], ct);
        return found.Count == 1 ? ToProfile(found[0]) : null;
    }

    public async Task<Profile?> FindByUserIdAsync(Guid userId, CancellationToken ct = default)
    {
        var user = await users.GetUserByIdAsync(userId, ct);
        return user is not null && PinHashFor(user.SpotifyId) is not null ? ToProfile(user) : null;
    }

    private static Profile ToProfile(UserInfo user) =>
        new(user.Id, user.SpotifyId, string.IsNullOrWhiteSpace(user.DisplayName) ? user.SpotifyId : user.DisplayName);

    private void WarnOnce(string key, string message, string spotifyId)
    {
        if (_warned.TryAdd(key, 0))
            logger.LogWarning(message, spotifyId);
    }
}
