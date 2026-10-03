using System;
using System.Collections.Generic;

namespace SpotifyStats.Data.Models;

public partial class Play
{
    public Guid UserId { get; set; }

    public DateTime PlayedAt { get; set; }

    public string TrackId { get; set; } = null!;

    public string? ContextType { get; set; }

    public string? ContextUri { get; set; }

    public string? Raw { get; set; }

    public DateTime InsertedAt { get; set; }

    public virtual Track Track { get; set; } = null!;

    public virtual User User { get; set; } = null!;
}
