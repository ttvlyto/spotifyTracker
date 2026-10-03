namespace SpotifyTracker.Models;

// The current user as the web app sees it. Deliberately has no OAuth token field.
public sealed record UserInfo
{
    public Guid Id { get; init; }
    public string SpotifyId { get; init; } = "";
    public string? DisplayName { get; init; }
    public string Timezone { get; init; } = "";
    public DateTime? LastPolledAt { get; init; }
    public DateTime? LastPlayedAt { get; init; }
    public bool PollEnabled { get; init; }
    public string? LastError { get; init; }
}
