using System;
using System.Collections.Generic;

namespace SpotifyStats.Data.Models;

public partial class TrackArtist
{
    public string TrackId { get; set; } = null!;

    public string ArtistId { get; set; } = null!;

    public short Position { get; set; }

    public virtual Artist Artist { get; set; } = null!;

    public virtual Track Track { get; set; } = null!;
}
