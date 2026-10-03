namespace SpotifyTracker.Models;

// Totals for one user and one range. Listening time assumes every play was a full play.
public sealed record StatsSummary
{
    public int Plays { get; init; }
    public int DistinctTracks { get; init; }
    public int DistinctArtists { get; init; }
    public long ListeningMs { get; init; }
}
