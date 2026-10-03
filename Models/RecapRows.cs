namespace SpotifyTracker.Models;

// One local day's totals.
public sealed record DayTotal(DateOnly Day, int Plays, long ListeningMs);

// A track's plays on one local day (Track.Plays is that day's count).
public sealed record TrackDay(TopItem Track, DateOnly Day);
