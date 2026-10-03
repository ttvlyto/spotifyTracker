namespace SpotifyTracker.Auth;

// A user who can sign in. Deliberately holds no PIN hash, so logging a Profile can't leak one.
public sealed record Profile(Guid UserId, string SpotifyId, string DisplayName);
