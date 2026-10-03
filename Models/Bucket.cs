namespace SpotifyTracker.Models;

// One chart column: a local hour (0–23) or ISO weekday (1 = Mon … 7 = Sun).
public sealed record Bucket
{
    public int Key { get; init; }
    public int Plays { get; init; }
    public long ListeningMs { get; init; }
}
