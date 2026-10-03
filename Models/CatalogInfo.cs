namespace SpotifyTracker.Models;

// Catalog rows are shared by everyone; these carry no per-user data.
public sealed record TrackInfo
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public string? AlbumId { get; init; }
    public string? Album { get; init; }
    public string? ImageUrl { get; init; }
    public string? ArtistId { get; init; }
    public string? Artist { get; init; }
    public int DurationMs { get; init; }
}

public sealed record ArtistInfo
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public string? ImageUrl { get; init; }
}

public sealed record AlbumInfo
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public string? ImageUrl { get; init; }
    public string? AlbumType { get; init; }
    public string? ReleaseDate { get; init; }
    public int? TotalTracks { get; init; }
}
