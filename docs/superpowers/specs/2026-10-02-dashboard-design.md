# Stats dashboard, themes and theme playground

**Date:** 2026-10-02
**Status:** Draft, awaiting review
**Sub-project:** 1 (after foundation and profiles; before the history browser and recap)
**Builds on:** `2026-10-02-foundation-design.md`, `2026-10-02-profiles-design.md`

## Purpose

Each signed-in family member opens `/dashboard` and sees, for a time range they pick:

- what they've been listening to lately: top tracks, artists and albums, plus totals
- when they listen: by hour of day and by day of week
- their recently played tracks

The site also gets a theme system. Themes are defined as hex values in `themes.json`, each person picks one, and the choice is remembered per device. There's also a playground page where anyone can try colors and copy a theme block to send to the owner.

### What the owner asked for

- At a glance, the dashboard answers "what have I been listening to lately?". The "when do I listen?" patterns stay on the dashboard, below that.
- Both layouts from the mockups are available: one long page, or tabs. Each person chooses.
- The time range has fixed choices plus a custom from–to picker.
- Charts are drawn on the server, with no chart JavaScript.
- Catppuccin Mocha is the default look. Other themes come from a JSON file of hex values, and users pick between them.
- There's a page for trying theme colors. Nothing on it is saved; users copy the result and ask the owner to add it.
- The history browser and the recap stay as later sub-projects. Fuller "see all" lists belong to the history browser.

### Assumptions (confirmed in brainstorming unless noted)

- One range picker drives the whole page.
- Top lists rank by play count, with listening time shown alongside.
- "Top artist" counts the primary artist (`track_artists.position = 0`) only.
- Names are plain text until the history browser adds the pages they will link to.
- Recently played stays "the last 50 plays", independent of the range.
- The possible-gap notice applies to the selected range.
- Listening time is the sum of `tracks.duration_ms` and is labelled approximate.
- Genres stay unused, because they are always empty.
- Release year is not shown: every album's `release_date` is `''` in the live data as of 2026-10-02.

## Decisions

| Decision | Choice | Why |
|---|---|---|
| Charts | Server-rendered HTML/CSS bars and inline SVG | Fits static SSR, needs no JS, and the e2e tests can assert on it |
| Layout | Components shared by two views: one page (default) and tabs | The owner wants both. Sharing components keeps the cost low. |
| View preference | `?view=` in the URL, remembered in cookie `stv-view` | The DB is read-only. The URL wins so links stay exact. |
| Range | `?range=` presets, or `?from=&to=` local dates, inclusive | Bookmarkable. The recap will reuse it. |
| Default range | Last 30 days | |
| Themes | `themes.json`, validated on load and reloaded on change | The owner edits hex values. Bad themes can't break the site. |
| Theme preference | Cookie `stv-theme` | Per device. The DB is read-only. |
| Default theme | Catppuccin Mocha. Catppuccin Latte also ships. | The owner's choice |
| Theme playground | `/themes/try`: nothing saved, a "copy theme JSON" output | The owner's choice. No request queue is needed for a family. |

## Time range

`Domain/RangeSelection.cs` parses the query string into a validated selection. It takes the user's `TimeZoneInfo`, `nowUtc`, and the user's first play time (null when the user has no plays).

| Query | Meaning (local dates) |
|---|---|
| `range=today` | today |
| `range=7d` | the last 7 days, including today |
| `range=30d` (also used when there's no query) | the last 30 days, including today |
| `range=month` | this calendar month |
| `range=year` | this calendar year |
| `range=all` | from the local date of the first play through today. With no plays at all it means today, and the page shows empty states. |
| `from=YYYY-MM-DD&to=YYYY-MM-DD` | custom, both days inclusive |

- **Output:** a `TimeRange`, a key (`today`, `7d`, `30d`, `month`, `year`, `all` or `custom`), a display label (for example "Last 30 days" or "Sep 1 – Sep 30, 2026"), and an optional `Notice`.
- **Invalid custom input falls back to 30 days.** That covers an unparseable date, `from > to`, `to` after today, and a span over 20 years. The notice reads `"Invalid range, showing last 30 days"`.
- **An unknown `range` value** falls back to 30 days with the same notice.
- **When both forms are present,** `range` wins and `from`/`to` are ignored.
- **Bounds:** everything goes through `TimeRange.LocalDates` / `LastDays` / `Month`. Year is new: `TimeRange.Year(int, tz)`.

## Stats queries

`Queries/StatsQueries.cs(Db db)` follows the foundation's rules:
- explicit columns
- `p.user_id = @userId`
- `p.played_at >= @startUtc AND p.played_at < @endUtc`
- one statement per method
- primary artist through `LEFT JOIN LATERAL (... position = 0 ORDER BY ar.id LIMIT 1)`

| Method | Returns |
|---|---|
| `GetSummaryAsync(userId, range)` | `StatsSummary(int Plays, int DistinctTracks, int DistinctArtists, long ListeningMs)` |
| `GetTopTracksAsync(userId, range, limit)` | `TopItem(string Id, string Name, string? Detail, int Plays, long ListeningMs)`. `Detail` = primary artist name |
| `GetTopArtistsAsync(userId, range, limit)` | `TopItem`. Plays with no primary artist are excluded. |
| `GetTopAlbumsAsync(userId, range, limit)` | `TopItem`. `Detail` = the album's most-played primary artist, or null. Tracks with no album are excluded. |
| `GetByHourAsync(userId, range, tz)` | 24 `Bucket(int Key, int Plays, long ListeningMs)` items, key 0–23 in local time, zero-filled |
| `GetByWeekdayAsync(userId, range, tz)` | 7 buckets, key 1–7 (ISO: Mon=1 … Sun=7) in local time, zero-filled |

- **Limit:** clamped to 1–50. The dashboard uses 10.
- **Ordering:** plays DESC, then listening ms DESC, then name ASC, then id ASC.
- **Local grouping:** `extract(hour|isodow from p.played_at AT TIME ZONE @tz)`. `@tz` is the IANA ID from `UserContext.TimeZone.Id`. Zero-filling happens in C#.
- **Possible gaps:** the existing `PlayQueries.GetPossibleGapsAsync(userId, range)`.

## Dashboard data and page

`Services/DashboardData.cs(StatsQueries, PlayQueries)` has `LoadAsync(UserInfo user, TimeZoneInfo tz, RangeSelection range)`. It returns one `DashboardModel`:
- summary
- three top lists
- hour and weekday buckets
- recent plays
- the newest possible gap in the range

The queries run sequentially; the data is tiny.

Components (`Components/Dashboard/`):

| Component | Responsibility |
|---|---|
| `Pages/Dashboard.razor` | Reads `range`/`from`/`to`/`view`/`tab`, writes the `stv-view` cookie (see below), loads via `DashboardData`, and renders one of the two views. Keeps the existing loading / unavailable / no-user states. |
| `RangePicker` | Preset links plus a custom `<form method="get">` with two `<input type="date">` fields and Apply. The links keep the current `view`/`tab`, and the active preset is marked. |
| `ViewSwitch` | Two links: "One page" and "Tabs" (`?view=page|tabs`) |
| `SummaryTiles` | Three tiles: listening time (`Durations.FormatLong`, labelled "listening (approx.)"), plays, different tracks |
| `TopList` | Title, then rows of rank, name, detail, a bar (width ∝ plays / max plays) and the play count. The `title` tooltip shows `"{Name} · {Plays} plays · {listening}"`. Long names are cut with an ellipsis. |
| `ColumnChart` | Inline SVG columns for buckets, with axis labels, a direct "Peak: …" label, a `<title>` tooltip per column, `role="img"` with a summary `aria-label`, and a `<details>` "Show as table" |
| `RecentPlays` | The existing recently-played table, moved here |
| `GapNotice` | `⚠` icon + "Some plays before {time} may be missing (Spotify only keeps the last 50)." |

**Views.**
- **One page:** range picker, tiles, then the three top lists side by side (stacked on narrow screens), then both charts, then recently played.
- **Tabs:** range picker and tiles, then tab links `Overview` (top lists), `Patterns` (charts) and `Recent` (`?tab=overview|patterns|recent`, default `overview`). Only the selected tab's content is rendered.

**View preference.**
- When `view` is in the URL with a known value, the page sets the cookie before its first `await`, because the page uses stream rendering and cookies must be set before the response starts.
- The cookie: `stv-view`, value `page` or `tabs`, `Path=/`, `SameSite=Lax`, `HttpOnly`, max age 1 year.
- Without `view` in the URL, the page uses the cookie. An unknown or missing value means `page`.
- Unknown `tab` values mean `overview`.

**Empty states.**
- With zero plays in range, the tiles show 0 and each list and chart shows `"No plays in this range."`.
- The picker stays visible and working.

## Charts

These follow the dataviz method:
- **Form:** single series per chart, so no legend; the chart title names it.
- **Color:** marks use the theme's `ChartBar` color. All text uses text tokens, never the bar color.
- **Marks:** thin columns rounded only at the data end and anchored to the baseline. The gap between columns is at least 2px. Axis lines and gridlines are recessive (the `Border` token).
- **Labels:** one direct label on the maximum bucket. Hour labels are 12-hour ("9pm"); weekday labels are Mon…Sun.
- **Hover:** each column's hit target is the full column height. The tooltip is `"{label} · {plays} plays · {listening}"`.
- **Table view:** a `<details>` table lists every bucket.
- **Ties for peak:** the earliest bucket wins. With all zeros there's no peak label and the empty state is shown.

## Themes

### `themes.json`

The file is loaded alongside `appsettings.json` with `reloadOnChange: true`. Shape:

```json
{
  "Themes": {
    "Default": "catppuccin-mocha",
    "List": [
      { "Id": "catppuccin-mocha", "Name": "Catppuccin Mocha", "Dark": true,
        "Colors": { "Surface": "#1e1e2e", "SurfaceRaised": "#313244", "Border": "#45475a",
                    "Text": "#cdd6f4", "TextMuted": "#a6adc8", "Accent": "#89b4fa",
                    "ChartBar": "#89b4fa", "Warning": "#f9e2af", "Danger": "#f38ba8" } },
      { "Id": "catppuccin-latte", "Name": "Catppuccin Latte", "Dark": false,
        "Colors": { "Surface": "#eff1f5", "SurfaceRaised": "#e6e9ef", "Border": "#ccd0da",
                    "Text": "#4c4f69", "TextMuted": "#5c5f77", "Accent": "#1e66f5",
                    "ChartBar": "#1e66f5", "Warning": "#e64553", "Danger": "#d20f39" } }
    ]
  }
}
```

- **Mocha** uses the official Catppuccin values: base, surface0, surface1, text, subtext0, blue, blue, yellow, red.
- **Latte** uses the official values except Warning. Latte's yellow (`#df8e1d`, 2.31:1) and peach (`#fe640b`, 2.64:1) fail the 3:1 rule on Latte's base, so Latte uses maroon (`#e64553`, 3.48:1). The warning banner always carries an icon and text, so it never relies on color alone.

### Color roles

| Token | Used for |
|---|---|
| `Surface` | page background |
| `SurfaceRaised` | cards, tiles, chart panels, banners |
| `Border` | card borders, axis lines, gridlines |
| `Text` | body text, and links (links are Text-colored with an Accent underline) |
| `TextMuted` | secondary text, axis labels |
| `Accent` | the selected chip or tab, focus rings, link underlines (non-text marks) |
| `ChartBar` | chart columns and list bars |
| `Warning` | gap-notice border and icon (non-text) |
| `Danger` | error text ("Wrong PIN.", "Can't reach the database…") |

### Validation (`Themes/ThemeValidator.cs`)

A theme is valid when:
- `Id` matches `^[a-z0-9-]{1,40}$` and is unique
- `Name` is 1–40 characters
- all 9 colors are present and match `^#[0-9a-fA-F]{6}$`
- these WCAG contrast ratios hold:

| Pair | Minimum |
|---|---|
| Text on Surface, and Text on SurfaceRaised | 4.5:1 |
| TextMuted on Surface, and TextMuted on SurfaceRaised | 4.5:1 |
| Danger on Surface | 4.5:1 |
| Accent on Surface | 3:1 |
| ChartBar on Surface, and ChartBar on SurfaceRaised | 3:1 |
| Warning on Surface | 3:1 |

`Themes/Contrast.cs` computes WCAG 2.x relative luminance and contrast ratios. The validator, the playground and the tests all share it.

- **Invalid themes** are excluded. Each failure logs one warning naming the theme ID and the exact failure, for example `"Theme 'x': TextMuted #6c7086 on Surface #1e1e2e is 3.4:1, needs 4.5:1"`. Each distinct message is logged once.
- **Missing or unparseable `themes.json`, or no valid theme at all:** the app uses a built-in fallback theme hard-coded in C#, with the Mocha values, and logs an error. A test keeps the built-in theme valid.
- **Default theme:** `Default` must name a valid theme. Otherwise the first valid theme is used.

### Applying a theme

- **Resolution:** `Themes/ThemeCatalog.cs` (singleton) exposes `IReadOnlyList<Theme> Valid`, `Theme Default` and `Theme Resolve(string? id)`. An unknown ID resolves to the default.
- **Rendering:** `App.razor` renders `<style>:root{--surface:…;--text:…;…;color-scheme:dark|light}</style>` from the resolved theme's validated values only. All site CSS uses these variables. Bootstrap overrides are limited to the body background and color, `.table`, `.btn-primary` and `.alert`, enough that every existing page follows the theme.
- **Preference:**
  - `ThemePicker`, in the header for everyone, signed in or not, is a `<form method="post" action="/theme">` with a `<select>` and an "Apply" button, plus `<AntiforgeryToken />`.
  - The minimal-API endpoint is `POST /theme`. It is anonymous, validates the antiforgery token (the same explicit check as `/logout`), and accepts `id` only if `ThemeCatalog` knows it. It sets cookie `stv-theme` (same attributes as `stv-view`) and redirects to a `LocalUrl`-checked `returnUrl`, or `/` otherwise.
  - An unknown ID gets 400 and no cookie.
- **Cookies are never written into the page.** Both cookies are only compared against known IDs or values.

## Theme playground (`/themes/try`)

- **Access:** signed in only (the normal fallback policy).
- **Starting values:** each color comes from a query parameter with the lowercase token name (`?surface=%231e1e2e&text=…`). Only strict `#rrggbb` values are accepted. A missing or invalid value falls back to the visitor's current theme.
- **Inputs:** for each of the 9 tokens, an `<input type="color">` and a hex text box, plus a name field (default "My theme") and a "Dark theme" checkbox. The form is `method="get"` with a "Preview" button.
- **Preview panel:**
  - The preview is scoped to the panel by setting the CSS variables on its container only.
  - It renders the real `SummaryTiles`, a `TopList`, a `ColumnChart`, a `GapNotice`, a Danger message and a link, all with fixed sample data.
  - It has a contrast table listing every rule above, its ratio and ✓ or ✗. The server computes it with `Contrast`/`ThemeValidator`.
- **JS enhancement:**
  - `wwwroot/js/theme-try.js` is a small script that runs only on this page.
  - On input it updates the panel's CSS variables, the contrast table (using the same WCAG formula, ported) and the JSON output instantly.
  - Without JS, "Preview" does the same through a reload.
- **Output:**
  - A read-only `<textarea>` holds the theme block in the exact `themes.json` `List` item format, with an `Id` derived from the name (lowercase, non-alphanumerics become `-`, at most 40 characters).
  - A "Copy" button (JS) copies it. Without JS the user selects the text.
  - The page says: "Send this to the owner to add it to themes.json."
- **Nothing is persisted:** no cookie, file or DB write. The values live only in the URL and the page.

## Error handling

| Situation | Behavior |
|---|---|
| Invalid or unknown range | 30-day fallback with notice `"Invalid range, showing last 30 days"` |
| No plays in range | Zero tiles; `"No plays in this range."` in each list and chart |
| DB unreachable | The existing dashboard `"Can't reach the database right now. Try reloading."` |
| Postgres error from a stats query | `/Error`, logged (the existing `DbErrors` rule) |
| `themes.json` missing or unparseable, or no valid theme | Built-in fallback theme; error logged |
| Invalid theme entry | Excluded; one warning per distinct failure |
| Unknown `stv-theme` / `stv-view` cookie or `tab` | Default used |
| `POST /theme` with an unknown ID or a bad antiforgery token | 400; no cookie |
| Playground with an invalid hex in the URL | That token falls back to the current theme's value |

## Testing

**Unit tests:**
- `RangeSelection`:
  - every preset in America/Los_Angeles at a fixed `nowUtc`
  - `month` across the 2026-11-01 fall-back
  - `year`
  - `all` with and without a first play
  - valid custom ranges
  - reversed, future and unparseable custom ranges, each with the notice
  - an unknown preset
  - both forms present
- `TimeRange.Year`.
- `Contrast`: black on white is 21:1, a pair is 1:1, Mocha text on base ≈ 11.34:1, Latte blue on base ≈ 4.34:1.
- `ThemeValidator`:
  - a missing color, bad hex, bad ID, duplicate ID
  - each contrast rule failing, with the exact message
  - shipped Mocha and Latte pass
  - the built-in fallback passes
- `ThemeCatalog`:
  - an invalid default falls back to the first valid theme
  - with no valid theme, the built-in one is used
  - `Resolve` of an unknown ID gives the default
- `ColumnChart` helpers: zero-fill, peak choice (ties go to the earliest), 12-hour labels.
- Playground ID derivation and JSON output. The output must round-trip through the real theme loader and validator.

**Integration tests** (Testcontainers; existing seed with no changes; range September 2026 LA unless noted):
- `GetSummaryAsync` totals for the main user.
- Top tracks ordering, including the tie-break.
- The duo track counted once.
- The no-album track excluded from albums and included in tracks.
- The no-primary-artist play excluded from artists only.
- By hour: the 2026-09-11 06:30Z play lands in hour 23 and the 07:30Z play in hour 0. By weekday they land on Thu (4) and Fri (5).
- Range edges respected: a range ending Sep 10 local excludes the 00:30 Sep 11 play.
- Other users' plays are never counted.
- quiet-user returns zeros and empty lists.

**Full-app tests** (`WebApplicationFactory`, signed in as seed users):
- `/dashboard?from=2026-09-01&to=2026-09-30` shows the expected top track and totals for main-user.
- `?range=bogus` shows the invalid-range notice.
- `?view=tabs&tab=patterns` shows the charts and not the top lists, and sets `stv-view`. The next request without `view` still shows tabs.
- quiet-user sees `"No plays in this range."`.
- `POST /theme` with a valid ID sets the cookie, and the next page's `<style>` carries that theme's Surface value.
- `POST /theme` with an unknown ID returns 400. A forged `stv-theme` cookie renders the default theme.
- `/themes/try?surface=%23000000` renders the preview with that value and a contrast table.
- `/themes/try?surface=javascript:x` ignores the value.
- `/themes/try` requires sign-in.

## Out of scope

- "See all" full ranked lists and track/artist/album pages: the history browser (sub-project 2)
- Comparisons between periods, and the recap: sub-project 3
- Saving custom themes from the playground, and an in-app theme request queue
- Per-user theme storage in the DB (the DB stays read-only)
- Genres, and release-year stats
- Animations
