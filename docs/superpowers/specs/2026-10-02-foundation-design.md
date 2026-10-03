# Foundation: data access, time handling, cleanup

**Date:** 2026-10-02
**Status:** Draft, awaiting review
**Sub-project:** 0 of 4 (foundation → stats dashboard → history browser → recap)

## Purpose

SpotifyTracker is a personal Blazor Server app (no sharing) over the `spotify_history`
PostgreSQL 17 database, which the Go `spotify-poller` fills every 30 minutes. Three
features will come later: a stats dashboard, a history browser with track/artist/album
pages, and an on-demand "Wrapped"-style recap for any date range.

This sub-project builds the layer those features share. It adds no new user-facing
features. When it's done:

- The app reads data through one read-only, SQL-first data layer (Dapper over
  `NpgsqlDataSource`). The stale EF Core scaffolding is gone.
- Every page gets "which user" and "which timezone" from one place, and timestamps
  convert correctly (fixing the current double conversion).
- The app cannot read `users.refresh_token`, and tests enforce that.
- Coverage gaps can be detected the same way everywhere.
- The existing Dashboard page shows recent plays with artist and album, in the
  user's local time, built on the new layer.
- The DB password no longer lives in the project folder, and SQL is covered by
  integration tests against a real Postgres 17.

## Current state (2026-10-02)

- .NET 10 Blazor Server app (`SpotifyTracker.csproj`), interactive server render mode.
- `Program.cs` registers `NpgsqlDataSource` from `ConnectionStrings:DefaultConnection`,
  which is a plaintext password in `appsettings.Development.json`. User secrets already
  hold the same connection string under `ConnectionStrings:Listening`.
- `Data/ListeningDbContext.cs` + `Data/Models/*` are EF scaffolding from before
  migration 002. They still map the dropped columns `artists.popularity`,
  `artists.followers` and `tracks.popularity`, they lack `users.last_error`, and they
  map `users.refresh_token`. The context is not registered and is unused.
- `Services/PlayHistoryService.cs` converts with a hardcoded `AT TIME ZONE
  'America/Los_Angeles'` and ignores its `limit` argument (hardcoded `LIMIT 30`).
  `Dashboard.razor` then calls `.ToLocalTime()` on the converted value, shifting it
  again. The artist column is never filled in.
- `ConfigurationHelper.cs` and the template pages `Counter`/`Weather` are unused.
- The live DB matches the schema doc after migration 002. The `spotifystats` role has
  `SELECT` only, but on the whole `users` table, **including `refresh_token`** (see
  "Database follow-up").

## Decisions

| Decision | Choice | Why |
|---|---|---|
| Data access | Dapper + hand-written SQL over the existing `NpgsqlDataSource` | The planned features are aggregates with timezone grouping, which is natural in SQL. Explicit column lists keep `refresh_token` out. The app is read-only and the poller owns the schema, so EF tracking and migrations add nothing. |
| EF Core | Removed | Stale, unused, and maps the secret column. |
| User resolution | Single-user `UserContext`, scoped per circuit | One user today, no login. Isolated so Spotify login can replace it later. |
| Tests | xUnit + Testcontainers (`postgres:17`) | Isolated and repeatable, doesn't touch `spotify-dev` or prod. |
| Gap signal | A poll batch (shared `inserted_at`) of 50 plays | Spotify only returns the last 50 plays, so a full batch means earlier plays may be missing. Silence alone isn't evidence of loss. |

## Architecture

```
SpotifyTracker/
  Program.cs                 -- DI wiring, connection string from ConnectionStrings:Listening
  Data/
    Db.cs                    -- opens connections from NpgsqlDataSource; Dapper query helpers
  Domain/
    TimeRange.cs             -- half-open [StartUtc, EndUtc) built from user-local dates
    Durations.cs             -- ms → "3h 12m" / "4:05" formatting
  Models/
    UserInfo.cs              -- record: Id, DisplayName, Timezone (string), LastPolledAt, LastPlayedAt, PollEnabled, LastError
    PlayRow.cs               -- record: PlayedAtUtc, TrackId, Track, ArtistId?, Artist?, Album?, DurationMs, ContextType?, ContextUri?
    PossibleGap.cs           -- record: BeforeUtc (oldest play of the full batch), DetectedAtUtc (its inserted_at)
  Queries/
    UserQueries.cs           -- GetPrimaryUserAsync()
    PlayQueries.cs           -- GetRecentPlaysAsync(userId, limit), GetPossibleGapsAsync(userId, TimeRange?)
  Services/
    UserContext.cs           -- resolves the user once per circuit; exposes UserInfo + TimeZoneInfo + ToLocal(DateTime utc)
  Components/Pages/Dashboard.razor   -- rewritten on the new layer
SpotifyTracker.Tests/
  schema.sql                 -- pg_dump --schema-only of the live DB (source-of-truth snapshot)
  Fixtures/PostgresFixture.cs
  Fixtures/Seed.cs
  ...tests
```

### Units

**`Db`** (`Data/Db.cs`): a thin wrapper around `NpgsqlDataSource`.
`QueryAsync<T>(sql, params)` and `QuerySingleOrDefaultAsync<T>(sql, params)` open a
connection, run the query through Dapper, and dispose the connection. It has no other
logic. Dapper is set to match snake_case columns
(`DefaultTypeMap.MatchNamesWithUnderscores = true`). Npgsql returns `timestamptz` as
`DateTime` with `Kind = Utc`, and models keep it that way.

**Query classes** (`Queries/*`): one class per area, registered as singletons (they're
stateless and only depend on `Db`). Each public method runs one SQL statement, and the
SQL is a `const string` next to the method. Rules:

- Always select explicit columns. No `SELECT *` anywhere. Never mention `refresh_token`.
- Always filter by `user_id = @userId`.
- Filter time on raw UTC `played_at` with half-open bounds
  (`played_at >= @startUtc AND played_at < @endUtc`) so the `played_at` index can be used.
- Normalize old empty strings in SQL: `NULLIF(al.album_type, '')`,
  `NULLIF(al.release_date, '')`.
- "Primary artist" means `track_artists.position = 0`. Queries join on that (the same
  way `play_detail` does) and never pick an arbitrary artist.

The foundation ships only:

- `UserQueries.GetPrimaryUserAsync()`: returns the `poll_enabled` user with the
  earliest `created_at`, or failing that the earliest user overall, or null.
- `PlayQueries.GetRecentPlaysAsync(userId, limit)`: the newest `limit` plays
  (default 50, clamped to 1–500) with track, primary artist, album and duration,
  ordered by `played_at DESC`.
- `PlayQueries.GetPossibleGapsAsync(userId, range?)`: one row per poll batch
  (`GROUP BY inserted_at`) with 50 or more plays, giving the batch's oldest
  `played_at` and its `inserted_at`. "Plays may be missing before `BeforeUtc`." If a
  range is given, only gaps whose `BeforeUtc` falls in it are returned.

Stats queries (top N, listening time, by hour/day) belong to sub-project 1. They will
follow the rules above, and they'll do local-time grouping in SQL with
`played_at AT TIME ZONE @tz`, where `@tz` is the IANA name from `users.timezone`.

**`UserContext`** (`Services/UserContext.cs`): scoped, which in Blazor Server means
one instance per circuit. `EnsureLoadedAsync()` calls `GetPrimaryUserAsync()` once and
caches the result. It exposes `User`, `TimeZone` (`TimeZoneInfo`) and
`ToLocal(DateTime utc)`. The timezone comes from `TimeZoneInfo.FindSystemTimeZoneById`
with the IANA id, which .NET supports on Linux. If the id is invalid, it logs a warning
and falls back to `America/Los_Angeles`. If no user exists, it throws
`NoUserException`.

**`TimeRange`** (`Domain/TimeRange.cs`): an immutable record `(DateTime StartUtc,
DateTime EndUtc)` with factory methods that take a `TimeZoneInfo` and a "now":

- `Today(tz, nowUtc)`
- `LastDays(int n, tz, nowUtc)` (n local days ending at the end of today)
- `ThisMonth(tz, nowUtc)`
- `Month(year, month, tz)`
- `LocalDates(DateOnly fromInclusive, DateOnly toInclusive, tz)`

A local date is converted at local midnight with `TimeZoneInfo.ConvertTimeToUtc`. If
midnight is invalid (in a DST gap), it moves forward to the first valid instant.
Callers pass `nowUtc` rather than reading the clock, which keeps the methods
testable. `Duration` is derived from the bounds.

**`Durations`** (`Domain/Durations.cs`): `FormatLong(long ms)` → `"3h 12m"` /
`"12m"` / `"45s"`, and `FormatTrack(int ms)` → `"4:05"`. Listening time is the sum of
`tracks.duration_ms` over plays (this assumes full plays). The UI labels it as
approximate.

### Timezone rules (all pages, all sub-projects)

1. Store and query in UTC. Range bounds are computed in C# from local dates
   (`TimeRange`).
2. Group by local hour or day in SQL using `AT TIME ZONE @tz`.
3. Display with `UserContext.ToLocal(utc)`. Never call `.ToLocalTime()` or
   `DateTime.Now`, because the server's timezone must not matter.

### Dashboard page (updated)

`/dashboard` shows a "Recently played" table with the columns Song, Artist, Album,
Length and Played. "Played" is local time formatted `MMM d, h:mm tt`. A line above
the table shows "Last synced: <local last_polled_at>". If the most recent possible gap
is within the last 7 days, a small notice says "Some plays before <local time> may be
missing (Spotify only keeps the last 50)." There are three states: loading, error
(inline message, see below) and data.

`Counter.razor`, `Weather.razor` and their nav links are removed.

## Error handling

- **No user row:** `UserContext` throws `NoUserException`, and the page shows "No
  Spotify user found in the database. Has the poller run?"
- **Invalid timezone in `users.timezone`:** log a warning and fall back to
  `America/Los_Angeles`. The page still works.
- **DB unreachable or query failure:** pages catch `NpgsqlException` and
  `TimeoutException` around their data load and show an inline "Can't reach the
  database right now. Try reloading." The exception is logged. There are no retries.
  Anything else goes to the existing `/Error` page.
- **NULL fields from LEFT JOINs** (no album, no primary artist): the models use
  nullable fields and the UI shows "—".

## Configuration and secrets

- `Program.cs` reads `ConnectionStrings:Listening`, which lives in user secrets in
  development (it's already there). If it's missing, startup fails with a message
  naming the key.
- The connection string is removed from `appsettings.Development.json`, and the file
  stays in `.gitignore` anyway.
- Packages: add `Dapper`. Remove `Microsoft.EntityFrameworkCore.Design` and
  `Npgsql.EntityFrameworkCore.PostgreSQL`. Keep `Npgsql.DependencyInjection`.
- Removed files: `Data/ListeningDbContext.cs`, `Data/Models/*`, `Models/Play.cs`,
  `Services/PlayHistoryService.cs`, `ConfigurationHelper.cs`,
  `Components/Pages/Counter.razor`, `Components/Pages/Weather.razor`.

## Testing

A new `SpotifyTracker.Tests` xUnit project references the app. `dotnet test` must pass
with Docker available.

**Unit tests** (no DB)
- `TimeRange`: the local-day bounds for `America/Los_Angeles` on a normal day; DST
  spring-forward (2027-03-14, a 23-hour day) and fall-back (2026-11-01, 25 hours);
  month boundaries; `LastDays(7)` covering exactly 7 local days; inputs whose `Kind`
  isn't UTC are rejected.
- `Durations` formatting edge cases (0, under a minute, over 24h).
- `UserContext` falls back when given an invalid timezone id.

**Integration tests** (Testcontainers `postgres:17`, one container per test run,
shared through a collection fixture)
- Setup: create the role `spotifystats` (LOGIN, test password), load `schema.sql`,
  then grant `spotifystats` `SELECT` on `albums`, `artists`, `tracks`,
  `track_artists`, `plays` and `play_detail`, and **only the column-level grant on
  `users`** (every column except `refresh_token`, the same list as in "Database
  follow-up"). The seed is inserted as superuser. **The app's queries run as
  `spotifystats`**, so the tests prove the app works with read-only access and never
  touches `refresh_token`, because Postgres would reject the query.
- The seed (`Seed.cs`) covers: two users (one with `poll_enabled = false`); a track
  with a primary and a featured artist; a track with no album; an album with
  `album_type = ''` and `release_date = ''`; plays at 23:30 and 00:30 local time on
  either side of midnight; a poll batch of exactly 50 plays (a gap) and one of 49 (no
  gap).
- Cases: `GetPrimaryUserAsync` picks the enabled user. `GetRecentPlaysAsync` returns
  the primary artist, nulls for the album-less track, newest-first ordering, and only
  the given user's plays, and it respects and clamps `limit`. `GetPossibleGapsAsync`
  returns the 50-batch only and respects the range.

**Guard test** (no DB): scans the app assembly's source `.cs`/`.razor` files and fails
if any contains `refresh_token` or `select *` (case-insensitive). This is a cheap,
early warning. The column grant in the integration fixture is the real enforcement.

**`schema.sql`**: generated with `pg_dump --schema-only --no-owner --no-acl` from the live DB as
`spotifystats` and committed. It's regenerated when the poller migrates. It holds no
data, secrets or grants; the fixture sets up the grants itself.

## Database follow-up (owner action, not part of this build)

Until this is applied, only the app code keeps `refresh_token` out of the app. Run
it as the `spotify` owner:

```sql
REVOKE SELECT ON users FROM spotifystats;
GRANT SELECT (id, spotify_id, display_name, email, country, scopes,
              last_polled_at, last_played_at, poll_enabled, poll_failures,
              last_error, timezone, created_at, updated_at)
  ON users TO spotifystats;
```

The integration tests already run under this grant, so the app will keep working
once it's applied. If a future migration adds a column to `users`, it has to be
added to this grant.

## Out of scope

Stats queries and charts (sub-project 1), search and drill-down pages (2), recap (3),
login and multiple users, writing to the DB, genre features (genres are empty), and
caching (the data is tiny).

## Local dev data

`spotify-dev` (Docker, `postgres:17`, port 5432) has a full restore of `prod.dump`
from 2026-10-03 in database `spotify_history`, with the roles `spotify` and
`spotifystats` as NOLOGIN. `users.refresh_token` has been set to NULL in this copy. Using it for local runs is optional. The default dev
connection stays the read-only prod connection in user secrets. `prod.dump` contains
the live refresh token and is git-ignored.
