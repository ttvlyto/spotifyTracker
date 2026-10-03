using SpotifyTracker.Models;

namespace SpotifyTracker.Queries;

// SQL pieces shared by the query classes. Constants only: runtime values always go in parameters.
internal static class SqlFragments
{
    // The play's primary artist: position 0, lowest artist id, at most one row per play. Aliased `a`, joined on `t.id`.
    public const string PrimaryArtist = """
        LEFT JOIN LATERAL (
                SELECT ar.id, ar.name
                  FROM track_artists ta
                  JOIN artists ar ON ar.id = ta.artist_id
                 WHERE ta.track_id = t.id AND ta.position = 0
                 ORDER BY ar.id
                 LIMIT 1
               ) a ON true
        """;

    public const string TopOrder = "ORDER BY Plays DESC, ListeningMs DESC, Name ASC, Id ASC";

    // Which plays belong to an item. Artist means primary artist, so the query must join PrimaryArtist.
    public static string ItemCondition(ItemKind kind) => kind switch
    {
        ItemKind.Track => "t.id = @itemId",
        ItemKind.Album => "t.album_id = @itemId",
        ItemKind.Artist => "a.id = @itemId",
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };
}
