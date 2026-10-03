namespace SpotifyTracker.Models;

public enum ItemKind { Track, Artist, Album }

// A track, artist or album by catalog id.
public sealed record ItemRef(ItemKind Kind, string Id);
