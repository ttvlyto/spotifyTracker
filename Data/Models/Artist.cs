using System;
using System.Collections.Generic;

namespace SpotifyStats.Data.Models;

public partial class Artist
{
    public string Id { get; set; } = null!;

    public string Name { get; set; } = null!;

    public List<string> Genres { get; set; } = null!;

    public short? Popularity { get; set; }

    public int? Followers { get; set; }

    public string? ImageUrl { get; set; }

    public DateTime FetchedAt { get; set; }

    public virtual ICollection<TrackArtist> TrackArtists { get; set; } = new List<TrackArtist>();
}
