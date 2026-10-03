using SpotifyTracker.Queries;
using SpotifyTracker.Tests.Fixtures;

namespace SpotifyTracker.Tests.Queries;

[Collection(DbCollection.Name)]
public class CatalogQueriesTests(PostgresFixture pg)
{
    private CatalogQueries Catalog => new(pg.Db);

    [Fact]
    public async Task Track_lookup_includes_album_artwork_and_primary_artist()
    {
        var t = await Catalog.GetTrackAsync("t_feat");
        Assert.NotNull(t);
        Assert.Equal(("Feature Song", "al_main", "Main Album"), (t.Name, t.AlbumId, t.Album));
        Assert.Equal(("ar_main", "Primary Artist"), (t.ArtistId, t.Artist));
        Assert.Equal("https://i.scdn.co/image/test-album", t.ImageUrl);
        Assert.Equal(245000, t.DurationMs);
    }

    [Fact]
    public async Task Track_without_album_or_primary_artist_has_nulls()
    {
        var noAlbum = await Catalog.GetTrackAsync("t_noalbum");
        Assert.Null(noAlbum!.AlbumId);
        Assert.Null(noAlbum.ImageUrl);
        var noPrimary = await Catalog.GetTrackAsync("t_noprimary");
        Assert.Null(noPrimary!.ArtistId);
    }

    [Fact]
    public async Task Unknown_ids_return_null()
    {
        Assert.Null(await Catalog.GetTrackAsync("nope"));
        Assert.Null(await Catalog.GetArtistAsync("nope"));
        Assert.Null(await Catalog.GetAlbumAsync("nope"));
    }

    [Fact]
    public async Task Artist_and_album_lookups()
    {
        Assert.Equal("https://i.scdn.co/image/test-artist", (await Catalog.GetArtistAsync("ar_main"))!.ImageUrl);
        Assert.Equal("Unplayed Artist", (await Catalog.GetArtistAsync("ar_unplayed"))!.Name);

        var album = await Catalog.GetAlbumAsync("al_main");
        Assert.Equal("Main Album", album!.Name);
        Assert.Null(album.AlbumType);   // '' in the data
        Assert.Null(album.ReleaseDate); // '' in the data
        Assert.Equal(10, album.TotalTracks);
    }

    [Fact]
    public async Task Album_artist_is_the_most_common_primary_artist_of_its_tracks() =>
        Assert.Equal("ar_main", (await Catalog.GetAlbumArtistAsync("al_main"))!.Id);
}
