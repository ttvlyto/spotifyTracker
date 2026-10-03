using System;
using System.Collections.Generic;

namespace SpotifyStats.Data.Models;

public partial class Track
{
    public string Id { get; set; } = null!;

    public string Name { get; set; } = null!;

    public string? AlbumId { get; set; }

    public int DurationMs { get; set; }

    public bool? Explicit { get; set; }

    public short? Popularity { get; set; }

    public string? Isrc { get; set; }

    public DateTime FetchedAt { get; set; }

    public virtual Album? Album { get; set; }

    public virtual ICollection<Play> Plays { get; set; } = new List<Play>();

    public virtual ICollection<TrackArtist> TrackArtists { get; set; } = new List<TrackArtist>();
}
