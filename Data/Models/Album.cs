using System;
using System.Collections.Generic;

namespace SpotifyStats.Data.Models;

public partial class Album
{
    public string Id { get; set; } = null!;

    public string Name { get; set; } = null!;

    public string? AlbumType { get; set; }

    public string? ReleaseDate { get; set; }

    public string? ReleaseDatePrecision { get; set; }

    public int? TotalTracks { get; set; }

    public string? ImageUrl { get; set; }

    public DateTime FetchedAt { get; set; }

    public virtual ICollection<Track> Tracks { get; set; } = new List<Track>();
}
