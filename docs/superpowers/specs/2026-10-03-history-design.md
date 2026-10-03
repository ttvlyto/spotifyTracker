# History browser: play log, detail pages, full ranked lists

**Date:** 2026-10-03
**Status:** Draft, awaiting review
**Sub-project:** 2 (after foundation, profiles and the stats dashboard; before the recap)
**Builds on:** `2026-10-02-dashboard-design.md` (branch `feature/dashboard`, not yet merged)

## Purpose

The history browser adds the "depth one click away" that the dashboard deliberately leaves out. Each signed-in family member can:

- browse their full play log, filter it by time range, text search, artist, album or track, and page through it
- open a page for any track, artist or album: their totals, first and last play, listening over time (by month or by week), top tracks for artists and albums, and recent plays
- open full ranked lists of tracks, artists or albums for a time range, linked from the dashboard's top lists through "See all"

Names on the dashboard become links to the detail pages.

### What the owner asked for

- **Play-log filters:** time range, text search, and one artist or album. Where a play came from and playlist filters are out.
- **Over-time chart:** both monthly and weekly views, with a switch between them.

### Assumptions (confirmed in brainstorming)

- Same look, themes and server rendering as the dashboard. No new libraries.
- Each person sees only their own listening, on every page.
- **Artwork:** only some albums and artists have an image (85 of 450 albums and 38 of 333 artists on 2026-10-03). A placeholder is shown otherwise.
- **Playlists:** they are stored only as URIs, with no names, so they are not part of this sub-project.

## Decisions

| Decision | Choice | Why |
|---|---|---|
| Log paging | Keyset cursors: `before` / `after` = a `played_at` instant | Stable while the poller adds plays every 30 minutes; uses the `(user_id, played_at)` PK index |
| Ranked-list paging | Numbered pages, 50 per page | The order doesn't shift for a fixed range |
| "Artist" on the log and detail pages | Primary artist (`position = 0`, lowest id), the same rule as the dashboard | Counts on artist pages match the dashboard's top artists |
| Over-time granularity | `?by=month` (default) or `?by=week`; weeks start Monday (`date_trunc('week')`, ISO) | Owner's choice |
| Detail totals | All time, not range-limited | A detail page answers "how much have I played this, ever" |
| Unplayed but known item | 200 with "You haven't played this yet." | Reachable from featured artists or shared links |
| Unknown id | 404 (the existing not-found page) | |

## Pages

### `/history`: the play log

**Query parameters:**
- `range`, `from`, `to`: exactly as on the dashboard (`RangeSelection`).
- `q`: search text.
- `artist`, `album`, `track`: catalog ids. `track` is used only by "See all plays" links.
- `before` / `after`: ISO-8601 UTC instants from a previous page's edge.

**Layout:**
- The `RangePicker` (reused, with its links pointing at `/history` and keeping the other filters).
- A search form: `<form method="get">` with `q` and a Search button. It keeps the range and filter as hidden fields.
- One filter chip per active artist, album or track filter, for example "Artist: The Strokes ✕". The ✕ removes that filter.
- A table: Song, Artist, Album, Length, Played. Song, artist and album link to their detail pages.
- **Newer** and **Older** links:
  - Older = `before=<oldest shown played_at>`.
  - Newer = `after=<newest shown played_at>`.
  - Each link only appears when there is a page that way.

**Page size:** 50.

**Search:**
- Trim and cap at 100 characters. If it is empty after trimming, it's ignored.
- It is a case-insensitive "contains" match on the track name, the album name, or **any** credited artist's name (not only the primary).
- `%`, `_` and `\` in the input are escaped and matched literally (`ILIKE … ESCAPE '\'`).

### `/history/tracks`, `/history/artists`, `/history/albums`: full ranked lists

- **Query parameters:** `range`/`from`/`to` and `page` (1-based).
- **Ranking:** the same queries and ordering as the dashboard's top lists, with `OFFSET (page-1)*50 LIMIT 50` and a total count.
- **Layout:** the range picker, the ranked list (rank numbers continue across pages), and Previous/Next links with "Page N of M".
- **Links:** names link to detail pages.

### `/track/{id}`, `/artist/{id}`, `/album/{id}`: detail pages

**Header:**
- the name, and artwork (album image for tracks and albums; artist image for artists) or a placeholder
- "Open in Spotify" → `https://open.spotify.com/{track|artist|album}/{escaped id}`
- tracks: the primary artist and album as links
- albums: the album type and release info when present (`NULLIF(…, '')`), and the most-played primary artist as a link

**Totals (all time):** plays, listening time (approx.), first played, last played (local time).

**Over time:**
- the column chart of plays per period
- a "By month | By week" switch (`?by=month|week`, default month)
- periods from the period containing the user's first play of this item through the current period, zero-filled
- labels: `MMM yyyy` for months, and `MMM d` (the Monday) for weeks

**Top tracks** (artist and album pages): the 10 most-played tracks, linked.

**Recent plays:** the 20 newest plays of this item, then "See all plays" → `/history?track=` (or `artist=` / `album=`) with `range=all`.

**Never played:** if the id exists in the catalog but this user has no plays of it, the page shows the header and "You haven't played this yet." There are no totals, chart or lists.

### Dashboard changes

- In `TopList`, `RecentPlays`, the history table and the ranked lists, names become links to their detail pages. Artist links use the primary artist id; tracks without one are shown unlinked.
- Each dashboard top list's title row gets "See all", linking to `/history/{tracks|artists|albums}` with the same range.

## Data access

`Queries/HistoryQueries.cs(Db db)` follows the same rules as the existing queries:
- explicit columns
- `p.user_id = @userId` on every play query
- half-open UTC ranges
- primary artist by LATERAL `LIMIT 1`
- parameterized search with an escaped pattern

**Play log**
- `GetPlaysAsync(userId, HistoryFilter filter, DateTime? beforeUtc, DateTime? afterUtc, int pageSize)` returns a `PlayPage(IReadOnlyList<PlayRow> Plays, bool HasOlder, bool HasNewer)`.
- `HistoryFilter` holds the `TimeRange`, search, artist id, album id and track id.
- It fetches `pageSize + 1` rows to know whether there is more:
  - no cursor or `before`: `played_at < @before`, newest first
  - `after`: `played_at > @after`, oldest first, then reversed
- `HasNewer` and `HasOlder` for the other direction come from a single `EXISTS` check.
- `PlayRow` gains `AlbumId` and `ArtistId` (already present) so rows can link.

**Catalog lookups** (no user filter; catalog tables are shared):
- `GetTrackAsync(id)` → `TrackInfo` (id, name, album id and name, image, primary artist id and name, duration)
- `GetArtistAsync(id)` → `ArtistInfo` (id, name, image)
- `GetAlbumAsync(id)` → `AlbumInfo` (id, name, image, type, release date, total tracks)
- Each returns null when the id is unknown.

**Item stats:** `GetItemStatsAsync(userId, ItemRef item)` → `ItemStats(Plays, ListeningMs, FirstPlayedUtc?, LastPlayedUtc?)`. `ItemRef` is (kind: track/artist/album, id), with artist meaning primary artist.

**Over time:** `GetOverTimeAsync(userId, ItemRef item, Granularity by, TimeZoneInfo tz, DateTime nowUtc)` returns `IReadOnlyList<PeriodBucket(DateOnly Start, int Plays, long ListeningMs)>`, zero-filled from the first play's period to the period containing `nowUtc`. Grouping uses `date_trunc(@by, p.played_at AT TIME ZONE @tz)::date`.

**Top tracks of an item:** `GetTopTracksForAsync(userId, ItemRef item, int limit)` returns `TopItem`s, with the dashboard's ordering.

**Ranked lists:** `StatsQueries` gains paged variants returning `RankedPage(IReadOnlyList<TopItem> Items, int Total)`:
- `GetTopTracksPageAsync`, `GetTopArtistsPageAsync` and `GetTopAlbumsPageAsync(userId, range, int page)`
- the same SQL as the existing top queries, with `OFFSET`/`LIMIT 50`
- a `count(*) OVER ()` total, or a separate count

**Artwork:** `ArtworkUrl.Safe(string? url)` returns the URL only when it is an absolute `https` URI; otherwise null, and the placeholder is shown.

## Error handling

| Situation | Behavior |
|---|---|
| Unknown track, artist or album id | 404 via the existing not-found page |
| Known item, no plays for this user | Header plus "You haven't played this yet." |
| Unparseable `before`/`after` | Ignored: first page |
| `page` < 1 or unparseable | Page 1 |
| `page` past the last page | "No more results." plus a link to page 1 |
| A cursor past the end of the log | "No more plays." plus a link to the newest page |
| Search longer than 100 characters | Truncated; wildcard characters matched literally |
| `artist`/`album`/`track` filter with an unknown id | Filter dropped; notice "Unknown {artist\|album\|track}, showing all plays" |
| Unknown `by` | Month |
| DB unreachable | "Can't reach the database right now. Try reloading." (same as the dashboard) |
| Postgres error | `/Error`, logged |
| Image URL not absolute https | Placeholder |

## Testing

**Seed additions** (no changes to existing rows' plays, so existing counts hold):
- `UPDATE` image URLs: `al_main` → `https://i.scdn.co/image/test-album`, `ar_main` → `https://i.scdn.co/image/test-artist`, and `ar_feat` → `http://insecure.example/x` (expected to show the placeholder).
- One extra catalog-only artist with no plays: `ar_unplayed`, "Unplayed Artist".

**Unit tests:**
- Search pattern escaping (`%`, `_`, `\`, trimming, truncation).
- `ArtworkUrl.Safe`.
- Cursor parsing.
- Period labels.
- Paging math ("Page N of M", rank numbers across pages).

**Integration tests (Testcontainers):**
- **Log:**
  - newest first
  - `before` and `after` paging across an exact page boundary, with no skip or repeat (using the 49-play batch and page size 10)
  - `HasOlder`/`HasNewer` correct at both ends
- **Search:**
  - matches a track name, an album name, and a featured (non-primary) artist name
  - case-insensitive
  - searching for `%` returns no plays, because no seeded name contains a literal `%`; this proves it is not a wildcard
- **Filters:**
  - artist, album and track filters, combined with range and search
  - another user's plays never appear
- **Item stats:** for main-user's `t_full`, `ar_main` and `al_main` (exact plays, listening and first/last); and for an unplayed artist (zeros or nulls).
- **Over time:**
  - by month and by week, zero-filled
  - weeks start on Monday
  - local grouping: the Sep 10 23:30 local play is in the week of Mon Sep 7, and in September
- **Top tracks of an artist and of an album.**
- **Ranked pages:** the order matches the dashboard top lists; `Total` is correct; page 2 is empty when the total is ≤ 50.

**Full-app tests (signed in):**
- `/history` renders. A search narrows the results. An artist chip appears, and removing it restores the full log. Older and Newer links round-trip.
- Detail pages:
  - a played track, artist and album show totals and a chart
  - `?by=week` switches the labels
  - the unplayed artist shows "You haven't played this yet."
  - an unknown id gives 404
- Artwork: the https image renders an `<img>`; the insecure one shows the placeholder.
- The dashboard links names to detail pages, and "See all" carries the range.
- The same track's page for fresh-user and main-user shows each one's own counts.

## Out of scope

- Playlist names, playlist filters, and filtering by where a play came from
- Editing or deleting plays
- Fuzzy or full-text search, and search across other users
- The recap (sub-project 3)
- Fetching missing artwork (the poller's job)
