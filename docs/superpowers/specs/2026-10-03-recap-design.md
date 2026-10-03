# Recap: an on-demand "Wrapped"-style story of your listening

**Date:** 2026-10-03
**Status:** Draft, awaiting review
**Sub-project:** 3 (after foundation, profiles, the stats dashboard and the history browser)
**Builds on:** `2026-10-03-history-design.md` (branch `feature/history`, not yet merged)

## Purpose

Each signed-in family member can open `/recap` at any time and scroll a short, fun story of their listening for a chosen period. Each fact is a big card: total time, top artist, top songs, listening clock, streaks, discoveries and more. Nothing is shared or exported.

### What the owner asked for

- A "cool way to recap your music whenever". No sharing.
- **Layout:** one scrolling page of cards, not click-through slides.
- **The 12 cards** listed below.
- **Modularity:** it must be easy to add more cards over time.

### Assumptions (confirmed in brainstorming)

- Same look, themes and server rendering as the rest of the app. No new libraries and no JavaScript.
- Each person sees only their own listening.
- **Data available:** about two months of history (since 2026-08-05) at the time of writing, about 2,300 plays per user.

## Decisions

| Decision | Choice | Why |
|---|---|---|
| Layout | One scrolling page of stacked cards | Owner's choice; simplest and works well on phones |
| Modularity | Card registry: one loader class and one component per card, ordered by a single registration list | Adding a card touches nothing else |
| Default range | Last 30 days | Same as the dashboard |
| New preset | "Last month" (`?range=lastmonth`): the previous full calendar month | The natural Wrapped period. It is shared by the dashboard and history pickers. |
| Comparison period | The same number of **elapsed** days immediately before the range | A partial "This month" is never compared against a full month |
| Card failure | Log it and skip the card; the rest of the page renders | A buggy future card can't take the page down |
| "Artist" | The primary artist (`position = 0`, lowest id), as everywhere else | Counts match the dashboard and the artist pages |

## The page: `/recap`

- **Query parameters:** `range`, `from` and `to`, exactly as on the dashboard (`RangeSelection`).
- **Layout, top to bottom:**
  1. The `RangePicker`, with links pointing at `/recap`.
  2. An intro card, for example "Your recap · Last 30 days" (the range label) with the local date span.
  3. The cards, in registration order. A hidden card leaves no markup.
- **Nav:** a "Recap" item after "History".
- **Links:** every track, artist and album name links to its detail page (`Links.For`). Tracks without a primary artist show the artist unlinked or as "—", as elsewhere.
- **Times:** listening time is "approx." because it is summed from track lengths, as on the dashboard. Everything is local to the user's timezone via `UserContext`.

## Card architecture

```
IRecapCard                  // one per card, registered in order
  string Key                // stable id, e.g. "top-artist"; also the card's CSS hook
  Task<object?> LoadAsync(RecapContext ctx, CancellationToken ct)   // null = hidden

RecapContext                // built once per request
  Guid UserId; TimeZoneInfo Tz; DateTime NowUtc
  RangeSelection Range; DateTime? FirstPlayUtc
  TimeRange? Comparison     // null when there is no fair comparison
  Task<StatsSummary> SummaryAsync()   // cached; several cards need plays/listening

RecapService                // runs the cards in order, catches per-card failures
  Task<RecapResult> LoadAsync(...)  → list of (Key, model) for the non-null cards

RecapCardHost.razor         // renders a model by its type, via a model-type → component-type map
```

- **Registration:** `Program.cs` registers the cards in display order. That list is the only place the order lives.
- **Rendering:** `RecapCardHost` uses `DynamicComponent` with a dictionary from model type to component type. A test asserts every registered card's model type has a mapping.
- **Adding a card later:** write one `IRecapCard` class and its model record, one `.razor` component, add one registration line, and add one entry in the map.
- **Failures:**
  - If a card's `LoadAsync` throws an exception that `DbErrors.IsUnavailable` recognises, the exception propagates and the page shows the database message.
  - Any other exception is logged with the card's `Key`, and that card is skipped.
- **Empty range:** if the range summary has zero plays, no cards load and the page shows "Nothing to recap for this period yet."

### Comparison period

Let `elapsedTo = min(Range.ToLocal, Today)` and `days = elapsedTo − FromLocal + 1`.

- The comparison covers local dates `FromLocal − days` through `FromLocal − 1`.
- It is **null** (no fair comparison) when either:
  - the range key is `all`, or
  - the user's first play is after the comparison's start, which would make the earlier period partly empty.

Example: "This month" on Oct 3 covers Oct 1–3 and compares with Sep 28–30.

## The 12 cards

All values are per user and inside the selected range, grouped by local day and hour. "Top" lists use the dashboard's ordering (`SqlFragments.TopOrder`).

| # | Key | Shows | Hidden when |
|---|---|---|---|
| 1 | `total-time` | Listening time and plays ("27h 19m · 1,180 plays"). If listening ≥ 24h, also "That's about 1.1 days of music." | never; the empty-range case covers it |
| 2 | `compared` | % change in listening time against the comparison period: "18% more than Sep 28 – Sep 30", "12% less than …", or "About the same as …" when the rounded change is 0% | the comparison is null, or the comparison period has 0 plays |
| 3 | `top-artist` | #1 primary artist with artwork (`ArtworkUrl.Safe`, else the placeholder), plays, and share of all plays ("27% of your plays", rounded). A small line names #2 and #3 when present. | no artist (every play lacks a primary artist) |
| 4 | `top-songs` | Top 5 tracks: rank, name, artist and plays | never when there are plays |
| 5 | `top-album` | #1 album with artwork, artist (the album's catalog artist, as on the album page) and plays | no album |
| 6 | `clock` | Peak local hour ("9pm") with a label, plus the favorite weekday ("Fridays"). Ties go to the earlier hour or weekday (Monday first). | never when there are plays |
| 7 | `biggest-day` | The local day with the most listening (ties: more plays, then the earlier date): the date, listening time, plays, and that day's top track | never when there are plays |
| 8 | `streak` | The longest run of consecutive local days, inside the range, with at least one play: "9 days in a row · Sep 3 – Sep 11". Ties go to the most recent run. | the longest run is under 2 days |
| 9 | `discoveries` | Primary artists whose first-ever play by this user falls inside the range: the count, and the top new artist by plays in the range | the count is 0, or the range starts on or before the user's first-ever play day (everything would be new) |
| 10 | `on-repeat` | The most plays of one track on one local day: "You played *X* 7 times on Sep 14". Ties: the later day, then the dashboard ordering by track. | that maximum is under 3 |
| 11 | `variety` | The number of distinct primary artists and tracks (from the summary) and albums | never when there are plays |
| 12 | `outro` | "That's your recap." with links to the dashboard and to the play log (`/history`) for the same range | never when there are plays |

**Clock labels**, by the peak local hour:

| Hours | Label |
|---|---|
| 5–11 | "Early bird" |
| 12–16 | "Afternoon listener" |
| 17–20 | "Evening listener" |
| 21–23 and 0–4 | "Night owl" |

## Data access

`Queries/RecapQueries.cs(Db db)` holds only what doesn't exist yet. It follows the existing rules:
- `p.user_id = @userId`
- half-open UTC ranges
- explicit `AS` aliases
- the primary artist via `SqlFragments.PrimaryArtist`
- local grouping via `(p.played_at AT TIME ZONE @tz)`, with the IANA name from `StatsQueries.IanaId`

| Method | Returns |
|---|---|
| `GetBiggestDayAsync(userId, range, tz)` | `(DateOnly Day, int Plays, long ListeningMs)?` |
| `GetTopTrackOnDayAsync(userId, day, tz)` | `TopItem?` |
| `GetPlayDaysAsync(userId, range, tz)` | the distinct local `DateOnly`s with plays, ascending. The streak is computed in C# (`Streaks.Longest`). |
| `GetNewArtistsAsync(userId, range)` | the count of primary artists whose first-ever play by this user is in the range, plus the top one by plays in the range (`TopItem?`) |
| `GetOnRepeatAsync(userId, range, tz)` | `(TopItem Track, DateOnly Day, int Plays)?` |
| `GetDistinctAlbumsAsync(userId, range)` | `int`. Artists and tracks come from the cached summary's `DistinctArtists` and `DistinctTracks`, which already use the primary-artist rule. |

**Reused as-is:**
- `StatsQueries`: `GetSummaryAsync`, `GetTopArtistsAsync`, `GetTopTracksAsync`, `GetTopAlbumsAsync`, `GetByHourAsync`, `GetByWeekdayAsync` and `GetFirstPlayAtAsync`
- `CatalogQueries`: `GetArtistAsync` and `GetAlbumAsync` for artwork, and `GetAlbumArtistAsync`

**Pure helpers** (in `Domain/`, unit-tested):
- `Streaks.Longest(IReadOnlyList<DateOnly>)` returns `(int Days, DateOnly From, DateOnly To)?`
- `ClockLabel.For(int hour)`
- `Comparison.For(RangeSelection, DateTime? firstPlayUtc, TimeZoneInfo)` returns `TimeRange?`
- the "Last month" preset in `RangeSelection`

## Error handling

| Situation | Behavior |
|---|---|
| Invalid range | Last 30 days, with the existing "Invalid range" notice |
| Range with no plays | Range picker plus "Nothing to recap for this period yet." |
| DB unreachable | "Can't reach the database right now. Try reloading." (same as the dashboard) |
| One card throws a non-DB exception | Logged with the card key; card skipped; other cards render |
| Postgres error outside cards (summary, first play) | `/Error`, logged |
| Image URL not absolute https | Placeholder |
| Signed out | Redirect to the profile picker (the existing fallback policy) |

## Testing

**Seed additions:** only if a card needs a case the seed lacks, for example 3 or more plays of one track on one day. Existing rows' plays stay unchanged, so existing counts hold.

**Unit tests:**
- `Streaks.Longest`:
  - empty input
  - a single day
  - a gap breaks a run
  - ties go to the latest run
- `ClockLabel` at every boundary hour: 4/5, 11/12, 16/17, 20/21 and 23/0.
- `Comparison.For`:
  - a full 30 days
  - a partial "This month"
  - all time gives null
  - a first play inside the comparison period gives null
  - a DST-crossing span
- The "Last month" preset: a mid-year month, and January giving December of the previous year.

**Integration tests (Testcontainers):**
- Each `RecapQueries` method gives the exact values for the seed.
- Per-user scoping is checked.

**Card tests:**
- Each loader returns the expected model for a seeded range.
- Each "hidden when" rule returns null.

**Registry tests:**
- Registration order is the render order.
- A null card leaves no markup.
- A throwing card is skipped and logged while the others render.
- A DB-unavailable exception propagates.
- Every registered model type has a component mapping.

**Full-app tests (signed in):**
- `/recap` renders the cards for main-user.
- fresh-user sees only their own numbers.
- An empty custom range shows the empty message.
- Names link to the detail pages.
- `?range=lastmonth` works.
- The nav has "Recap".
- `/recap` requires sign-in.

**Real-DB verification:** cross-check the totals, top artist and biggest day against SQL.

## Out of scope

- Sharing, images or export of the recap
- Click-through slides or animations
- Comparisons other than "the previous period of the same length"
- Genres, audio features or anything not in the database
- Recaps across profiles ("family recap")
