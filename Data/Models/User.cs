using System;
using System.Collections.Generic;

namespace SpotifyStats.Data.Models;

public partial class User
{
    public Guid Id { get; set; }

    public string SpotifyId { get; set; } = null!;

    public string? DisplayName { get; set; }

    public string? Email { get; set; }

    public string? Country { get; set; }

    public string? RefreshToken { get; set; }

    public List<string>? Scopes { get; set; }

    public DateTime? LastPolledAt { get; set; }

    public DateTime? LastPlayedAt { get; set; }

    public bool PollEnabled { get; set; }

    public int PollFailures { get; set; }

    public string Timezone { get; set; } = null!;

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public virtual ICollection<Play> Plays { get; set; } = new List<Play>();
}
