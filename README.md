# SpotifyTracker

A small ASP.NET Core (Blazor) web app for browsing your own Spotify listening history. It is a read-only viewer: an external poller (not part of this repo) writes plays into a PostgreSQL database, and this app reads them.

## Features

- **Dashboard** (`/dashboard`): summary tiles, top tracks/artists/albums, listening patterns by hour and weekday, recent plays, and a notice when a poll may have missed plays. Date range presets or a custom range.
- **History browser** (`/history`): searchable, filterable play log, ranked lists of tracks, artists and albums, and detail pages for each track, artist and album.
- **Recap** (`/recap`): a card-by-card summary of a period (total time, top artist/songs/album, listening clock, biggest day, streak, new discoveries, and more).
- **Profiles with PIN sign-in**: several people can share one install. Each picks a profile and enters a 4-8 digit PIN. Repeated wrong PINs lock the profile temporarily.
- **Themes**: color themes defined in `themes.json`, chosen per browser via a cookie, with a playground at `/themes/try`.

## Prerequisites

- .NET 10 SDK (the project targets `net10.0`).
- A PostgreSQL database already populated by the poller, and a role named `spotifystats` with read access (see the guide).
- Docker, only to run the tests.

## Quick start

From the repo root:

```sh
# 1. Point the app at the database (stored in user secrets, not in the repo)
dotnet user-secrets set "ConnectionStrings:Listening" "<Npgsql connection string for the spotifystats role>"

# 2. Find the spotify_id of each user, then create a PIN hash for a profile
dotnet run -- list-users
dotnet run -- hash-pin
dotnet user-secrets set "Profiles:<spotify_id>:PinHash" "<hash printed by hash-pin>"

# 3. Run
dotnet run
```

With the default launch profile the app listens on http://localhost:5213. Open it and pick your profile.

The app refuses to start if `ConnectionStrings:Listening` is missing.

## Tests

```sh
dotnet test SpotifyTracker.Tests
```

Integration tests start a `postgres:17.11` container with Testcontainers, so Docker must be running.

## Documentation

See [docs/README.md](docs/README.md) for architecture, configuration, auth, the data layer, routes, the recap pipeline, themes, deployment notes and known limitations.
