namespace SpotifyTracker.Models;

// A poll returned Spotify's full 50-play window, so plays before BeforeUtc may be missing.
public sealed record PossibleGap
{
    public DateTime BeforeUtc { get; init; }
    public DateTime DetectedAtUtc { get; init; }
}
