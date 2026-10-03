using SpotifyTracker.Data;
using SpotifyTracker.Models;

namespace SpotifyTracker.Queries;

// Lookups in the shared catalog (tracks, artists, albums). No user filter: these tables hold no per-user data.
public sealed class CatalogQueries(Db db)
{
    private const string TrackSql = $"""
        SELECT t.id          AS Id,
               t.name        AS Name,
               al.id         AS AlbumId,
               al.name       AS Album,
               al.image_url  AS ImageUrl,
               a.id          AS ArtistId,
               a.name        AS Artist,
               t.duration_ms AS DurationMs
          FROM tracks t
          LEFT JOIN albums al ON al.id = t.album_id
          {SqlFragments.PrimaryArtist}
         WHERE t.id = @id
        """;

    private const string ArtistSql = """
        SELECT id        AS Id,
               name      AS Name,
               image_url AS ImageUrl
          FROM artists
         WHERE id = @id
        """;

    private const string AlbumSql = """
        SELECT id                       AS Id,
               name                     AS Name,
               image_url                AS ImageUrl,
               NULLIF(album_type, '')   AS AlbumType,
               NULLIF(release_date, '') AS ReleaseDate,
               total_tracks             AS TotalTracks
          FROM albums
         WHERE id = @id
        """;

    // The most common primary artist among the album's tracks in the catalog.
    private const string AlbumArtistSql = $"""
        SELECT a.id   AS Id,
               a.name AS Name
          FROM tracks t
          {SqlFragments.PrimaryArtist}
         WHERE t.album_id = @id
           AND a.id IS NOT NULL
         GROUP BY a.id, a.name
         ORDER BY count(*) DESC, a.id ASC
         LIMIT 1
        """;

    public Task<TrackInfo?> GetTrackAsync(string id, CancellationToken ct = default) =>
        db.QuerySingleOrDefaultAsync<TrackInfo>(TrackSql, new { id }, ct);

    public Task<ArtistInfo?> GetArtistAsync(string id, CancellationToken ct = default) =>
        db.QuerySingleOrDefaultAsync<ArtistInfo>(ArtistSql, new { id }, ct);

    public Task<AlbumInfo?> GetAlbumAsync(string id, CancellationToken ct = default) =>
        db.QuerySingleOrDefaultAsync<AlbumInfo>(AlbumSql, new { id }, ct);

    public Task<ArtistInfo?> GetAlbumArtistAsync(string albumId, CancellationToken ct = default) =>
        db.QuerySingleOrDefaultAsync<ArtistInfo>(AlbumArtistSql, new { id = albumId }, ct);
}
