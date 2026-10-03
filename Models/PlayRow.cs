namespace SpotifyTracker.Models;

// One play joined to its track, primary artist (position 0) and album.
// Artist/Album are null when the track has no primary artist or no album.
public sealed record PlayRow
{
    public DateTime PlayedAtUtc { get; init; }
    public string TrackId { get; init; } = "";
    public string Track { get; init; } = "";
    public string? ArtistId { get; init; }
    public string? Artist { get; init; }
    public string? AlbumId { get; init; }
    public string? Album { get; init; }
    public int DurationMs { get; init; }
    public string? ContextType { get; init; }
    public string? ContextUri { get; init; }
}
