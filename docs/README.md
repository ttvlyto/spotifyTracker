# SpotifyTracker guide

SpotifyTracker is a Blazor web app (`Microsoft.NET.Sdk.Web`, net10.0) that shows a family's Spotify listening history. It does not talk to Spotify and does not write to the database. An external poller (not in this repo) fills PostgreSQL; this app reads it. For a short overview see the [top-level README](../README.md).

Contents: [Architecture](#architecture-and-request-flow) | [Configuration](#configuration) | [CLI commands](#cli-commands) | [Auth](#auth-and-lockout) | [Data layer](#data-layer) | [Routes](#pages-and-routes) | [Recap](#recap-card-pipeline) | [Themes](#themes) | [Layout](#project-layout) | [Testing](#testing) | [Deployment](#deployment-notes) | [Limitations](#known-limitations-and-open-questions) | [Background specs](#background-design-docs)

## Architecture and request flow

- One web project, `SpotifyTracker.csproj`, plus `SpotifyTracker.Tests`. Runtime packages are `Dapper` and `Npgsql.DependencyInjection`. There is no EF Core, no migrations and no Spotify client.
- The poller owns the schema and writes the data. The only Spotify touchpoints in the app are outbound links to `open.spotify.com` and artwork URLs read from the database (rendered only when they are absolute https URLs).
- The app uses Blazor Web App with `AddInteractiveServerRenderMode` mapped on `MapRazorComponents<App>`. No page declares `@rendermode`, so which parts actually run interactively was not confirmed (see limitations). Only `/dashboard` uses `[StreamRendering]`.

Typical page request:

1. Cookie authentication runs, and `SessionValidator` re-checks the profile against current config and the database.
2. The page calls `UserContext.EnsureLoadedAsync`, which loads the signed-in user and resolves their time zone.
3. The page reads the first play time, then `RangeSelection.Parse` turns the query string (`range`, `from`, `to`) into a UTC half-open `TimeRange`.
4. Query classes (`PlayQueries`, `StatsQueries`, `HistoryQueries`, `ItemQueries`, `CatalogQueries`, `RecapQueries`, `UserQueries`) run hand-written SQL through Dapper on the `spotifystats` connection.
5. Results are immutable records rendered by Razor components. Times are converted to the user's zone with `UserContext.ToLocal`.

Middleware order: (non-Development only) exception handler `/Error` and HSTS; status-code re-execute to `/not-found`; HTTPS redirection; authentication; authorization; antiforgery; static assets (anonymous). A fallback authorization policy requires an authenticated user on every endpoint unless it is marked anonymous.

Error handling on pages: a missing user shows "No Spotify user found in the database. Has the poller run?"; an unreachable database shows "Can't reach the database right now. Try reloading."; any other error (for example a permission error) goes to `/Error` outside Development, where the exception handler is installed (Program.cs); in Development the exception is not routed to `/Error`.

## Configuration

Names only. Never commit values; use user secrets or environment variables (`__` replaces `:`).

| Key | Required | Purpose |
|---|---|---|
| `ConnectionStrings:Listening` | Yes | Npgsql connection string for the `spotifystats` role. Startup throws if it is missing or blank. |
| `Profiles:<spotify_id>:PinHash` | One per profile | PIN hash produced by `hash-pin`. Read from configuration on each use, so sources that reload take effect without a restart; environment variables need a restart. |
| `Themes:Default`, `Themes:List:<n>:{Id,Name,Dark,Colors}` | No | Provided by `themes.json`. See [Themes](#themes). |
| `Logging:LogLevel:*`, `AllowedHosts` | No | In `appsettings.json` (Default=Information, Microsoft.AspNetCore=Warning, AllowedHosts=`*`). |
| `ASPNETCORE_ENVIRONMENT` | No | Anything other than `Development` enables the `/Error` handler and HSTS. |

Sources: `appsettings.json`, user secrets (loaded in Development; `UserSecretsId` is in the csproj), environment variables, and the optional `themes.json`. `.gitignore` excludes `appsettings.Development.json`, `appsettings.Production.json`, `appsettings.Local*.json`, `*.dump` and `*.sql.gz`; the `.gitignore` comments say Production may hold PIN hashes.

## CLI commands

Both run through `Program.cs` before the web server starts.

### `dotnet run -- hash-pin`

Prompts twice for a PIN (4-8 ASCII digits). Prompts go to stderr and input is hidden unless stdin is redirected. On success it prints `Hash: <hash>` on stdout followed by instructions for storing it with `dotnet user-secrets set "Profiles:<spotify_id>:PinHash" ...`, the environment variable `Profiles__<spotify_id>__PinHash`, or `appsettings.Production.json`. It ends with two more lines: a tip to start the command with a space so it stays out of shell history, and `Find spotify_ids with: dotnet run -- list-users`.

Exit codes: 0 success; 1 invalid PIN or the two entries differ; 2 extra arguments. It runs before any host is built, so it needs no database.

### `dotnet run -- list-users`

Builds the host (so `ConnectionStrings:Listening` must be set and the database reachable) and prints a tab-separated header line (`spotify_id`, `display_name`, `PIN`), then one tab-separated line per user: `spotify_id`, display name (`(none)` if null), and whether a PIN hash is `set` or `not set`. Use it to find the `<spotify_id>` for the `Profiles` key.

## Auth and lockout

There is no Spotify login. Sign-in is per profile with a PIN.

1. An unauthenticated request to a protected route redirects to `/profiles`.
2. `/profiles` lists profiles that have a configured PIN hash and whose `spotify_id` exists in `users`, sorted by display name. If there are none it shows "No profiles set up yet." This also appears when configured ids match no database user.
3. `/profiles/{spotifyId}` takes the PIN. A PIN that is not 4-8 digits is rejected with a message and does not count as a failure. A wrong PIN counts as a failure. Success signs in and redirects to the local `ReturnUrl` or `/dashboard`.
4. Lockout: 5 failures lock that profile for 15 minutes. The lock is per profile, not per IP, held in memory, and reset by a restart or a successful sign-in.
5. Cookie `.SpotifyTracker.Profile`: HttpOnly, SameSite=Lax, `SecurePolicy=SameAsRequest`, 30 days, sliding. Claims carry the user id, display name and a PIN fingerprint (first 16 hex characters of SHA-256 of the hash).
6. On every cookie request `SessionValidator` signs the user out if the user is gone, the PIN hash was removed, or the fingerprint no longer matches (so changing a PIN invalidates existing sessions). If the database is unavailable the session is kept.
7. Redirect targets (`ReturnUrl`) must pass `LocalUrl.IsLocal`: start with `/`, not `//` or `/\`, no control characters.
8. Logout is a form `POST /logout` ("Switch profile" in the layout).

`POST /logout` and `POST /theme` are anonymous but validate the antiforgery token and return 400 on failure.

## Data layer

PostgreSQL through `NpgsqlDataSource` and Dapper, with hand-written SQL and explicit `AS PascalCase` aliases. `Db` exposes `QueryAsync<T>` and `QuerySingleOrDefaultAsync<T>`. The app issues no INSERT, UPDATE or DELETE. Preferences live in cookies.

Schema: the poller owns it. `SpotifyTracker.Tests/schema.sql` is a `pg_dump --schema-only` snapshot (PostgreSQL 17.11) used by tests. Tables: `albums`, `artists`, `plays` (PK `user_id`+`played_at`), `track_artists`, `tracks`, `users`; view `play_detail`.

Role and grants: the app connects as role `spotifystats`. `schema.sql` contains no grants. The test fixture (`PostgresFixture.cs`) creates the role with `SELECT` on albums, artists, tracks, track_artists, plays and play_detail, and column-level `SELECT` on `users` for every column except `refresh_token`.

### The refresh_token guard

`users.refresh_token` is a secret the app never needs. The app protects itself in code: `UserQueries` selects eight explicit columns, `UserInfo` has no token field, and `GuardTests` scans app `.cs` and `.razor` files and fails on `refresh_token`, `RefreshToken`, `select *`, wildcard projections and several local-time APIs (`DateTime.Now`, `.ToLocalTime(`, `TimeZoneInfo.Local`, and similar), including in comments. Whether the live database restricts the column is not verifiable from this repo. Treat the code guard as the only enforcement unless you have applied the column-level grant yourself.

### Query classes

| Class | Role |
|---|---|
| `UserQueries` | user by id, by spotify ids, list |
| `PlayQueries` | recent plays; possible-gap detection |
| `StatsQueries` | summary, top lists and pages, by hour and weekday (zero-filled), first play |
| `HistoryQueries` | keyset-paged play log with ILIKE search on track, album and artist |
| `ItemQueries` | per-item stats, over-time buckets (month or ISO week), top tracks for an item |
| `CatalogQueries` | track, artist and album lookup (no user filter) |
| `RecapQueries` | biggest day, play days, new artists, on repeat, distinct albums |

Conventions: "primary artist" is `track_artists.position = 0` (lowest artist id). Listening time is the sum of `tracks.duration_ms` per play, not actual play length (the UI says "approx."). Ranking order is plays, then listening time, then name, then id. `DbErrors.IsUnavailable` treats connection-class errors and timeouts as "unavailable", not query errors.

### Gap detection

Plays are grouped by `inserted_at` (one poll). A group of 50 or more plays (Spotify's recently-played limit) is a possible gap, ignoring each user's first poll. The dashboard shows a notice using the newest gap in range.

### Time handling

All stored times are UTC. `TimeRange` is half-open `[StartUtc, EndUtc)` and requires UTC kinds. Local-day grouping is done in SQL with `AT TIME ZONE`. The user's zone comes from `users.timezone`, falling back to `America/Los_Angeles` with a warning if it cannot be resolved.

## Pages and routes

| Route | Auth | Notes |
|---|---|---|
| `/` | required | Placeholder text ("Welcome to your new app."). |
| `/dashboard` | required | Query `range`, `from`, `to`, `view` (`page`/`tabs`), `tab` (`overview`/`patterns`/`recent`). Writes cookie `stv-view`. |
| `/history` | required | Play log, 50 per page, keyset paging. Query `range`, `from`, `to`, `q`, `artist`, `album`, `track`, `before`, `after`. Unknown filter id shows a notice and is ignored. |
| `/history/{tracks\|artists\|albums}` | required | Ranked list, 50 per page. Query `range`, `from`, `to`, `page` (clamped 1..100000). Other list names give not-found. |
| `/track/{id}`, `/artist/{id}`, `/album/{id}` | required | Item detail. Query `by` (`month` default, or `week`). Unknown id gives not-found. |
| `/recap` | required | Query `range`, `from`, `to`. Shows "Nothing to recap for this period yet." when there are no plays. |
| `/themes/try` | required | Theme playground; nothing is persisted. |
| `/profiles`, `/profiles/{spotifyId}` | anonymous | Picker and PIN form. |
| `/not-found`, `/Error` | anonymous | Status and error pages. |
| `POST /logout`, `POST /theme` | anonymous | See Auth and Themes. |

Range keys: `today`, `7d`, `30d` (default), `month`, `lastmonth`, `year`, `all`, `custom`. `range` wins over `from`/`to`. Custom dates are `yyyy-MM-dd`, at most 20 years, and `to` may not be after today. Invalid input falls back to the last 30 days with the notice "Invalid range, showing last 30 days".

## Recap card pipeline

`RecapCards.All` (in `Components/Recap/RecapCards.cs`) lists cards in display order: TotalTime, Compared, TopArtist, TopSongs, TopAlbum, Clock, BiggestDay, Streak, Discoveries, OnRepeat, Variety, Outro. Each entry pairs a loader (`RecapCard<TModel>` in `Services/Recap/Cards`), a model record, and a view component (`Components/Recap/Cards/*View.razor`).

`RecapService.LoadAsync` builds a `RecapContext` (including a `ComparisonPeriod` of equal length immediately before the range, null for `all` or when there is no earlier data) and runs each loader in order. A null model hides that card. A loader exception that is neither cancellation nor database-unavailable is logged and that card is skipped. `RecapResult.IsEmpty` is true when the summary has zero plays. `RecapCardHost` picks the view with `RecapCards.ViewFor(modelType)`.

Loaders are stateless singletons: they take everything from `RecapContext` and must not inject scoped services. To add a card, write the loader, model and view, then add one `Card<...>()` line to `All`. Example hide rule: the streak card is hidden when the longest streak is under 2 days (`StreakCard.MinDays`).

## Themes

`themes.json` at the repo root is an optional configuration source with reload on change. It ships `catppuccin-mocha` (dark, default) and `catppuccin-latte` (light), each with nine colors: Surface, SurfaceRaised, Border, Text, TextMuted, Accent, ChartBar, Warning, Danger.

Validation (`ThemeValidator`): id matches `^[a-z0-9-]{1,40}$` and is unique; name is 1-40 characters; every color is strictly `#rrggbb`. Invalid themes are skipped with a one-time warning. If none are valid the built-in `builtin` theme (Mocha colors) is used; if `Themes:Default` names an unknown theme the first valid one is used. A `themes.json` that fails to load is silently ignored.

Selection: the theme picker posts to `POST /theme` with form field `id`. An unknown id returns 400 "Unknown theme."; otherwise the cookie `stv-theme` is set and the user is redirected to the local `returnUrl` or `/`. `App.razor` resolves the cookie against the catalog and writes the CSS variables into a `<style>` tag and `data-bs-theme` on `<html>`.

Cookies `stv-theme` and `stv-view`: Path `/`, SameSite=Lax, HttpOnly, essential, max age 365 days.

## Project layout

```
Program.cs            entry point, DI, pipeline, CLI dispatch
Auth/                 PinHasher, LoginThrottle, ProfileDirectory, SessionValidator, ProfileClaims, LocalUrl
Commands/             HashPinCommand, ListUsersCommand
Components/           Layout, Pages, Stats, History, Recap (Razor)
Data/                 Db, DbErrors
Domain/               pure logic: TimeRange, RangeSelection, ComparisonPeriod, Streaks, Cursor, ...
Models/               immutable records
Queries/              SQL query classes
Services/             UserContext, DashboardData, ItemDetailData, Recap/
Themes/               catalog, validator, CSS, preferences, playground
wwwroot/              app.css, js/theme-try.js, lib/bootstrap
themes.json           theme definitions
SpotifyTracker.Tests/ xUnit tests, schema.sql, fixtures
docs/superpowers/     design specs and plans
```

## Testing

```sh
dotnet test SpotifyTracker.Tests
```

Docker is required: `PostgresFixture` starts `postgres:17.11` with Testcontainers, creates the `spotifystats` role, loads `schema.sql`, applies the column grant and seeds data. `AppFactory` runs the real app in environment `Testing` with in-memory configuration. Test folders: Auth, Commands, Components, Data, Domain, Queries, Services, Themes, Web, plus `GuardTests.cs`. The suite was not run while writing this guide, so its pass state is unverified.

## Deployment notes

The repo has no Dockerfile, compose file, CI workflow or proxy config. What the code implies:

- Provide `ConnectionStrings__Listening` and `Profiles__<spotify_id>__PinHash` through environment variables, or use `appsettings.Production.json` (gitignored).
- Set `ASPNETCORE_ENVIRONMENT` to something other than `Development` for the error page and HSTS.
- HTTPS redirection is always on. The auth cookie uses `SameAsRequest`, and `Program.cs` does not configure forwarded headers. Behind a TLS-terminating proxy, the cookie's secure flag and the redirect depend on how the proxy is set up, which the repo does not cover.
- Lockout state is in memory and is lost on restart.
- The poller must be running separately; without it the app shows the "Has the poller run?" message.

## Known limitations and open questions

- Production grants: whether `spotifystats` in the live database has the column-level grant (no `refresh_token`) cannot be determined from the code. The foundation spec describes the live grant as whole-table with the column grant pending.
- The poller, its deployment and the migrations that produce `schema.sql` are not in this repo. The foundation spec mentions "migration 002", but no migration files exist here.
- Render modes: not confirmed which components run interactively versus static server rendering.
- Reverse proxy and forwarded-header behavior is unspecified.
- `/` still shows project-template text and `/Error` has template wording.
- The test suite's pass state and some view components, chart helpers and CSS were not reviewed for this guide.

## Background design docs

These specs and plans are useful background but predate some changes. Where they disagree with the code, trust the code.

- Foundation: [spec](superpowers/specs/2026-10-02-foundation-design.md), [plan](superpowers/plans/2026-10-02-foundation.md)
- Profiles: [spec](superpowers/specs/2026-10-02-profiles-design.md), [plan](superpowers/plans/2026-10-02-profiles.md)
- Dashboard: [spec](superpowers/specs/2026-10-02-dashboard-design.md), [plan](superpowers/plans/2026-10-02-dashboard.md)
- History: [spec](superpowers/specs/2026-10-03-history-design.md), [plan](superpowers/plans/2026-10-03-history.md)
- Recap: [spec](superpowers/specs/2026-10-03-recap-design.md), [plan](superpowers/plans/2026-10-03-recap.md)

Known differences:

- The foundation spec calls the connection string `ConnectionStrings:DefaultConnection` in its "current state" section; the code reads `ConnectionStrings:Listening`.
- The foundation spec lists `UserQueries.GetPrimaryUserAsync()`, a single-user `UserContext` with no login, and per-circuit user resolution. The code has `GetUserByIdAsync`, `GetUsersBySpotifyIdsAsync` and `ListUsersAsync`, and a scoped `UserContext` that resolves the user from the signed-in profile cookie.
- The foundation spec's `PlayRow` field list omits `AlbumId`, which the play queries select.
- The dashboard spec lists range keys without `lastmonth`; the code has it.
- The dashboard spec suggests the theme playground is open to anyone; in code `/themes/try` requires sign-in (only `POST /theme` is anonymous).
- An untracked local `notes.txt` mentions an Entity Framework model; the code has no EF. The foundation spec, which describes removing EF, matches the code.
- The recap spec says the streak card is hidden under 2 days; this matches `StreakCard.MinDays = 2`.
