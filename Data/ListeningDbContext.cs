using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;
using SpotifyStats.Data.Models;

namespace SpotifyStats.Data;

public partial class ListeningDbContext : DbContext
{
    public ListeningDbContext(DbContextOptions<ListeningDbContext> options)
        : base(options)
    {
    }

    public virtual DbSet<Album> Albums { get; set; }

    public virtual DbSet<Artist> Artists { get; set; }

    public virtual DbSet<Play> Plays { get; set; }

    public virtual DbSet<Track> Tracks { get; set; }

    public virtual DbSet<TrackArtist> TrackArtists { get; set; }

    public virtual DbSet<User> Users { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Album>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("albums_pkey");

            entity.ToTable("albums");

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.AlbumType).HasColumnName("album_type");
            entity.Property(e => e.FetchedAt)
                .HasDefaultValueSql("now()")
                .HasColumnName("fetched_at");
            entity.Property(e => e.ImageUrl).HasColumnName("image_url");
            entity.Property(e => e.Name).HasColumnName("name");
            entity.Property(e => e.ReleaseDate).HasColumnName("release_date");
            entity.Property(e => e.ReleaseDatePrecision).HasColumnName("release_date_precision");
            entity.Property(e => e.TotalTracks).HasColumnName("total_tracks");
        });

        modelBuilder.Entity<Artist>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("artists_pkey");

            entity.ToTable("artists");

            entity.HasIndex(e => e.FetchedAt, "artists_fetched_at_idx");

            entity.HasIndex(e => e.Genres, "artists_genres_idx").HasMethod("gin");

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.FetchedAt)
                .HasDefaultValueSql("now()")
                .HasColumnName("fetched_at");
            entity.Property(e => e.Followers).HasColumnName("followers");
            entity.Property(e => e.Genres)
                .HasDefaultValueSql("'{}'::text[]")
                .HasColumnName("genres");
            entity.Property(e => e.ImageUrl).HasColumnName("image_url");
            entity.Property(e => e.Name).HasColumnName("name");
            entity.Property(e => e.Popularity).HasColumnName("popularity");
        });

        modelBuilder.Entity<Play>(entity =>
        {
            entity.HasKey(e => new { e.UserId, e.PlayedAt }).HasName("plays_pkey");

            entity.ToTable("plays");

            entity.HasIndex(e => new { e.UserId, e.ContextUri }, "plays_context_idx").HasFilter("(context_uri IS NOT NULL)");

            entity.HasIndex(e => e.PlayedAt, "plays_played_at_idx");

            entity.HasIndex(e => new { e.UserId, e.TrackId }, "plays_user_track_idx");

            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.PlayedAt).HasColumnName("played_at");
            entity.Property(e => e.ContextType).HasColumnName("context_type");
            entity.Property(e => e.ContextUri).HasColumnName("context_uri");
            entity.Property(e => e.InsertedAt)
                .HasDefaultValueSql("now()")
                .HasColumnName("inserted_at");
            entity.Property(e => e.Raw)
                .HasColumnType("jsonb")
                .HasColumnName("raw");
            entity.Property(e => e.TrackId).HasColumnName("track_id");

            entity.HasOne(d => d.Track).WithMany(p => p.Plays)
                .HasForeignKey(d => d.TrackId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("plays_track_id_fkey");

            entity.HasOne(d => d.User).WithMany(p => p.Plays)
                .HasForeignKey(d => d.UserId)
                .HasConstraintName("plays_user_id_fkey");
        });

        modelBuilder.Entity<Track>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("tracks_pkey");

            entity.ToTable("tracks");

            entity.HasIndex(e => e.AlbumId, "tracks_album_id_idx");

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.AlbumId).HasColumnName("album_id");
            entity.Property(e => e.DurationMs).HasColumnName("duration_ms");
            entity.Property(e => e.Explicit).HasColumnName("explicit");
            entity.Property(e => e.FetchedAt)
                .HasDefaultValueSql("now()")
                .HasColumnName("fetched_at");
            entity.Property(e => e.Isrc).HasColumnName("isrc");
            entity.Property(e => e.Name).HasColumnName("name");
            entity.Property(e => e.Popularity).HasColumnName("popularity");

            entity.HasOne(d => d.Album).WithMany(p => p.Tracks)
                .HasForeignKey(d => d.AlbumId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("tracks_album_id_fkey");
        });

        modelBuilder.Entity<TrackArtist>(entity =>
        {
            entity.HasKey(e => new { e.TrackId, e.ArtistId }).HasName("track_artists_pkey");

            entity.ToTable("track_artists");

            entity.HasIndex(e => e.ArtistId, "track_artists_artist_id_idx");

            entity.Property(e => e.TrackId).HasColumnName("track_id");
            entity.Property(e => e.ArtistId).HasColumnName("artist_id");
            entity.Property(e => e.Position).HasColumnName("position");

            entity.HasOne(d => d.Artist).WithMany(p => p.TrackArtists)
                .HasForeignKey(d => d.ArtistId)
                .HasConstraintName("track_artists_artist_id_fkey");

            entity.HasOne(d => d.Track).WithMany(p => p.TrackArtists)
                .HasForeignKey(d => d.TrackId)
                .HasConstraintName("track_artists_track_id_fkey");
        });

        modelBuilder.Entity<User>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("users_pkey");

            entity.ToTable("users");

            entity.HasIndex(e => e.LastPolledAt, "users_due_for_poll_idx")
                .HasFilter("poll_enabled")
                .HasNullSortOrder(new[] { NullSortOrder.NullsFirst });

            entity.HasIndex(e => e.SpotifyId, "users_spotify_id_key").IsUnique();

            entity.Property(e => e.Id)
                .HasDefaultValueSql("gen_random_uuid()")
                .HasColumnName("id");
            entity.Property(e => e.Country).HasColumnName("country");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("now()")
                .HasColumnName("created_at");
            entity.Property(e => e.DisplayName).HasColumnName("display_name");
            entity.Property(e => e.Email).HasColumnName("email");
            entity.Property(e => e.LastPlayedAt).HasColumnName("last_played_at");
            entity.Property(e => e.LastPolledAt).HasColumnName("last_polled_at");
            entity.Property(e => e.PollEnabled)
                .HasDefaultValue(true)
                .HasColumnName("poll_enabled");
            entity.Property(e => e.PollFailures).HasColumnName("poll_failures");
            entity.Property(e => e.RefreshToken).HasColumnName("refresh_token");
            entity.Property(e => e.Scopes).HasColumnName("scopes");
            entity.Property(e => e.SpotifyId).HasColumnName("spotify_id");
            entity.Property(e => e.Timezone)
                .HasDefaultValueSql("'America/Los_Angeles'::text")
                .HasColumnName("timezone");
            entity.Property(e => e.UpdatedAt)
                .HasDefaultValueSql("now()")
                .HasColumnName("updated_at");
        });

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
