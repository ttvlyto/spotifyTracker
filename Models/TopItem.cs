namespace SpotifyTracker.Models;

// One row of a top list (track, artist or album). Detail is the artist line, when there is one.
public sealed record TopItem
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public string? Detail { get; init; }
    public int Plays { get; init; }
    public long ListeningMs { get; init; }
}
