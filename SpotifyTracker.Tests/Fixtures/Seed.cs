namespace SpotifyTracker.Tests.Fixtures;

// Small, hand-written data with known answers. All times are UTC.
// America/Los_Angeles is UTC-7 (PDT) throughout August–September 2026.
public static class Seed
{
    public static readonly Guid MainUserId = Guid.Parse("00000000-0000-0000-0000-000000000001");
    public static readonly Guid DisabledUserId = Guid.Parse("00000000-0000-0000-0000-000000000002");
    public static readonly Guid FreshUserId = Guid.Parse("00000000-0000-0000-0000-000000000003");
    public static readonly Guid QuietUserId = Guid.Parse("00000000-0000-0000-0000-000000000004");

    // 3 (first poll) + 50 (full batch) + 49 + 2 (midnight) + 4 (join edge cases)
    public const int MainPlayCount = 108;

    public const string Sql = """
        -- The disabled user is older, to prove the poll-enabled user wins.
        -- quiet-user has no display name and no plays.
        INSERT INTO public.users (id, spotify_id, display_name, refresh_token, poll_enabled, timezone, last_polled_at, created_at, updated_at) VALUES
          ('00000000-0000-0000-0000-000000000002', 'disabled-user', 'Disabled User', 'SECRET-DISABLED', false, 'America/New_York', NULL, '2026-01-01 00:00+00', '2026-01-01 00:00+00'),
          ('00000000-0000-0000-0000-000000000001', 'main-user', 'Main User', 'SECRET-MAIN', true, 'America/Los_Angeles', '2026-09-20 19:00+00', '2026-06-01 00:00+00', '2026-06-01 00:00+00'),
          ('00000000-0000-0000-0000-000000000003', 'fresh-user', 'Fresh User', 'SECRET-FRESH', true, 'America/Los_Angeles', '2026-09-25 04:00+00', '2026-09-25 00:00+00', '2026-09-25 00:00+00'),
          ('00000000-0000-0000-0000-000000000004', 'quiet-user', NULL, 'SECRET-QUIET', true, 'America/Los_Angeles', NULL, '2026-09-26 00:00+00', '2026-09-26 00:00+00');

        -- ar_b is inserted before ar_a so "first primary artist" can't come from insertion order.
        INSERT INTO public.artists (id, name, fetched_at) VALUES
          ('ar_main', 'Primary Artist', now()),
          ('ar_feat', 'Featured Artist', now()),
          ('ar_b', 'Duo B', now()),
          ('ar_a', 'Duo A', now());

        -- Old rows store '' instead of NULL.
        INSERT INTO public.albums (id, name, album_type, release_date, release_date_precision, total_tracks, fetched_at) VALUES
          ('al_main', 'Main Album', '', '', NULL, 10, now());

        INSERT INTO public.tracks (id, name, album_id, duration_ms, explicit, isrc, fetched_at) VALUES
          ('t_full', 'Full Batch Song', 'al_main', 180000, false, NULL, now()),
          ('t_feat', 'Feature Song', 'al_main', 245000, false, 'USXXX2600001', now()),
          ('t_noalbum', 'No Album Song', NULL, 200000, NULL, NULL, now()),
          ('t_noprimary', 'No Primary Song', 'al_main', 210000, false, NULL, now()),
          ('t_duo', 'Duo Song', 'al_main', 220000, false, NULL, now()),
          ('t_fresh', 'Fresh Song', 'al_main', 190000, false, NULL, now());

        INSERT INTO public.track_artists (track_id, artist_id, position) VALUES
          ('t_full', 'ar_main', 0),
          ('t_feat', 'ar_main', 0),
          ('t_feat', 'ar_feat', 1),
          ('t_noalbum', 'ar_main', 0),
          ('t_noprimary', 'ar_feat', 1),   -- no position-0 artist at all
          ('t_duo', 'ar_b', 0),            -- two position-0 artists
          ('t_duo', 'ar_a', 0),
          ('t_fresh', 'ar_main', 0);

        -- The main user's first poll: 3 plays. A first poll is never a gap.
        INSERT INTO public.plays (user_id, played_at, track_id, inserted_at) VALUES
          ('00000000-0000-0000-0000-000000000001', '2026-08-20 10:00+00', 't_full', '2026-08-20 12:00+00'),
          ('00000000-0000-0000-0000-000000000001', '2026-08-20 10:04+00', 't_full', '2026-08-20 12:00+00'),
          ('00000000-0000-0000-0000-000000000001', '2026-08-20 10:08+00', 't_full', '2026-08-20 12:00+00');

        -- A later poll inserted exactly 50 plays: Spotify's whole window was new, so earlier plays may be lost.
        INSERT INTO public.plays (user_id, played_at, track_id, inserted_at)
        SELECT '00000000-0000-0000-0000-000000000001',
               timestamptz '2026-09-01 00:00+00' + make_interval(mins => g * 4),
               't_full',
               timestamptz '2026-09-01 04:00+00'
          FROM generate_series(0, 49) AS g;

        -- 49 plays in one poll: not a gap.
        INSERT INTO public.plays (user_id, played_at, track_id, inserted_at)
        SELECT '00000000-0000-0000-0000-000000000001',
               timestamptz '2026-09-05 00:00+00' + make_interval(mins => g * 4),
               't_full',
               timestamptz '2026-09-05 04:00+00'
          FROM generate_series(0, 48) AS g;

        -- Either side of local midnight: 23:30 Sep 10 and 00:30 Sep 11 in Los Angeles.
        INSERT INTO public.plays (user_id, played_at, track_id, context_type, context_uri, inserted_at) VALUES
          ('00000000-0000-0000-0000-000000000001', '2026-09-11 06:30+00', 't_full', 'playlist', 'spotify:playlist:seed', '2026-09-11 08:00+00'),
          ('00000000-0000-0000-0000-000000000001', '2026-09-11 07:30+00', 't_full', NULL, NULL, '2026-09-11 08:00+00');

        -- Join edge cases; these are the main user's newest plays (t_feat is the newest).
        INSERT INTO public.plays (user_id, played_at, track_id, context_type, context_uri, inserted_at) VALUES
          ('00000000-0000-0000-0000-000000000001', '2026-09-20 18:00+00', 't_noalbum', NULL, NULL, '2026-09-20 19:00+00'),
          ('00000000-0000-0000-0000-000000000001', '2026-09-20 18:05+00', 't_noprimary', NULL, NULL, '2026-09-20 19:00+00'),
          ('00000000-0000-0000-0000-000000000001', '2026-09-20 18:10+00', 't_duo', NULL, NULL, '2026-09-20 19:00+00'),
          ('00000000-0000-0000-0000-000000000001', '2026-09-20 18:15+00', 't_feat', 'album', 'spotify:album:al_main', '2026-09-20 19:00+00');

        -- The disabled user's only play is newer than all of the main user's, to prove queries filter by user.
        INSERT INTO public.plays (user_id, played_at, track_id, inserted_at) VALUES
          ('00000000-0000-0000-0000-000000000002', '2026-09-21 12:00+00', 't_full', '2026-09-21 12:30+00');

        -- fresh-user's first (and only) poll returned a full 50-play window: a new user, not lost plays.
        INSERT INTO public.plays (user_id, played_at, track_id, inserted_at)
        SELECT '00000000-0000-0000-0000-000000000003',
               timestamptz '2026-09-25 00:00+00' + make_interval(mins => g * 4),
               't_fresh',
               timestamptz '2026-09-25 04:00+00'
          FROM generate_series(0, 49) AS g;

        -- Artwork for the history pages: an https album and artist image, plus one insecure URL that must show the placeholder.
        UPDATE public.albums SET image_url = 'https://i.scdn.co/image/test-album' WHERE id = 'al_main';
        UPDATE public.artists SET image_url = 'https://i.scdn.co/image/test-artist' WHERE id = 'ar_main';
        UPDATE public.artists SET image_url = 'http://insecure.example/x' WHERE id = 'ar_feat';

        -- A catalog-only artist that nobody has played.
        INSERT INTO public.artists (id, name, fetched_at) VALUES ('ar_unplayed', 'Unplayed Artist', now());
        """;
}
