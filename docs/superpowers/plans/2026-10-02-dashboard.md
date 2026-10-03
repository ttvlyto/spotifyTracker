# Stats Dashboard, Themes and Theme Playground Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Give each signed-in family member a stats dashboard for a chosen time range:
- top tracks, artists and albums, plus totals
- listening by hour of day and by weekday
- recently played

The dashboard can be shown as one page or as tabs. The plan also adds owner-editable color themes from `themes.json`, and a theme playground.

**Architecture:**
- **Data:** `RangeSelection` turns the URL into a validated `TimeRange`. `StatsQueries` runs per-user, per-range aggregate SQL, grouping by local hour and weekday in Postgres. `DashboardData` assembles one model, which small server-rendered components draw: HTML bars and inline SVG, with no chart JavaScript.
- **Themes:** themes are bound from configuration (`themes.json`, reloaded on change) and format-checked. The chosen theme is rendered as CSS variables in `App.razor`, picked from a cookie (`stv-theme`). The view choice is remembered in `stv-view`.
- **Playground:** a GET-form page with an optional, event-delegated script.

**Tech Stack:** .NET 10 Blazor Web App (static SSR), Dapper 2.1.89, Npgsql 10, xUnit 2.9.3, Testcontainers.PostgreSql 4.15.0, Microsoft.AspNetCore.Mvc.Testing 10.0.12, Bootstrap 5 (already vendored).

**Spec:** `docs/superpowers/specs/2026-10-02-dashboard-design.md`

## Global Constraints

- **Branch:** work on `feature/dashboard`. The untracked `notes.txt` belongs to the user. Never stage or commit it, or `.superpowers/`, `appsettings.Development.json` or `prod.dump`.
- **The database stays read-only.** No new tables, grants or poller changes.
- **Banned tokens in app source** (outside `SpotifyTracker.Tests/`), enforced by the guard test, comments included:
  - `refresh_token`, `RefreshToken`
  - `SELECT *`, or a `\w+\.\*` wildcard
  - `.ToLocalTime(`, `DateTime.Now`, `DateTime.Today`, `DateTimeOffset.Now`, `TimeZoneInfo.Local`
- **Queries:**
  - Every stats query filters `p.user_id = @userId AND p.played_at >= @startUtc AND p.played_at < @endUtc` and selects explicit columns.
  - Primary artist = `track_artists.position = 0`, lowest `artists.id` wins, picked with `LEFT JOIN LATERAL ... LIMIT 1`.
  - Local hour and weekday come from `p.played_at AT TIME ZONE @tz`, where `@tz` = `UserContext.TimeZone.Id` (IANA). Weekdays are ISO: Mon=1 … Sun=7.
  - Top lists: limit 10 on the dashboard, clamped to 1–50 in queries. Order is plays DESC, listening ms DESC, name ASC, id ASC.
- **Range keys:** `today`, `7d`, `30d` (the default), `month`, `year`, `all`, `custom`.
  - Custom ranges use `from`/`to` in `yyyy-MM-dd` local dates, both inclusive, `to` ≤ today, at most 20 years.
  - The invalid-range notice is exactly `Invalid range, showing last 30 days`.
- **Views:** `page` (the default) and `tabs`. Tabs are `overview` (the default), `patterns` and `recent`.
- **Cookies:**
  - `stv-view` and `stv-theme`, with `Path=/`, `SameSite=Lax`, `HttpOnly`, max age 365 days.
  - Values are only ever compared against known values, never written into the page.
- **Themes:**
  - The tokens, in order: `Surface, SurfaceRaised, Border, Text, TextMuted, Accent, ChartBar, Warning, Danger`. As CSS variables: `--surface, --surface-raised, --border, --text, --text-muted, --accent, --chart-bar, --warning, --danger`.
  - IDs match `^[a-z0-9-]{1,40}$`. Names are 1–40 characters. Colors match `^#[0-9a-fA-F]{6}$`.
  - **No contrast/WCAG checks.**
  - The default is `catppuccin-mocha`. The built-in fallback uses the Mocha values.
- **Exact user-facing strings:**
  - `No plays in this range.` and `No plays yet.`
  - `listening (approx.)`, `plays`, `different tracks`
  - `Some plays before {MMM d, h:mm tt} may be missing (Spotify only keeps the last 50).`
  - `Peak: {label}`
  - `Show as table`
  - `One page`, `Tabs`, `Overview`, `Patterns`, `Recent`
  - Hour labels: `12am`…`11am`, `12pm`…`11pm`
  - Weekday labels: `Mon`…`Sun`
  - `{n} plays` (`1 play` when n is 1)
- **Commits:** every commit message ends with exactly these two lines. Never substitute a model name:
  ```
  Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
  Claude-Session: https://claude.ai/code/session_01F2a57FTrQRjA9JFhk6ejcK
  ```
- **Tests:** run `dotnet test SpotifyTracker.Tests/SpotifyTracker.Tests.csproj` from the repo root, with Docker reachable. Build and test output must be warning-free. The suite starts at **159** tests.

## Deviations from the spec (decided while planning)

1. **The playground's color text boxes have no `name`.** Only the `<input type="color">` fields are submitted, under lowercase token keys, and the script keeps the text boxes in sync. This avoids two form fields sharing one name.
2. **The playground uses a Dark/Light `<select name="dark">`, not a checkbox.** A missing value then means "use the current theme" rather than "light".
3. **`theme-try.js` is loaded once from `App.razor` and uses document-level event delegation.** Blazor's enhanced navigation doesn't re-run scripts inside page bodies.
4. **NavMenu icons are removed.** They were white SVG background images that vanish on light themes. Links stay text.
5. **A "Try colors" link and a "Themes" nav item point to `/themes/try`.** The spec didn't name an entry point.
6. **`DashboardData.GetFirstPlayAtAsync` is fetched on every dashboard load,** because `RangeSelection` needs it for `all`. It's one indexed `min()`.

## Review Focus

Failure modes the spec implies but its listed tests don't pin, each with a test in the named task:

1. **A play exactly at a range boundary** is in the later range, not both. Pinned in T2 with a range ending Sep 10 local.
2. **A range link clicked while on the Patterns tab** keeps you on Patterns. Pinned in T5 (`DashboardState.Href`) and T6 (e2e link check).
3. **A forged `stv-theme` cookie** can't alter or break the CSS, and the default theme renders. Pinned in T4.
4. **A playground URL with a non-hex value**, for example `javascript:`, never reaches the style attribute. Pinned in T7.
5. **A broken entry in `themes.json`** is hidden from the picker while the good themes still work. Pinned in T4.

## File Structure

```
Domain/TimeRange.cs                  (modify) + Year, ThisYear
Domain/RangeSelection.cs             (create) URL → validated range + label + notice
Domain/ChartMath.cs                  (create) peak, labels, fractions, "n plays"
Models/StatsSummary.cs, Models/TopItem.cs, Models/Bucket.cs   (create)
Queries/StatsQueries.cs              (create) aggregate SQL + ZeroFill
Services/DashboardData.cs            (create) DashboardModel + loader
Themes/Theme.cs                      (create) Theme, ThemeColors
Themes/ThemeValidator.cs             (create) format checks
Themes/ThemeCatalog.cs               (create) bind + validate + resolve + built-in fallback
Themes/ThemeCss.cs                   (create) theme → CSS variables
Themes/Preferences.cs                (create) cookie names + options
Themes/ThemePlayground.cs            (create) query → Theme, id derivation, JSON
themes.json                          (create) Mocha + Latte
Program.cs                           (modify) themes.json source, registrations, POST /theme
Components/App.razor                 (modify) theme <style>, theme-try.js
Components/_Imports.razor            (modify) + Themes, Components.Stats
Components/Layout/MainLayout.razor   (modify) ThemePicker + Try colors link
Components/Layout/MainLayout.razor.css (modify) themed colors
Components/Layout/NavMenu.razor      (modify) Themes link, no icons
Components/Layout/NavMenu.razor.css  (modify) themed colors
Components/Layout/ThemePicker.razor  (create)
Components/Stats/DashboardState.cs   (create) view/tab/range → links
Components/Stats/RangePicker.razor, ViewSwitch.razor, SummaryTiles.razor, TopList.razor,
  TopLists.razor, ColumnChart.razor, PatternCharts.razor, RecentPlays.razor, GapNotice.razor (create)
Components/Pages/Dashboard.razor     (rewrite)
Components/Pages/ThemeTry.razor      (create) /themes/try
wwwroot/app.css                      (modify) themed base + dashboard styles
wwwroot/js/theme-try.js              (create)

SpotifyTracker.Tests/
  Domain/TimeRangeTests.cs (modify), Domain/RangeSelectionTests.cs, Domain/ChartMathTests.cs
  Queries/StatsQueriesTests.cs, Queries/ZeroFillTests.cs
  Services/DashboardDataTests.cs
  Themes/ThemeValidatorTests.cs, Themes/ThemeCatalogTests.cs, Themes/ThemeCssTests.cs, Themes/ThemePlaygroundTests.cs
  Components/DashboardStateTests.cs
  Web/ThemeFlowTests.cs, Web/DashboardFlowTests.cs, Web/ThemeTryFlowTests.cs
```

Expected suite size after each task: T1 181 · T2 194 · T3 215 · T4 221 · T5 240 · T6 247 · T7 258. These are guides; report the actual numbers.

**Seed facts used by the tests.** These come from `SpotifyTracker.Tests/Fixtures/Seed.cs`, unchanged. Los Angeles is UTC-7 throughout Aug–Sep 2026; 2026-09-01 is a Tuesday.

- **main-user, September 2026 (local):**
  - **Plays:** 55 = 49 on Sep 4 (Fri) between 17:00 and 20:12, 1 at Sep 10 (Thu) 23:30, 1 at Sep 11 (Fri) 00:30, and 4 at Sep 20 (Sun) 11:00–11:15.
  - **The 50-play batch** falls on Aug 31 local, and the 3-play first poll on Aug 20, so neither is in September.
  - **Distinct tracks:** 5.
  - **Distinct primary artists:** 2 (ar_main and ar_a).
  - **Listening:** 10,055,000 ms, which formats as `2h 47m`.
  - **Top tracks:** Full Batch Song (51), then Feature Song, Duo Song, No Primary Song, No Album Song (1 each, ordered by duration).
  - **Top artists:** Primary Artist (53), then Duo A (1).
  - **Top albums:** Main Album (54), detail Primary Artist.
  - **By hour:** 0→1, 11→4, 17→15, 18→15, 19→15, 20→4, 23→1. The peak is `5pm`, the earliest of the tie.
  - **By weekday:** Thu(4)→1, Fri(5)→50, Sun(7)→4.
- **fresh-user, September:** 50 plays of Fresh Song on Sep 24 (Thu) 17:00–20:16 local.
- **quiet-user:** no plays.
- **main-user's first play:** 2026-08-20T10:00Z.
- **main-user, August 2026:** the possible gap's `BeforeUtc` is 2026-09-01T00:00Z.

---

### Task 1: `TimeRange.Year` and `RangeSelection`

**Files:**
- Modify: `Domain/TimeRange.cs`
- Create: `Domain/RangeSelection.cs`
- Test: `SpotifyTracker.Tests/Domain/TimeRangeTests.cs` (add 1), `SpotifyTracker.Tests/Domain/RangeSelectionTests.cs`

**Interfaces:**
- Consumes: `TimeRange.LocalDates(DateOnly, DateOnly, TimeZoneInfo)`, which already exists.
- Produces:
  - `TimeRange.Year(int year, TimeZoneInfo tz)` and `TimeRange.ThisYear(TimeZoneInfo tz, DateTime nowUtc)`
  - `SpotifyTracker.Domain.RangeSelection` (sealed record) with:
    - `TimeRange Range`, `string Key`, `string Label`, `string? Notice`, `DateOnly FromLocal`, `DateOnly ToLocal`
    - constants `DefaultKey = "30d"`, `CustomKey = "custom"`, `InvalidNotice = "Invalid range, showing last 30 days"`, `MaxCustomYears = 20`
    - `static IReadOnlyList<(string Key, string Label)> Presets`
    - `static RangeSelection Parse(string? range, string? from, string? to, TimeZoneInfo tz, DateTime nowUtc, DateTime? firstPlayUtc)`

- [ ] **Step 1: Write the failing tests**

Add to `SpotifyTracker.Tests/Domain/TimeRangeTests.cs` inside the class:

```csharp
    [Fact]
    public void Year_runs_from_local_new_year_to_the_next()
    {
        var r = TimeRange.Year(2026, La);
        Assert.Equal(Utc(2026, 1, 1, 8), r.StartUtc);
        Assert.Equal(Utc(2027, 1, 1, 8), r.EndUtc);
    }
```

Create `SpotifyTracker.Tests/Domain/RangeSelectionTests.cs`:

```csharp
using SpotifyTracker.Domain;

namespace SpotifyTracker.Tests.Domain;

public class RangeSelectionTests
{
    private static readonly TimeZoneInfo La = TimeZoneInfo.FindSystemTimeZoneById("America/Los_Angeles");

    // 2026-10-03 02:40 UTC is 2026-10-02 19:40 in Los Angeles: "today" is Oct 2.
    private static readonly DateTime NowUtc = new(2026, 10, 3, 2, 40, 0, DateTimeKind.Utc);
    private static readonly DateTime FirstPlayUtc = new(2026, 8, 20, 10, 0, 0, DateTimeKind.Utc);

    private static RangeSelection Parse(string? range = null, string? from = null, string? to = null, DateTime? first = null) =>
        RangeSelection.Parse(range, from, to, La, NowUtc, first);

    private static DateTime Utc(int y, int mo, int d, int h = 0) => new(y, mo, d, h, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void No_query_means_the_last_30_days()
    {
        var s = Parse();
        Assert.Equal("30d", s.Key);
        Assert.Equal("Last 30 days", s.Label);
        Assert.Null(s.Notice);
        Assert.Equal(new DateOnly(2026, 9, 3), s.FromLocal);
        Assert.Equal(new DateOnly(2026, 10, 2), s.ToLocal);
        Assert.Equal(Utc(2026, 9, 3, 7), s.Range.StartUtc);
        Assert.Equal(Utc(2026, 10, 3, 7), s.Range.EndUtc);
    }

    [Fact]
    public void Today_is_the_local_day()
    {
        var s = Parse("today");
        Assert.Equal("Today", s.Label);
        Assert.Equal(Utc(2026, 10, 2, 7), s.Range.StartUtc);
        Assert.Equal(Utc(2026, 10, 3, 7), s.Range.EndUtc);
    }

    [Fact]
    public void Last_7_days_includes_today()
    {
        var s = Parse("7d");
        Assert.Equal(new DateOnly(2026, 9, 26), s.FromLocal);
        Assert.Equal(new DateOnly(2026, 10, 2), s.ToLocal);
    }

    [Fact]
    public void This_month_is_the_whole_calendar_month()
    {
        var s = Parse("month");
        Assert.Equal(new DateOnly(2026, 10, 1), s.FromLocal);
        Assert.Equal(new DateOnly(2026, 10, 31), s.ToLocal);
        Assert.Equal(Utc(2026, 11, 1, 7), s.Range.EndUtc);
    }

    [Fact]
    public void This_month_across_the_fall_back_change()
    {
        var s = RangeSelection.Parse("month", null, null, La, Utc(2026, 11, 15, 20), null);
        Assert.Equal(Utc(2026, 11, 1, 7), s.Range.StartUtc);
        Assert.Equal(Utc(2026, 12, 1, 8), s.Range.EndUtc);
    }

    [Fact]
    public void This_year_is_the_whole_calendar_year()
    {
        var s = Parse("year");
        Assert.Equal("This year", s.Label);
        Assert.Equal(Utc(2026, 1, 1, 8), s.Range.StartUtc);
        Assert.Equal(Utc(2027, 1, 1, 8), s.Range.EndUtc);
    }

    [Fact]
    public void All_time_starts_at_the_local_day_of_the_first_play()
    {
        var s = Parse("all", first: FirstPlayUtc);
        Assert.Equal("All time", s.Label);
        Assert.Equal(new DateOnly(2026, 8, 20), s.FromLocal);
        Assert.Equal(new DateOnly(2026, 10, 2), s.ToLocal);
    }

    [Fact]
    public void All_time_without_plays_is_just_today()
    {
        var s = Parse("all");
        Assert.Equal(new DateOnly(2026, 10, 2), s.FromLocal);
        Assert.Equal(new DateOnly(2026, 10, 2), s.ToLocal);
    }

    [Fact]
    public void All_time_with_a_first_play_in_the_future_is_just_today()
    {
        var s = Parse("all", first: Utc(2027, 1, 1));
        Assert.Equal(new DateOnly(2026, 10, 2), s.FromLocal);
    }

    [Fact]
    public void Custom_range_is_inclusive_local_dates()
    {
        var s = Parse(from: "2026-09-01", to: "2026-09-30");
        Assert.Equal("custom", s.Key);
        Assert.Equal("Sep 1 – Sep 30, 2026", s.Label);
        Assert.Null(s.Notice);
        Assert.Equal(Utc(2026, 9, 1, 7), s.Range.StartUtc);
        Assert.Equal(Utc(2026, 10, 1, 7), s.Range.EndUtc);
    }

    [Fact]
    public void Custom_single_day_label() =>
        Assert.Equal("Sep 5, 2026", Parse(from: "2026-09-05", to: "2026-09-05").Label);

    [Fact]
    public void Custom_range_across_years_label() =>
        Assert.Equal("Dec 30, 2025 – Jan 2, 2026", Parse(from: "2025-12-30", to: "2026-01-02").Label);

    [Theory]
    [InlineData("2026-09-30", "2026-09-01")] // reversed
    [InlineData("2026-09-01", "2026-10-03")] // ends after today
    [InlineData("2026-13-01", "2026-09-30")] // not a date
    [InlineData("2026-09-01", null)]         // half a range
    [InlineData(null, "2026-09-30")]
    [InlineData("2000-01-01", "2026-09-30")] // longer than 20 years
    public void Invalid_custom_ranges_fall_back_to_30_days_with_a_notice(string? from, string? to)
    {
        var s = Parse(from: from, to: to);
        Assert.Equal("30d", s.Key);
        Assert.Equal(RangeSelection.InvalidNotice, s.Notice);
        Assert.Equal(new DateOnly(2026, 9, 3), s.FromLocal);
    }

    [Fact]
    public void Unknown_preset_falls_back_with_a_notice()
    {
        var s = Parse("fortnight");
        Assert.Equal("30d", s.Key);
        Assert.Equal("Invalid range, showing last 30 days", s.Notice);
    }

    [Fact]
    public void A_preset_wins_over_custom_dates()
    {
        var s = Parse("7d", "2026-09-01", "2026-09-30");
        Assert.Equal("7d", s.Key);
        Assert.Null(s.Notice);
    }

    [Fact]
    public void Non_utc_now_is_rejected() =>
        Assert.Throws<ArgumentException>(() =>
            RangeSelection.Parse(null, null, null, La, DateTime.SpecifyKind(NowUtc, DateTimeKind.Unspecified), null));
}
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test SpotifyTracker.Tests/SpotifyTracker.Tests.csproj --filter "FullyQualifiedName~RangeSelectionTests|FullyQualifiedName~TimeRangeTests"`
Expected: the build FAILS, because `TimeRange.Year` and `RangeSelection` don't exist.

- [ ] **Step 3: Implement**

In `Domain/TimeRange.cs`, add these after `Month(...)`:

```csharp
    public static TimeRange ThisYear(TimeZoneInfo tz, DateTime nowUtc) => Year(LocalToday(tz, nowUtc).Year, tz);

    public static TimeRange Year(int year, TimeZoneInfo tz) =>
        LocalDates(new DateOnly(year, 1, 1), new DateOnly(year, 12, 31), tz);
```

Create `Domain/RangeSelection.cs`:

```csharp
using System.Globalization;

namespace SpotifyTracker.Domain;

// The dashboard's time range, parsed from the URL: a preset (?range=7d) or custom local dates
// (?from=2026-09-01&to=2026-09-30, both inclusive). Anything invalid falls back to the last 30 days with a notice.
public sealed record RangeSelection(TimeRange Range, string Key, string Label, string? Notice, DateOnly FromLocal, DateOnly ToLocal)
{
    public const string DefaultKey = "30d";
    public const string CustomKey = "custom";
    public const string InvalidNotice = "Invalid range, showing last 30 days";
    public const int MaxCustomYears = 20;

    public static readonly IReadOnlyList<(string Key, string Label)> Presets =
    [
        ("today", "Today"),
        ("7d", "Last 7 days"),
        ("30d", "Last 30 days"),
        ("month", "This month"),
        ("year", "This year"),
        ("all", "All time"),
    ];

    public static RangeSelection Parse(string? range, string? from, string? to, TimeZoneInfo tz, DateTime nowUtc, DateTime? firstPlayUtc)
    {
        if (nowUtc.Kind != DateTimeKind.Utc)
            throw new ArgumentException("nowUtc must have DateTimeKind.Utc.", nameof(nowUtc));
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(nowUtc, tz));

        if (!string.IsNullOrEmpty(range))
            return Preset(range, today, tz, firstPlayUtc) ?? Invalid(today, tz);
        if (!string.IsNullOrEmpty(from) || !string.IsNullOrEmpty(to))
            return Custom(from, to, today, tz) ?? Invalid(today, tz);
        return Preset(DefaultKey, today, tz, firstPlayUtc)!;
    }

    private static RangeSelection? Preset(string key, DateOnly today, TimeZoneInfo tz, DateTime? firstPlayUtc)
    {
        var label = Presets.FirstOrDefault(p => p.Key == key).Label;
        if (label is null) return null;

        (DateOnly From, DateOnly To) dates = key switch
        {
            "today" => (today, today),
            "7d" => (today.AddDays(-6), today),
            "30d" => (today.AddDays(-29), today),
            "month" => (new DateOnly(today.Year, today.Month, 1), new DateOnly(today.Year, today.Month, 1).AddMonths(1).AddDays(-1)),
            "year" => (new DateOnly(today.Year, 1, 1), new DateOnly(today.Year, 12, 31)),
            _ => (FirstPlayDay(firstPlayUtc, today, tz), today), // "all"
        };
        return new RangeSelection(TimeRange.LocalDates(dates.From, dates.To, tz), key, label, null, dates.From, dates.To);
    }

    private static DateOnly FirstPlayDay(DateTime? firstPlayUtc, DateOnly today, TimeZoneInfo tz)
    {
        if (firstPlayUtc is not { } first) return today;
        var day = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(first, DateTimeKind.Utc), tz));
        return day > today ? today : day;
    }

    private static RangeSelection? Custom(string? from, string? to, DateOnly today, TimeZoneInfo tz)
    {
        if (!TryParseDate(from, out var f) || !TryParseDate(to, out var t)) return null;
        if (f > t || t > today || f.AddYears(MaxCustomYears) < t) return null;
        return new RangeSelection(TimeRange.LocalDates(f, t, tz), CustomKey, CustomLabel(f, t), null, f, t);
    }

    private static RangeSelection Invalid(DateOnly today, TimeZoneInfo tz) =>
        Preset(DefaultKey, today, tz, null)! with { Notice = InvalidNotice };

    private static bool TryParseDate(string? value, out DateOnly date) =>
        DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date);

    private static string CustomLabel(DateOnly from, DateOnly to)
    {
        var c = CultureInfo.InvariantCulture;
        if (from == to) return from.ToString("MMM d, yyyy", c);
        return from.Year == to.Year
            ? $"{from.ToString("MMM d", c)} – {to.ToString("MMM d, yyyy", c)}"
            : $"{from.ToString("MMM d, yyyy", c)} – {to.ToString("MMM d, yyyy", c)}";
    }
}
```

- [ ] **Step 4: Run the tests to verify they pass**

Run the Step 2 command.
Expected: PASS, 22 new tests (21 RangeSelection + 1 TimeRange). The full suite should be about 181, with 0 warnings.

- [ ] **Step 5: Commit**

```bash
git add Domain/TimeRange.cs Domain/RangeSelection.cs SpotifyTracker.Tests/Domain/TimeRangeTests.cs SpotifyTracker.Tests/Domain/RangeSelectionTests.cs
git commit -m "feat: add dashboard range selection" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_01F2a57FTrQRjA9JFhk6ejcK"
```

---

### Task 2: `StatsQueries`

**Files:**
- Create: `Models/StatsSummary.cs`, `Models/TopItem.cs`, `Models/Bucket.cs`, `Queries/StatsQueries.cs`
- Test: `SpotifyTracker.Tests/Queries/StatsQueriesTests.cs`, `SpotifyTracker.Tests/Queries/ZeroFillTests.cs`

**Interfaces:**
- Consumes: `Db.QueryAsync<T>` and `Db.QuerySingleOrDefaultAsync<T>`, `TimeRange`, and the fixtures `PostgresFixture` / `Seed` / `DbCollection.Name`.
- Produces:
  - **Models:**
    - `StatsSummary { int Plays; int DistinctTracks; int DistinctArtists; long ListeningMs }`
    - `TopItem { string Id; string Name; string? Detail; int Plays; long ListeningMs }`
    - `Bucket { int Key; int Plays; long ListeningMs }`

    All three are sealed records with init properties.
  - **`StatsQueries(Db db)`:**
    - `const int MaxLimit = 50`
    - `Task<StatsSummary> GetSummaryAsync(Guid userId, TimeRange range, CancellationToken ct = default)`
    - `Task<IReadOnlyList<TopItem>> GetTopTracksAsync(Guid userId, TimeRange range, int limit, CancellationToken ct = default)`
    - `GetTopArtistsAsync(...)` and `GetTopAlbumsAsync(...)`, with the same signature as `GetTopTracksAsync`
    - `Task<IReadOnlyList<Bucket>> GetByHourAsync(Guid userId, TimeRange range, TimeZoneInfo tz, CancellationToken ct = default)`, which returns 24 buckets, keys 0–23
    - `GetByWeekdayAsync(...)`, with the same signature, which returns 7 buckets, keys 1–7
    - `Task<DateTime?> GetFirstPlayAtAsync(Guid userId, CancellationToken ct = default)`
    - `static IReadOnlyList<Bucket> ZeroFill(IEnumerable<Bucket> rows, int firstKey, int lastKey)`

- [ ] **Step 1: Write the failing tests**

Create `SpotifyTracker.Tests/Queries/ZeroFillTests.cs`:

```csharp
using SpotifyTracker.Models;
using SpotifyTracker.Queries;

namespace SpotifyTracker.Tests.Queries;

public class ZeroFillTests
{
    [Fact]
    public void Missing_keys_become_zero_buckets_in_key_order()
    {
        var filled = StatsQueries.ZeroFill([new Bucket { Key = 3, Plays = 2, ListeningMs = 9 }, new Bucket { Key = 1, Plays = 1 }], 1, 4);
        Assert.Equal(new[] { 1, 2, 3, 4 }, filled.Select(b => b.Key));
        Assert.Equal(new[] { 1, 0, 2, 0 }, filled.Select(b => b.Plays));
        Assert.Equal(9, filled[2].ListeningMs);
    }

    [Fact]
    public void No_rows_gives_all_zeros() =>
        Assert.All(StatsQueries.ZeroFill([], 0, 23), b => Assert.Equal(0, b.Plays));
}
```

Create `SpotifyTracker.Tests/Queries/StatsQueriesTests.cs`:

```csharp
using SpotifyTracker.Domain;
using SpotifyTracker.Queries;
using SpotifyTracker.Tests.Fixtures;

namespace SpotifyTracker.Tests.Queries;

[Collection(DbCollection.Name)]
public class StatsQueriesTests(PostgresFixture pg)
{
    private static readonly TimeZoneInfo La = TimeZoneInfo.FindSystemTimeZoneById("America/Los_Angeles");
    private static readonly TimeRange September = TimeRange.Month(2026, 9, La);
    private StatsQueries Stats => new(pg.Db);

    [Fact]
    public async Task Summary_counts_plays_tracks_primary_artists_and_listening_time()
    {
        var s = await Stats.GetSummaryAsync(Seed.MainUserId, September);
        Assert.Equal(55, s.Plays);
        Assert.Equal(5, s.DistinctTracks);
        Assert.Equal(2, s.DistinctArtists);
        Assert.Equal(10_055_000, s.ListeningMs);
    }

    [Fact]
    public async Task Top_tracks_rank_by_plays_then_listening_time()
    {
        var top = await Stats.GetTopTracksAsync(Seed.MainUserId, September, 10);
        Assert.Equal(new[] { "t_full", "t_feat", "t_duo", "t_noprimary", "t_noalbum" }, top.Select(t => t.Id));
        Assert.Equal(51, top[0].Plays);
        Assert.Equal("Primary Artist", top[0].Detail);
        Assert.Equal("Duo A", top.Single(t => t.Id == "t_duo").Detail);
        Assert.Null(top.Single(t => t.Id == "t_noprimary").Detail);
    }

    [Fact]
    public async Task Top_artists_count_primary_artists_only()
    {
        var top = await Stats.GetTopArtistsAsync(Seed.MainUserId, September, 10);
        Assert.Equal(new[] { ("Primary Artist", 53), ("Duo A", 1) }, top.Select(a => (a.Name, a.Plays)));
    }

    [Fact]
    public async Task Top_albums_skip_tracks_without_an_album()
    {
        var album = Assert.Single(await Stats.GetTopAlbumsAsync(Seed.MainUserId, September, 10));
        Assert.Equal("Main Album", album.Name);
        Assert.Equal(54, album.Plays);
        Assert.Equal("Primary Artist", album.Detail);
    }

    [Fact]
    public async Task Limit_is_applied() =>
        Assert.Equal(2, (await Stats.GetTopTracksAsync(Seed.MainUserId, September, 2)).Count);

    [Fact]
    public async Task By_hour_groups_in_local_time_and_zero_fills()
    {
        var hours = await Stats.GetByHourAsync(Seed.MainUserId, September, La);
        Assert.Equal(Enumerable.Range(0, 24), hours.Select(h => h.Key));
        var nonZero = hours.Where(h => h.Plays > 0).Select(h => (h.Key, h.Plays));
        Assert.Equal(new[] { (0, 1), (11, 4), (17, 15), (18, 15), (19, 15), (20, 4), (23, 1) }, nonZero);
    }

    [Fact]
    public async Task By_weekday_groups_in_local_time_iso_numbered()
    {
        var days = await Stats.GetByWeekdayAsync(Seed.MainUserId, September, La);
        Assert.Equal(Enumerable.Range(1, 7), days.Select(d => d.Key));
        Assert.Equal(new[] { 0, 0, 0, 1, 50, 0, 4 }, days.Select(d => d.Plays));
    }

    [Fact]
    public async Task Range_end_is_exclusive_at_local_midnight()
    {
        // Sep 1–10 local ends at Sep 11 00:00 PDT: the 23:30 play is in, the 00:30 play is out.
        var range = TimeRange.LocalDates(new DateOnly(2026, 9, 1), new DateOnly(2026, 9, 10), La);
        Assert.Equal(50, (await Stats.GetSummaryAsync(Seed.MainUserId, range)).Plays);
    }

    [Fact]
    public async Task Stats_are_per_user()
    {
        var fresh = await Stats.GetTopTracksAsync(Seed.FreshUserId, September, 10);
        Assert.Equal(new[] { "t_fresh" }, fresh.Select(t => t.Id));
        Assert.DoesNotContain(await Stats.GetTopTracksAsync(Seed.MainUserId, September, 10), t => t.Id == "t_fresh");
    }

    [Fact]
    public async Task A_user_with_no_plays_gets_zeros_and_empty_lists()
    {
        var all = TimeRange.LocalDates(new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31), La);
        var s = await Stats.GetSummaryAsync(Seed.QuietUserId, all);
        Assert.Equal((0, 0, 0, 0L), (s.Plays, s.DistinctTracks, s.DistinctArtists, s.ListeningMs));
        Assert.Empty(await Stats.GetTopTracksAsync(Seed.QuietUserId, all, 10));
        Assert.All(await Stats.GetByHourAsync(Seed.QuietUserId, all, La), h => Assert.Equal(0, h.Plays));
    }

    [Fact]
    public async Task First_play_is_the_earliest_play()
    {
        Assert.Equal(new DateTime(2026, 8, 20, 10, 0, 0, DateTimeKind.Utc), await Stats.GetFirstPlayAtAsync(Seed.MainUserId));
        Assert.Null(await Stats.GetFirstPlayAtAsync(Seed.QuietUserId));
    }
}
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test SpotifyTracker.Tests/SpotifyTracker.Tests.csproj --filter "FullyQualifiedName~StatsQueriesTests|FullyQualifiedName~ZeroFillTests"`
Expected: the build FAILS, because `StatsQueries` and `Bucket` don't exist.

- [ ] **Step 3: Implement**

Create `Models/StatsSummary.cs`:

```csharp
namespace SpotifyTracker.Models;

// Totals for one user and one range. Listening time assumes every play was a full play.
public sealed record StatsSummary
{
    public int Plays { get; init; }
    public int DistinctTracks { get; init; }
    public int DistinctArtists { get; init; }
    public long ListeningMs { get; init; }
}
```

Create `Models/TopItem.cs`:

```csharp
namespace SpotifyTracker.Models;

// One row of a top list (track, artist or album). Detail is the artist line, when there is one.
public sealed record TopItem
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public string? Detail { get; init; }
    public int Plays { get; init; }
    public long ListeningMs { get; init; }
}
```

Create `Models/Bucket.cs`:

```csharp
namespace SpotifyTracker.Models;

// One chart column: a local hour (0–23) or ISO weekday (1 = Mon … 7 = Sun).
public sealed record Bucket
{
    public int Key { get; init; }
    public int Plays { get; init; }
    public long ListeningMs { get; init; }
}
```

Create `Queries/StatsQueries.cs`:

```csharp
using SpotifyTracker.Data;
using SpotifyTracker.Domain;
using SpotifyTracker.Models;

namespace SpotifyTracker.Queries;

// Aggregates for the stats dashboard. Every query is per user and per half-open UTC range;
// local hour and weekday grouping happens in SQL with the user's IANA timezone.
public sealed class StatsQueries(Db db)
{
    public const int MaxLimit = 50;

    // Same primary-artist rule as PlayQueries: position 0, lowest artist id wins, at most one row per play.
    private const string PrimaryArtist = """
        LEFT JOIN LATERAL (
                SELECT ar.id, ar.name
                  FROM track_artists ta
                  JOIN artists ar ON ar.id = ta.artist_id
                 WHERE ta.track_id = t.id AND ta.position = 0
                 ORDER BY ar.id
                 LIMIT 1
               ) a ON true
        """;

    private const string InRange = "p.user_id = @userId AND p.played_at >= @startUtc AND p.played_at < @endUtc";

    private const string TopOrder = "ORDER BY Plays DESC, ListeningMs DESC, Name ASC, Id ASC";

    private const string SummarySql = $"""
        SELECT count(*)::int                           AS Plays,
               count(DISTINCT p.track_id)::int         AS DistinctTracks,
               count(DISTINCT a.id)::int               AS DistinctArtists,
               coalesce(sum(t.duration_ms), 0)::bigint AS ListeningMs
          FROM plays p
          JOIN tracks t ON t.id = p.track_id
          {PrimaryArtist}
         WHERE {InRange}
        """;

    private const string TopTracksSql = $"""
        SELECT t.id                         AS Id,
               t.name                       AS Name,
               max(a.name)                  AS Detail,
               count(*)::int                AS Plays,
               sum(t.duration_ms)::bigint   AS ListeningMs
          FROM plays p
          JOIN tracks t ON t.id = p.track_id
          {PrimaryArtist}
         WHERE {InRange}
         GROUP BY t.id, t.name
         {TopOrder}
         LIMIT @limit
        """;

    private const string TopArtistsSql = $"""
        SELECT a.id                         AS Id,
               a.name                       AS Name,
               NULL::text                   AS Detail,
               count(*)::int                AS Plays,
               sum(t.duration_ms)::bigint   AS ListeningMs
          FROM plays p
          JOIN tracks t ON t.id = p.track_id
          {PrimaryArtist}
         WHERE {InRange}
           AND a.id IS NOT NULL
         GROUP BY a.id, a.name
         {TopOrder}
         LIMIT @limit
        """;

    // Detail = the album's most-played primary artist in the range (mode() ignores NULLs).
    private const string TopAlbumsSql = $"""
        SELECT al.id                                   AS Id,
               al.name                                 AS Name,
               mode() WITHIN GROUP (ORDER BY a.name)   AS Detail,
               count(*)::int                           AS Plays,
               sum(t.duration_ms)::bigint              AS ListeningMs
          FROM plays p
          JOIN tracks t ON t.id = p.track_id
          JOIN albums al ON al.id = t.album_id
          {PrimaryArtist}
         WHERE {InRange}
         GROUP BY al.id, al.name
         {TopOrder}
         LIMIT @limit
        """;

    private const string ByHourSql = $"""
        SELECT extract(hour FROM p.played_at AT TIME ZONE @tz)::int AS Key,
               count(*)::int                                        AS Plays,
               coalesce(sum(t.duration_ms), 0)::bigint              AS ListeningMs
          FROM plays p
          JOIN tracks t ON t.id = p.track_id
         WHERE {InRange}
         GROUP BY 1
        """;

    private const string ByWeekdaySql = $"""
        SELECT extract(isodow FROM p.played_at AT TIME ZONE @tz)::int AS Key,
               count(*)::int                                          AS Plays,
               coalesce(sum(t.duration_ms), 0)::bigint                AS ListeningMs
          FROM plays p
          JOIN tracks t ON t.id = p.track_id
         WHERE {InRange}
         GROUP BY 1
        """;

    private const string FirstPlaySql = """
        SELECT min(played_at)
          FROM plays
         WHERE user_id = @userId
        """;

    public async Task<StatsSummary> GetSummaryAsync(Guid userId, TimeRange range, CancellationToken ct = default) =>
        await db.QuerySingleOrDefaultAsync<StatsSummary>(SummarySql, Args(userId, range), ct) ?? new StatsSummary();

    public Task<IReadOnlyList<TopItem>> GetTopTracksAsync(Guid userId, TimeRange range, int limit, CancellationToken ct = default) =>
        db.QueryAsync<TopItem>(TopTracksSql, TopArgs(userId, range, limit), ct);

    public Task<IReadOnlyList<TopItem>> GetTopArtistsAsync(Guid userId, TimeRange range, int limit, CancellationToken ct = default) =>
        db.QueryAsync<TopItem>(TopArtistsSql, TopArgs(userId, range, limit), ct);

    public Task<IReadOnlyList<TopItem>> GetTopAlbumsAsync(Guid userId, TimeRange range, int limit, CancellationToken ct = default) =>
        db.QueryAsync<TopItem>(TopAlbumsSql, TopArgs(userId, range, limit), ct);

    public async Task<IReadOnlyList<Bucket>> GetByHourAsync(Guid userId, TimeRange range, TimeZoneInfo tz, CancellationToken ct = default) =>
        ZeroFill(await db.QueryAsync<Bucket>(ByHourSql, ZoneArgs(userId, range, tz), ct), 0, 23);

    public async Task<IReadOnlyList<Bucket>> GetByWeekdayAsync(Guid userId, TimeRange range, TimeZoneInfo tz, CancellationToken ct = default) =>
        ZeroFill(await db.QueryAsync<Bucket>(ByWeekdaySql, ZoneArgs(userId, range, tz), ct), 1, 7);

    public Task<DateTime?> GetFirstPlayAtAsync(Guid userId, CancellationToken ct = default) =>
        db.QuerySingleOrDefaultAsync<DateTime?>(FirstPlaySql, new { userId }, ct);

    public static IReadOnlyList<Bucket> ZeroFill(IEnumerable<Bucket> rows, int firstKey, int lastKey)
    {
        var byKey = rows.ToDictionary(r => r.Key);
        return Enumerable.Range(firstKey, lastKey - firstKey + 1)
            .Select(key => byKey.GetValueOrDefault(key) ?? new Bucket { Key = key })
            .ToList();
    }

    private static object Args(Guid userId, TimeRange range) =>
        new { userId, startUtc = range.StartUtc, endUtc = range.EndUtc };

    private static object TopArgs(Guid userId, TimeRange range, int limit) =>
        new { userId, startUtc = range.StartUtc, endUtc = range.EndUtc, limit = Math.Clamp(limit, 1, MaxLimit) };

    private static object ZoneArgs(Guid userId, TimeRange range, TimeZoneInfo tz) =>
        new { userId, startUtc = range.StartUtc, endUtc = range.EndUtc, tz = tz.Id };
}
```

`Db.QuerySingleOrDefaultAsync<DateTime?>` returns `Task<DateTime??>`, which is `Task<DateTime?>`, so the expression-bodied member compiles. If the compiler disagrees, `await` it and return the value.

- [ ] **Step 4: Run the tests to verify they pass**

Run the Step 2 command.
Expected: PASS, 13 tests (2 ZeroFill + 11 StatsQueries). The full suite should be about 194, with 0 warnings. The guard test must still pass: no `SELECT *` and no `x.*`.

- [ ] **Step 5: Commit**

```bash
git add Models/StatsSummary.cs Models/TopItem.cs Models/Bucket.cs Queries/StatsQueries.cs SpotifyTracker.Tests/Queries/StatsQueriesTests.cs SpotifyTracker.Tests/Queries/ZeroFillTests.cs
git commit -m "feat: add stats queries for the dashboard" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_01F2a57FTrQRjA9JFhk6ejcK"
```

---

### Task 3: Theme model, validation, catalog and `themes.json`

**Files:**
- Create: `Themes/Theme.cs`, `Themes/ThemeValidator.cs`, `Themes/ThemeCatalog.cs`, `Themes/ThemeCss.cs`, `Themes/Preferences.cs`, `themes.json`
- Modify: `Program.cs` (load `themes.json`, register `ThemeCatalog`)
- Test: `SpotifyTracker.Tests/Themes/ThemeValidatorTests.cs`, `SpotifyTracker.Tests/Themes/ThemeCatalogTests.cs`, `SpotifyTracker.Tests/Themes/ThemeCssTests.cs`

**Interfaces:**
- Consumes: nothing from earlier tasks.
- Produces (namespace `SpotifyTracker.Themes`):
  - `ThemeColors` (sealed record): nine `string` init properties, defaulting to `""`, plus `IEnumerable<(string Name, string Value)> All()` in token order.
  - `Theme` (sealed record): `string Id`, `string Name`, `bool Dark`, `ThemeColors Colors`.
  - `ThemeValidator`:
    - `static IReadOnlyList<string> ColorNames`
    - `static bool IsHex(string?)`
    - `static IReadOnlyList<string> Validate(Theme theme, IEnumerable<string> takenIds)`
  - `ThemeCatalog(IConfiguration configuration, ILogger<ThemeCatalog> logger)`:
    - `const string SectionName = "Themes"`
    - `static readonly Theme BuiltIn`
    - `IReadOnlyList<Theme> Valid`, `Theme Default`, `Theme Resolve(string? id)`
  - `ThemeCss`:
    - `static string CssName(string colorName)`, for example `"SurfaceRaised"` → `"--surface-raised"`
    - `static string Variables(Theme)`
    - `static string RootRule(Theme)`
  - `Preferences`:
    - `const string ThemeCookie = "stv-theme"`
    - `const string ViewCookie = "stv-view"`
    - `static CookieOptions CookieOptions()`

- [ ] **Step 1: Write the failing tests**

Create `SpotifyTracker.Tests/Themes/ThemeValidatorTests.cs`:

```csharp
using SpotifyTracker.Themes;

namespace SpotifyTracker.Tests.Themes;

public class ThemeValidatorTests
{
    internal static Theme Valid(string id = "test-theme") => ThemeCatalog.BuiltIn with { Id = id, Name = "Test" };

    [Fact]
    public void A_complete_theme_is_valid() => Assert.Empty(ThemeValidator.Validate(Valid(), []));

    [Fact]
    public void The_built_in_theme_is_valid() => Assert.Empty(ThemeValidator.Validate(ThemeCatalog.BuiltIn, []));

    [Fact]
    public void A_missing_color_is_reported()
    {
        var theme = Valid() with { Colors = Valid().Colors with { TextMuted = "" } };
        Assert.Equal(new[] { "Theme 'test-theme': TextMuted is missing" }, ThemeValidator.Validate(theme, []));
    }

    [Theory]
    [InlineData("blue")]
    [InlineData("#12345")]
    [InlineData("#12345g")]
    public void A_non_hex_color_is_reported(string value)
    {
        var theme = Valid() with { Colors = Valid().Colors with { Accent = value } };
        Assert.Equal(new[] { $"Theme 'test-theme': Accent '{value}' is not #rrggbb" }, ThemeValidator.Validate(theme, []));
    }

    [Theory]
    [InlineData("")]
    [InlineData("Has Caps")]
    [InlineData("this-id-is-far-too-long-to-be-accepted-ok")]
    public void A_bad_id_is_reported(string id) =>
        Assert.Contains(ThemeValidator.Validate(Valid() with { Id = id }, []),
            e => e.EndsWith("Id must be 1–40 characters of a-z, 0-9 or '-'", StringComparison.Ordinal));

    [Fact]
    public void A_duplicate_id_is_reported() =>
        Assert.Equal(new[] { "Theme 'test-theme': Id is a duplicate" }, ThemeValidator.Validate(Valid(), ["test-theme"]));

    [Theory]
    [InlineData("")]
    [InlineData("A name that is much longer than forty characters")]
    public void A_bad_name_is_reported(string name) =>
        Assert.Equal(new[] { "Theme 'test-theme': Name must be 1–40 characters" }, ThemeValidator.Validate(Valid() with { Name = name }, []));
}
```

Create `SpotifyTracker.Tests/Themes/ThemeCatalogTests.cs`:

```csharp
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using SpotifyTracker.Themes;

namespace SpotifyTracker.Tests.Themes;

public class ThemeCatalogTests
{
    private static ThemeCatalog Catalog(Dictionary<string, string?> settings) =>
        new(new ConfigurationBuilder().AddInMemoryCollection(settings).Build(), NullLogger<ThemeCatalog>.Instance);

    private static Dictionary<string, string?> ThemeSettings(int index, Theme theme)
    {
        var settings = new Dictionary<string, string?>
        {
            [$"Themes:List:{index}:Id"] = theme.Id,
            [$"Themes:List:{index}:Name"] = theme.Name,
            [$"Themes:List:{index}:Dark"] = theme.Dark ? "true" : "false",
        };
        foreach (var (name, value) in theme.Colors.All())
            settings[$"Themes:List:{index}:Colors:{name}"] = value;
        return settings;
    }

    private static Dictionary<string, string?> Merge(params Dictionary<string, string?>[] parts) =>
        parts.SelectMany(p => p).ToDictionary(kv => kv.Key, kv => kv.Value);

    [Fact]
    public void Valid_themes_are_listed_and_the_default_is_resolved()
    {
        var catalog = Catalog(Merge(
            ThemeSettings(0, ThemeValidatorTests.Valid("one")),
            ThemeSettings(1, ThemeValidatorTests.Valid("two")),
            new() { ["Themes:Default"] = "two" }));

        Assert.Equal(new[] { "one", "two" }, catalog.Valid.Select(t => t.Id));
        Assert.Equal("two", catalog.Default.Id);
    }

    [Fact]
    public void An_invalid_default_falls_back_to_the_first_valid_theme()
    {
        var catalog = Catalog(Merge(ThemeSettings(0, ThemeValidatorTests.Valid("one")), new() { ["Themes:Default"] = "missing" }));
        Assert.Equal("one", catalog.Default.Id);
    }

    [Fact]
    public void No_valid_themes_means_the_built_in_theme()
    {
        var catalog = Catalog(new());
        Assert.Equal(new[] { ThemeCatalog.BuiltIn }, catalog.Valid);
        Assert.Equal(ThemeCatalog.BuiltIn, catalog.Default);
    }

    [Fact]
    public void Unbindable_configuration_means_the_built_in_theme()
    {
        var settings = ThemeSettings(0, ThemeValidatorTests.Valid("one"));
        settings["Themes:List:0:Dark"] = "maybe";
        Assert.Equal(ThemeCatalog.BuiltIn, Catalog(settings).Default);
    }

    [Fact]
    public void Invalid_and_duplicate_themes_are_excluded()
    {
        var broken = ThemeValidatorTests.Valid("broken") with { Colors = ThemeCatalog.BuiltIn.Colors with { Surface = "nope" } };
        var catalog = Catalog(Merge(
            ThemeSettings(0, ThemeValidatorTests.Valid("one")),
            ThemeSettings(1, broken),
            ThemeSettings(2, ThemeValidatorTests.Valid("one") with { Name = "Second one" })));
        Assert.Equal(new[] { "one" }, catalog.Valid.Select(t => t.Id));
        Assert.Equal("Test", catalog.Valid[0].Name);
    }

    [Fact]
    public void Resolve_returns_the_named_theme_or_the_default()
    {
        var catalog = Catalog(Merge(ThemeSettings(0, ThemeValidatorTests.Valid("one")), ThemeSettings(1, ThemeValidatorTests.Valid("two"))));
        Assert.Equal("two", catalog.Resolve("two").Id);
        Assert.Equal("one", catalog.Resolve("nope").Id);
        Assert.Equal("one", catalog.Resolve(null).Id);
    }

    [Fact]
    public void The_shipped_themes_file_is_valid()
    {
        var root = FindAppRoot();
        var config = new ConfigurationBuilder().AddJsonFile(Path.Combine(root, "themes.json"), optional: false).Build();
        var catalog = new ThemeCatalog(config, NullLogger<ThemeCatalog>.Instance);

        Assert.Equal(new[] { "catppuccin-mocha", "catppuccin-latte" }, catalog.Valid.Select(t => t.Id));
        Assert.Equal("catppuccin-mocha", catalog.Default.Id);
        Assert.Equal("#1e1e2e", catalog.Default.Colors.Surface);
    }

    private static string FindAppRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "SpotifyTracker.csproj")))
                return dir.FullName;
        throw new InvalidOperationException("Could not find SpotifyTracker.csproj above " + AppContext.BaseDirectory);
    }
}
```

Create `SpotifyTracker.Tests/Themes/ThemeCssTests.cs`:

```csharp
using SpotifyTracker.Themes;

namespace SpotifyTracker.Tests.Themes;

public class ThemeCssTests
{
    [Fact]
    public void Root_rule_lists_every_token_as_a_css_variable()
    {
        var css = ThemeCss.RootRule(ThemeCatalog.BuiltIn);
        Assert.StartsWith(":root{", css);
        Assert.Contains("--surface:#1e1e2e", css);
        Assert.Contains("--surface-raised:#313244", css);
        Assert.Contains("--text-muted:#a6adc8", css);
        Assert.Contains("--chart-bar:#89b4fa", css);
        Assert.Contains("color-scheme:dark", css);
        Assert.Equal(9, css.Split("--").Length - 1);
    }
}
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test SpotifyTracker.Tests/SpotifyTracker.Tests.csproj --filter "FullyQualifiedName~SpotifyTracker.Tests.Themes"`
Expected: the build FAILS, because the `SpotifyTracker.Themes` namespace doesn't exist.

- [ ] **Step 3: Implement**

Create `Themes/Theme.cs`:

```csharp
namespace SpotifyTracker.Themes;

// The nine colors every theme defines. Order matches the CSS variables and the playground.
public sealed record ThemeColors
{
    public string Surface { get; init; } = "";
    public string SurfaceRaised { get; init; } = "";
    public string Border { get; init; } = "";
    public string Text { get; init; } = "";
    public string TextMuted { get; init; } = "";
    public string Accent { get; init; } = "";
    public string ChartBar { get; init; } = "";
    public string Warning { get; init; } = "";
    public string Danger { get; init; } = "";

    public IEnumerable<(string Name, string Value)> All() =>
    [
        (nameof(Surface), Surface), (nameof(SurfaceRaised), SurfaceRaised), (nameof(Border), Border),
        (nameof(Text), Text), (nameof(TextMuted), TextMuted), (nameof(Accent), Accent),
        (nameof(ChartBar), ChartBar), (nameof(Warning), Warning), (nameof(Danger), Danger),
    ];
}

// One entry of themes.json.
public sealed record Theme
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public bool Dark { get; init; }
    public ThemeColors Colors { get; init; } = new();
}
```

Create `Themes/ThemeValidator.cs`:

```csharp
using System.Text.RegularExpressions;

namespace SpotifyTracker.Themes;

// Format checks only (no accessibility rules). They matter because theme values are written into a <style> block.
public static partial class ThemeValidator
{
    public static readonly IReadOnlyList<string> ColorNames = new ThemeColors().All().Select(c => c.Name).ToList();

    public static bool IsHex(string? value) =>
        value is { Length: 7 } && value[0] == '#' && value.AsSpan(1).ContainsAnyExcept(HexDigits) is false;

    public static IReadOnlyList<string> Validate(Theme theme, IEnumerable<string> takenIds)
    {
        var errors = new List<string>();
        var label = string.IsNullOrEmpty(theme.Id) ? "(no id)" : theme.Id;

        if (!IdPattern().IsMatch(theme.Id ?? ""))
            errors.Add($"Theme '{label}': Id must be 1–40 characters of a-z, 0-9 or '-'");
        else if (takenIds.Contains(theme.Id, StringComparer.Ordinal))
            errors.Add($"Theme '{label}': Id is a duplicate");

        if (string.IsNullOrWhiteSpace(theme.Name) || theme.Name.Length > 40)
            errors.Add($"Theme '{label}': Name must be 1–40 characters");

        foreach (var (name, value) in (theme.Colors ?? new ThemeColors()).All())
        {
            if (string.IsNullOrEmpty(value))
                errors.Add($"Theme '{label}': {name} is missing");
            else if (!IsHex(value))
                errors.Add($"Theme '{label}': {name} '{value}' is not #rrggbb");
        }
        return errors;
    }

    private static readonly System.Buffers.SearchValues<char> HexDigits =
        System.Buffers.SearchValues.Create("0123456789abcdefABCDEF");

    [GeneratedRegex("^[a-z0-9-]{1,40}$")]
    private static partial Regex IdPattern();
}
```

Create `Themes/ThemeCatalog.cs`:

```csharp
using System.Collections.Concurrent;

namespace SpotifyTracker.Themes;

// Themes come from configuration (themes.json, reloaded on change). Invalid entries are skipped with a warning;
// with no valid theme at all, the built-in Mocha theme is used so the site always renders.
public sealed class ThemeCatalog(IConfiguration configuration, ILogger<ThemeCatalog> logger)
{
    public const string SectionName = "Themes";

    public static readonly Theme BuiltIn = new()
    {
        Id = "builtin",
        Name = "Built-in (Mocha)",
        Dark = true,
        Colors = new ThemeColors
        {
            Surface = "#1e1e2e", SurfaceRaised = "#313244", Border = "#45475a",
            Text = "#cdd6f4", TextMuted = "#a6adc8", Accent = "#89b4fa",
            ChartBar = "#89b4fa", Warning = "#f9e2af", Danger = "#f38ba8",
        },
    };

    private readonly ConcurrentDictionary<string, byte> _logged = new(StringComparer.Ordinal);

    public IReadOnlyList<Theme> Valid => Load().Valid;

    public Theme Default => Load().Default;

    public Theme Resolve(string? id)
    {
        var (valid, fallback) = Load();
        return valid.FirstOrDefault(t => string.Equals(t.Id, id, StringComparison.Ordinal)) ?? fallback;
    }

    private (IReadOnlyList<Theme> Valid, Theme Default) Load()
    {
        var section = configuration.GetSection(SectionName);
        List<Theme> configured;
        try
        {
            configured = section.GetSection("List").Get<List<Theme>>() ?? [];
        }
        catch (InvalidOperationException ex)
        {
            LogOnce(LogLevel.Error, $"Themes configuration could not be read ({ex.Message}); using the built-in theme");
            return ([BuiltIn], BuiltIn);
        }

        var valid = new List<Theme>();
        foreach (var theme in configured)
        {
            var errors = ThemeValidator.Validate(theme, valid.Select(v => v.Id));
            if (errors.Count == 0)
                valid.Add(theme);
            else
                foreach (var error in errors) LogOnce(LogLevel.Warning, error);
        }

        if (valid.Count == 0)
        {
            LogOnce(LogLevel.Error, "No valid themes configured; using the built-in theme");
            return ([BuiltIn], BuiltIn);
        }

        var defaultId = section["Default"];
        var chosen = valid.FirstOrDefault(t => string.Equals(t.Id, defaultId, StringComparison.Ordinal));
        if (chosen is null)
        {
            LogOnce(LogLevel.Warning, $"Default theme '{defaultId}' is not a valid theme; using '{valid[0].Id}'");
            chosen = valid[0];
        }
        return (valid, chosen);
    }

    private void LogOnce(LogLevel level, string message)
    {
        if (_logged.TryAdd(message, 0))
            logger.Log(level, "{Message}", message);
    }
}
```

`IConfiguration`, `ILogger<T>` and `LogLevel` come from Web SDK implicit usings. `Get<T>()` is `Microsoft.Extensions.Configuration.ConfigurationBinder`, part of the shared framework; add `using Microsoft.Extensions.Configuration;` if it isn't in scope.

Create `Themes/ThemeCss.cs`:

```csharp
using System.Text.RegularExpressions;

namespace SpotifyTracker.Themes;

// Turns a validated theme into CSS custom properties. Only call with themes that passed ThemeValidator:
// the values go into a <style> block or a style attribute as-is.
public static partial class ThemeCss
{
    public static string CssName(string colorName) =>
        "--" + WordBoundary().Replace(colorName, "-").ToLowerInvariant();

    public static string Variables(Theme theme) =>
        string.Join(";", theme.Colors.All().Select(c => $"{CssName(c.Name)}:{c.Value}"))
        + $";color-scheme:{(theme.Dark ? "dark" : "light")}";

    public static string RootRule(Theme theme) => ":root{" + Variables(theme) + "}";

    [GeneratedRegex("(?<=[a-z])(?=[A-Z])")]
    private static partial Regex WordBoundary();
}
```

Create `Themes/Preferences.cs`:

```csharp
namespace SpotifyTracker.Themes;

// Per-device display preferences, kept in cookies because the database is read-only.
// Cookie values are only ever compared against known values, never echoed into pages.
public static class Preferences
{
    public const string ThemeCookie = "stv-theme";
    public const string ViewCookie = "stv-view";

    public static CookieOptions CookieOptions() => new()
    {
        Path = "/",
        SameSite = SameSiteMode.Lax,
        HttpOnly = true,
        IsEssential = true,
        MaxAge = TimeSpan.FromDays(365),
    };
}
```

Create `themes.json` in the repo root, next to `appsettings.json`:

```json
{
  "Themes": {
    "Default": "catppuccin-mocha",
    "List": [
      {
        "Id": "catppuccin-mocha",
        "Name": "Catppuccin Mocha",
        "Dark": true,
        "Colors": {
          "Surface": "#1e1e2e",
          "SurfaceRaised": "#313244",
          "Border": "#45475a",
          "Text": "#cdd6f4",
          "TextMuted": "#a6adc8",
          "Accent": "#89b4fa",
          "ChartBar": "#89b4fa",
          "Warning": "#f9e2af",
          "Danger": "#f38ba8"
        }
      },
      {
        "Id": "catppuccin-latte",
        "Name": "Catppuccin Latte",
        "Dark": false,
        "Colors": {
          "Surface": "#eff1f5",
          "SurfaceRaised": "#e6e9ef",
          "Border": "#ccd0da",
          "Text": "#4c4f69",
          "TextMuted": "#5c5f77",
          "Accent": "#1e66f5",
          "ChartBar": "#1e66f5",
          "Warning": "#df8e1d",
          "Danger": "#d20f39"
        }
      }
    ]
  }
}
```

In `Program.cs`:

1. Add `using SpotifyTracker.Themes;`.
2. Directly after `var builder = WebApplication.CreateBuilder(args);`, add:

```csharp
// Owner-editable color themes. A broken file is ignored (the built-in theme is used) instead of stopping the app.
builder.Configuration.AddJsonFile(source =>
{
    source.Path = "themes.json";
    source.Optional = true;
    source.ReloadOnChange = true;
    source.OnLoadException = context => context.Ignore = true;
});
```

3. Next to the other singletons, add `builder.Services.AddSingleton<ThemeCatalog>();`.

- [ ] **Step 4: Run the tests to verify they pass**

Run the Step 2 command.
Expected: PASS, 20 tests (Validator 12, Catalog 7 including the shipped-file test, Css 1). The full suite should be about 214, with 0 warnings.

- [ ] **Step 5: Commit**

```bash
git add Themes/ themes.json Program.cs SpotifyTracker.Tests/Themes/
git commit -m "feat: add theme model, validation and catalog with Catppuccin themes" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_01F2a57FTrQRjA9JFhk6ejcK"
```

---

### Task 4: Apply themes site-wide, theme picker, `POST /theme`

**Files:**
- Modify:
  - `Components/App.razor`, `Components/_Imports.razor`
  - `Components/Layout/MainLayout.razor`, `Components/Layout/MainLayout.razor.css`
  - `Components/Layout/NavMenu.razor`, `Components/Layout/NavMenu.razor.css`
  - `wwwroot/app.css`, `Program.cs`
- Create: `Components/Layout/ThemePicker.razor`
- Test: `SpotifyTracker.Tests/Web/ThemeFlowTests.cs`

**Interfaces:**
- Consumes: `ThemeCatalog`, `ThemeCss.RootRule`, `Preferences` (T3), `LocalUrl.OrDefault` (profiles), and `AppTestBase` / `AppFactory` (profiles tests).
- Produces:
  - the anonymous `POST /theme` endpoint, with form fields `id` and `returnUrl`
  - CSS variables on every page
  - the `.card-raised` utility class used by later tasks

- [ ] **Step 1: Write the failing tests**

Create `SpotifyTracker.Tests/Web/ThemeFlowTests.cs`:

```csharp
using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using SpotifyTracker.Tests.Fixtures;

namespace SpotifyTracker.Tests.Web;

[Collection(DbCollection.Name)]
public class ThemeFlowTests(PostgresFixture pg) : AppTestBase(pg)
{
    private static async Task<HttpResponseMessage> PostThemeAsync(HttpClient client, string id, bool withToken = true)
    {
        var page = await client.GetAsync("/profiles");
        var fields = withToken ? HiddenFields(await page.Content.ReadAsStringAsync()) : new Dictionary<string, string>();
        fields["id"] = id;
        fields["returnUrl"] = "/profiles";
        return await client.PostAsync("/theme", new FormUrlEncodedContent(fields));
    }

    [Fact]
    public async Task Pages_use_the_default_mocha_theme()
    {
        var html = await (await NewClient().GetAsync("/profiles")).Content.ReadAsStringAsync();
        Assert.Contains("--surface:#1e1e2e", html);
        Assert.Contains("Catppuccin Latte", html); // offered in the picker
    }

    [Fact]
    public async Task Picking_a_theme_is_remembered_and_applied()
    {
        var client = NewClient();
        Assert.Equal("/profiles", RedirectPath(await PostThemeAsync(client, "catppuccin-latte")));

        var html = await (await client.GetAsync("/profiles")).Content.ReadAsStringAsync();
        Assert.Contains("--surface:#eff1f5", html);
        Assert.DoesNotContain("--surface:#1e1e2e", html);
    }

    [Fact]
    public async Task Unknown_theme_is_rejected() =>
        Assert.Equal(HttpStatusCode.BadRequest, (await PostThemeAsync(NewClient(), "nope")).StatusCode);

    [Fact]
    public async Task Theme_post_without_an_antiforgery_token_is_rejected() =>
        Assert.Equal(HttpStatusCode.BadRequest, (await PostThemeAsync(NewClient(), "catppuccin-latte", withToken: false)).StatusCode);

    [Fact]
    public async Task A_forged_theme_cookie_falls_back_to_the_default()
    {
        var client = Factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = false });
        var request = new HttpRequestMessage(HttpMethod.Get, "/profiles");
        request.Headers.Add("Cookie", "stv-theme=forged-value");
        var html = await (await client.SendAsync(request)).Content.ReadAsStringAsync();
        Assert.Contains("--surface:#1e1e2e", html);
        Assert.DoesNotContain("forged-value", html);
    }

    [Fact]
    public async Task A_broken_theme_in_configuration_is_hidden_from_the_picker()
    {
        var settings = new Dictionary<string, string?>(TestProfiles)
        {
            ["Themes:List:5:Id"] = "broken-theme",
            ["Themes:List:5:Name"] = "Broken Theme",
            ["Themes:List:5:Colors:Surface"] = "not-a-color",
        };
        using var factory = new AppFactory(pg.AppConnectionString, settings);
        var html = await (await factory.CreateClient().GetAsync("/profiles")).Content.ReadAsStringAsync();
        Assert.DoesNotContain("Broken Theme", html);
        Assert.Contains("Catppuccin Mocha", html);
        Assert.Contains("Catppuccin Latte", html);
    }
}
```

The broken entry uses list index 5 so that it adds a new entry rather than overlaying the two from `themes.json`.

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test SpotifyTracker.Tests/SpotifyTracker.Tests.csproj --filter "FullyQualifiedName~ThemeFlowTests"`
Expected: FAIL. There's no `--surface` in the pages, and `POST /theme` returns 404 or 405.

- [ ] **Step 3: Implement**

`Components/_Imports.razor`: append these lines:

```razor
@using SpotifyTracker.Themes
```

`Components/App.razor`:
1. Add these as the first lines:

```razor
@using SpotifyTracker.Themes
@inject ThemeCatalog Themes
```

2. Add this directly after the `app.css` `<link>`:

```razor
    <style>@((MarkupString)ThemeCss.RootRule(_theme))</style>
```

3. Add this at the end of the file:

```razor
@code {
    [CascadingParameter] private HttpContext? HttpContext { get; set; }

    // Only a validated theme from the catalog is rendered; the cookie just names one.
    private Theme _theme = ThemeCatalog.BuiltIn;

    protected override void OnInitialized() =>
        _theme = Themes.Resolve(HttpContext?.Request.Cookies[Preferences.ThemeCookie]);
}
```

Create `Components/Layout/ThemePicker.razor`:

```razor
@inject ThemeCatalog Themes
@inject NavigationManager Navigation

<form method="post" action="/theme" class="theme-picker">
    <AntiforgeryToken />
    <input type="hidden" name="returnUrl" value="@ReturnUrl" />
    <label for="theme-select" class="visually-hidden">Theme</label>
    <select id="theme-select" name="id" class="form-select form-select-sm">
        @foreach (var theme in Themes.Valid)
        {
            <option value="@theme.Id" selected="@(theme.Id == _current.Id)">@theme.Name</option>
        }
    </select>
    <button type="submit" class="btn btn-sm btn-outline-primary">Apply</button>
</form>

@code {
    [CascadingParameter] private HttpContext? HttpContext { get; set; }

    private Theme _current = ThemeCatalog.BuiltIn;

    private string ReturnUrl => "/" + Navigation.ToBaseRelativePath(Navigation.Uri);

    protected override void OnInitialized() =>
        _current = Themes.Resolve(HttpContext?.Request.Cookies[Preferences.ThemeCookie]);
}
```

`Components/Layout/MainLayout.razor`: replace the `<div class="top-row px-4"> … </div>` block with:

```razor
        <div class="top-row px-4">
            @if (HttpContext?.User.Identity is { IsAuthenticated: true } identity)
            {
                <span class="me-3">Signed in as @identity.Name</span>
                <form method="post" action="/logout" class="d-inline">
                    <AntiforgeryToken />
                    <button type="submit" class="btn btn-link p-0">Switch profile</button>
                </form>
                <a href="/themes/try">Try colors</a>
            }
            <ThemePicker />
        </div>
```

`Components/Layout/MainLayout.razor.css`:
1. In the `.sidebar` rule, replace `background-image: linear-gradient(180deg, rgb(5, 39, 103) 0%, #3a0647 70%);` with:

```css
    background: var(--surface-raised);
    border-right: 1px solid var(--border);
```

2. In the `.top-row` rule, replace `background-color: #f7f7f7;` with `background-color: var(--surface-raised);`, and replace `border-bottom: 1px solid #d6d5d5;` with `border-bottom: 1px solid var(--border);`.

3. Append:

```css
.top-row ::deep .theme-picker {
    display: inline-flex;
    align-items: center;
    gap: 0.25rem;
    margin-left: 1.5rem;
}
```

`Components/Layout/NavMenu.razor`:
1. Change `<div class="top-row ps-3 navbar navbar-dark">` to `<div class="top-row ps-3 navbar">`.
2. Delete the three `<span class="bi ... aria-hidden="true"></span>` elements, keeping the link text.
3. Add a third nav item after Dashboard:

```razor
        <div class="nav-item px-3">
            <NavLink class="nav-link" href="themes/try">
                Themes
            </NavLink>
        </div>
```

`Components/Layout/NavMenu.razor.css`:
1. In `.top-row`, replace `background-color: rgba(0,0,0,0.4);` with `background-color: var(--surface);`.
2. In `.nav-item ::deep .nav-link`, replace `color: #d7d7d7;` with `color: var(--text-muted);`.
3. In `.nav-item ::deep a.active`, replace both declarations with `background-color: var(--surface);` and `color: var(--text);`.
4. In `.nav-item ::deep .nav-link:hover`, replace both declarations with `background-color: var(--border);` and `color: var(--text);`.
5. Append:

```css
.navbar-brand {
    color: var(--text);
}
```

`wwwroot/app.css`:
1. Replace the `html, body { … }` rule with:

```css
html, body {
    font-family: 'Helvetica Neue', Helvetica, Arial, sans-serif;
    background-color: var(--surface);
    color: var(--text);
}
```

2. Replace the `a, .btn-link { … }` rule with:

```css
a, .btn-link {
    color: var(--text);
    text-decoration-color: var(--accent);
    text-underline-offset: 2px;
}
```

3. Replace the `.btn-primary { … }` rule with:

```css
.btn-primary {
    color: var(--surface);
    background-color: var(--accent);
    border-color: var(--accent);
}
```

4. Append:

```css
/* Theme: Bootstrap pieces the site uses, mapped onto the theme's CSS variables (see Components/App.razor). */
.text-muted { color: var(--text-muted) !important; }
.text-danger { color: var(--danger) !important; }
.text-warning { color: var(--text) !important; }
.table {
    --bs-table-color: var(--text);
    --bs-table-bg: transparent;
    --bs-table-border-color: var(--border);
}
.btn-outline-primary { color: var(--text); border-color: var(--accent); }
.btn-outline-primary:hover, .btn-outline-primary:focus { color: var(--surface); background-color: var(--accent); border-color: var(--accent); }
.alert-warning { color: var(--text); background-color: var(--surface-raised); border: 1px solid var(--warning); }
.form-control, .form-select { color: var(--text); background-color: var(--surface-raised); border-color: var(--border); }
.card-raised { background-color: var(--surface-raised); border: 1px solid var(--border); border-radius: 8px; padding: 0.75rem 1rem; }
```

`Program.cs`: after the `/logout` endpoint and before `app.MapRazorComponents<App>()`, add:

```csharp
app.MapPost("/theme", async (HttpContext context, ThemeCatalog themes) =>
    {
        // Same explicit antiforgery enforcement as /logout.
        if (context.Features.Get<IAntiforgeryValidationFeature>() is not { IsValid: true })
            return Results.Text("Invalid antiforgery token.", statusCode: StatusCodes.Status400BadRequest);

        var form = await context.Request.ReadFormAsync();
        var id = form["id"].ToString();
        if (!themes.Valid.Any(t => t.Id == id))
            return Results.Text("Unknown theme.", statusCode: StatusCodes.Status400BadRequest);

        context.Response.Cookies.Append(Preferences.ThemeCookie, id, Preferences.CookieOptions());
        return Results.LocalRedirect(LocalUrl.OrDefault(form["returnUrl"].ToString(), "/"));
    })
    .AllowAnonymous()
    .WithMetadata(new RequireAntiforgeryTokenAttribute());
```

- [ ] **Step 4: Run the tests to verify they pass**

Run: `dotnet test SpotifyTracker.Tests/SpotifyTracker.Tests.csproj`
Expected: PASS, about 221 tests, 0 warnings.

The existing `ProfileFlowTests` must stay green. Pages now carry extra hidden inputs from the theme form (`returnUrl`, a second antiforgery token with the same value), and Blazor ignores the unknown form fields.

- [ ] **Step 5: Commit**

```bash
git add Components/ wwwroot/app.css Program.cs SpotifyTracker.Tests/Web/ThemeFlowTests.cs
git commit -m "feat: apply themes site-wide with a remembered theme picker" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_01F2a57FTrQRjA9JFhk6ejcK"
```

---

### Task 5: `DashboardData`, `ChartMath`, `DashboardState`

**Files:**
- Create: `Domain/ChartMath.cs`, `Services/DashboardData.cs`, `Components/Stats/DashboardState.cs`
- Modify: `Program.cs` (register `StatsQueries` and `DashboardData`)
- Test: `SpotifyTracker.Tests/Domain/ChartMathTests.cs`, `SpotifyTracker.Tests/Services/DashboardDataTests.cs`, `SpotifyTracker.Tests/Components/DashboardStateTests.cs`

**Interfaces:**
- Consumes: `StatsQueries` and `Bucket` (T2), `RangeSelection` (T1), `PlayQueries.GetRecentPlaysAsync` / `GetPossibleGapsAsync`, and `PlayRow` (foundation).
- Produces:
  - **`ChartMath`:**
    - `static int? PeakIndex(IReadOnlyList<Bucket>)`
    - `static string HourLabel(int)`
    - `static string WeekdayLabel(int)`
    - `static double Fraction(int value, int max)`
    - `static string PlaysText(int)`
  - **`DashboardModel`** (sealed record):
    - `RangeSelection Range`, `StatsSummary Summary`
    - `IReadOnlyList<TopItem> TopTracks`, `TopArtists`, `TopAlbums`
    - `IReadOnlyList<Bucket> ByHour`, `ByWeekday`
    - `IReadOnlyList<PlayRow> RecentPlays`
    - `DateTime? GapBeforeUtc`
  - **`DashboardData(StatsQueries stats, PlayQueries plays)`:**
    - `const int TopLimit = 10`
    - `Task<DateTime?> GetFirstPlayAtAsync(Guid userId, CancellationToken ct = default)`
    - `Task<DashboardModel> LoadAsync(Guid userId, TimeZoneInfo tz, RangeSelection range, CancellationToken ct = default)`
  - **`SpotifyTracker.Components.Stats.DashboardState(RangeSelection Range, string View, string Tab)`** (sealed record):
    - constants `PageView = "page"`, `TabsView = "tabs"`, `OverviewTab = "overview"`, `PatternsTab = "patterns"`, `RecentTab = "recent"`
    - `static string? NormalizeView(string?)`
    - `static string NormalizeTab(string?)`
    - `string Href(string? rangeKey = null, string? view = null, string? tab = null)`

- [ ] **Step 1: Write the failing tests**

Create `SpotifyTracker.Tests/Domain/ChartMathTests.cs`:

```csharp
using SpotifyTracker.Domain;
using SpotifyTracker.Models;

namespace SpotifyTracker.Tests.Domain;

public class ChartMathTests
{
    private static List<Bucket> Buckets(params int[] plays) =>
        plays.Select((p, i) => new Bucket { Key = i, Plays = p }).ToList();

    [Fact]
    public void Peak_is_the_largest_bucket_and_ties_go_to_the_earliest() =>
        Assert.Equal(1, ChartMath.PeakIndex(Buckets(0, 15, 15, 4)));

    [Fact]
    public void All_zero_buckets_have_no_peak() => Assert.Null(ChartMath.PeakIndex(Buckets(0, 0, 0)));

    [Theory]
    [InlineData(0, "12am")]
    [InlineData(9, "9am")]
    [InlineData(12, "12pm")]
    [InlineData(21, "9pm")]
    public void Hour_labels_are_12_hour(int hour, string label) => Assert.Equal(label, ChartMath.HourLabel(hour));

    [Theory]
    [InlineData(1, "Mon")]
    [InlineData(7, "Sun")]
    public void Weekday_labels_are_iso(int day, string label) => Assert.Equal(label, ChartMath.WeekdayLabel(day));

    [Theory]
    [InlineData(1, "1 play")]
    [InlineData(14, "14 plays")]
    public void Plays_text_is_pluralized(int n, string text) => Assert.Equal(text, ChartMath.PlaysText(n));

    [Fact]
    public void Fraction_of_a_zero_max_is_zero() => Assert.Equal(0, ChartMath.Fraction(0, 0));
}
```

Create `SpotifyTracker.Tests/Services/DashboardDataTests.cs`:

```csharp
using SpotifyTracker.Domain;
using SpotifyTracker.Queries;
using SpotifyTracker.Services;
using SpotifyTracker.Tests.Fixtures;

namespace SpotifyTracker.Tests.Services;

[Collection(DbCollection.Name)]
public class DashboardDataTests(PostgresFixture pg)
{
    private static readonly TimeZoneInfo La = TimeZoneInfo.FindSystemTimeZoneById("America/Los_Angeles");
    private static readonly DateTime NowUtc = new(2026, 10, 3, 2, 40, 0, DateTimeKind.Utc);
    private DashboardData Data => new(new StatsQueries(pg.Db), new PlayQueries(pg.Db));

    private static RangeSelection Custom(string from, string to) => RangeSelection.Parse(null, from, to, La, NowUtc, null);

    [Fact]
    public async Task September_model_has_totals_lists_charts_and_recent_plays()
    {
        var m = await Data.LoadAsync(Seed.MainUserId, La, Custom("2026-09-01", "2026-09-30"));

        Assert.Equal(55, m.Summary.Plays);
        Assert.Equal("Full Batch Song", m.TopTracks[0].Name);
        Assert.Equal("Primary Artist", m.TopArtists[0].Name);
        Assert.Equal("Main Album", m.TopAlbums[0].Name);
        Assert.Equal(24, m.ByHour.Count);
        Assert.Equal(50, m.ByWeekday.Single(d => d.Key == 5).Plays);
        Assert.Equal(50, m.RecentPlays.Count);
        Assert.Equal("t_feat", m.RecentPlays[0].TrackId);
        Assert.Null(m.GapBeforeUtc); // the full batch falls on Aug 31 local
    }

    [Fact]
    public async Task August_model_reports_the_possible_gap()
    {
        var m = await Data.LoadAsync(Seed.MainUserId, La, Custom("2026-08-01", "2026-08-31"));
        Assert.Equal(new DateTime(2026, 9, 1, 0, 0, 0, DateTimeKind.Utc), m.GapBeforeUtc);
    }
}
```

Create `SpotifyTracker.Tests/Components/DashboardStateTests.cs`:

```csharp
using SpotifyTracker.Components.Stats;
using SpotifyTracker.Domain;

namespace SpotifyTracker.Tests.Components;

public class DashboardStateTests
{
    private static readonly TimeZoneInfo La = TimeZoneInfo.FindSystemTimeZoneById("America/Los_Angeles");
    private static readonly DateTime NowUtc = new(2026, 10, 3, 2, 40, 0, DateTimeKind.Utc);

    private static RangeSelection Preset(string key) => RangeSelection.Parse(key, null, null, La, NowUtc, null);

    [Fact]
    public void Range_links_keep_the_current_tab_in_tabs_view() =>
        Assert.Equal("/dashboard?range=7d&tab=patterns",
            new DashboardState(Preset("30d"), DashboardState.TabsView, DashboardState.PatternsTab).Href(rangeKey: "7d"));

    [Fact]
    public void Custom_ranges_are_carried_as_dates()
    {
        var custom = RangeSelection.Parse(null, "2026-09-01", "2026-09-30", La, NowUtc, null);
        Assert.Equal("/dashboard?from=2026-09-01&to=2026-09-30&tab=recent",
            new DashboardState(custom, DashboardState.TabsView, DashboardState.RecentTab).Href());
    }

    [Fact]
    public void View_links_set_the_view_and_page_view_drops_the_tab()
    {
        var state = new DashboardState(Preset("month"), DashboardState.TabsView, DashboardState.PatternsTab);
        Assert.Equal("/dashboard?range=month&view=page", state.Href(view: DashboardState.PageView));
        Assert.Equal("/dashboard?range=month&view=tabs&tab=patterns", state.Href(view: DashboardState.TabsView));
    }

    [Fact]
    public void Overview_tab_is_left_out_of_links() =>
        Assert.Equal("/dashboard?range=30d",
            new DashboardState(Preset("30d"), DashboardState.TabsView, DashboardState.OverviewTab).Href());

    [Theory]
    [InlineData("page", "page")]
    [InlineData("tabs", "tabs")]
    [InlineData("TABS", null)]
    [InlineData("grid", null)]
    [InlineData(null, null)]
    public void NormalizeView_accepts_only_known_views(string? input, string? expected) =>
        Assert.Equal(expected, DashboardState.NormalizeView(input));

    [Theory]
    [InlineData("patterns", "patterns")]
    [InlineData("recent", "recent")]
    [InlineData("nope", "overview")]
    [InlineData(null, "overview")]
    public void NormalizeTab_falls_back_to_overview(string? input, string expected) =>
        Assert.Equal(expected, DashboardState.NormalizeTab(input));
}
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test SpotifyTracker.Tests/SpotifyTracker.Tests.csproj --filter "FullyQualifiedName~ChartMathTests|FullyQualifiedName~DashboardDataTests|FullyQualifiedName~DashboardStateTests"`
Expected: the build FAILS, because the types don't exist.

- [ ] **Step 3: Implement**

Create `Domain/ChartMath.cs`:

```csharp
using System.Globalization;
using SpotifyTracker.Models;

namespace SpotifyTracker.Domain;

// Small pure helpers shared by the dashboard charts and lists.
public static class ChartMath
{
    private static readonly string[] Weekdays = ["Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun"];

    // Index of the bucket with the most plays; ties go to the earliest. Null when every bucket is zero.
    public static int? PeakIndex(IReadOnlyList<Bucket> buckets)
    {
        int? best = null;
        for (var i = 0; i < buckets.Count; i++)
            if (buckets[i].Plays > 0 && (best is null || buckets[i].Plays > buckets[best.Value].Plays))
                best = i;
        return best;
    }

    public static string HourLabel(int hour) => hour switch
    {
        0 => "12am",
        12 => "12pm",
        < 12 => hour.ToString(CultureInfo.InvariantCulture) + "am",
        _ => (hour - 12).ToString(CultureInfo.InvariantCulture) + "pm",
    };

    // ISO weekday: 1 = Mon … 7 = Sun.
    public static string WeekdayLabel(int isoDay) => Weekdays[isoDay - 1];

    public static double Fraction(int value, int max) => max <= 0 ? 0 : (double)value / max;

    public static string PlaysText(int plays) =>
        plays == 1 ? "1 play" : plays.ToString(CultureInfo.InvariantCulture) + " plays";
}
```

Create `Services/DashboardData.cs`:

```csharp
using SpotifyTracker.Domain;
using SpotifyTracker.Models;
using SpotifyTracker.Queries;

namespace SpotifyTracker.Services;

// Everything the dashboard shows for one user and one range.
public sealed record DashboardModel
{
    public required RangeSelection Range { get; init; }
    public required StatsSummary Summary { get; init; }
    public required IReadOnlyList<TopItem> TopTracks { get; init; }
    public required IReadOnlyList<TopItem> TopArtists { get; init; }
    public required IReadOnlyList<TopItem> TopAlbums { get; init; }
    public required IReadOnlyList<Bucket> ByHour { get; init; }
    public required IReadOnlyList<Bucket> ByWeekday { get; init; }
    public required IReadOnlyList<PlayRow> RecentPlays { get; init; }
    public DateTime? GapBeforeUtc { get; init; }
}

public sealed class DashboardData(StatsQueries stats, PlayQueries plays)
{
    public const int TopLimit = 10;

    public Task<DateTime?> GetFirstPlayAtAsync(Guid userId, CancellationToken ct = default) =>
        stats.GetFirstPlayAtAsync(userId, ct);

    // Queries run one after another; the data is tiny.
    public async Task<DashboardModel> LoadAsync(Guid userId, TimeZoneInfo tz, RangeSelection range, CancellationToken ct = default)
    {
        var r = range.Range;
        var gaps = await plays.GetPossibleGapsAsync(userId, r, ct);
        return new DashboardModel
        {
            Range = range,
            Summary = await stats.GetSummaryAsync(userId, r, ct),
            TopTracks = await stats.GetTopTracksAsync(userId, r, TopLimit, ct),
            TopArtists = await stats.GetTopArtistsAsync(userId, r, TopLimit, ct),
            TopAlbums = await stats.GetTopAlbumsAsync(userId, r, TopLimit, ct),
            ByHour = await stats.GetByHourAsync(userId, r, tz, ct),
            ByWeekday = await stats.GetByWeekdayAsync(userId, r, tz, ct),
            RecentPlays = await plays.GetRecentPlaysAsync(userId, ct: ct),
            GapBeforeUtc = gaps.Count > 0 ? gaps.Max(g => g.BeforeUtc) : null,
        };
    }
}
```

Create `Components/Stats/DashboardState.cs`:

```csharp
using System.Globalization;
using SpotifyTracker.Domain;

namespace SpotifyTracker.Components.Stats;

// The dashboard's current range, view and tab, plus the links that change one of them while keeping the rest.
public sealed record DashboardState(RangeSelection Range, string View, string Tab)
{
    public const string PageView = "page";
    public const string TabsView = "tabs";
    public const string OverviewTab = "overview";
    public const string PatternsTab = "patterns";
    public const string RecentTab = "recent";

    public static string? NormalizeView(string? view) => view is PageView or TabsView ? view : null;

    public static string NormalizeTab(string? tab) => tab is PatternsTab or RecentTab ? tab : OverviewTab;

    public string Href(string? rangeKey = null, string? view = null, string? tab = null)
    {
        var query = new List<string>();
        if (rangeKey is not null)
            query.Add("range=" + rangeKey);
        else if (Range.Key == RangeSelection.CustomKey)
        {
            query.Add("from=" + Range.FromLocal.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            query.Add("to=" + Range.ToLocal.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        }
        else
            query.Add("range=" + Range.Key);

        if (view is not null) query.Add("view=" + view);

        var effectiveTab = tab ?? Tab;
        if ((view ?? View) == TabsView && effectiveTab != OverviewTab) query.Add("tab=" + effectiveTab);

        return "/dashboard?" + string.Join("&", query);
    }
}
```

In `Program.cs`, add these next to the other singletons:

```csharp
builder.Services.AddSingleton<StatsQueries>();
builder.Services.AddSingleton<DashboardData>();
```

- [ ] **Step 4: Run the tests to verify they pass**

Run the Step 2 command.
Expected: PASS (ChartMath 11, DashboardData 2, DashboardState 13). The full suite should be about 248, with 0 warnings. Report the actual number; the earlier estimate of 240 undercounted the theory rows.

- [ ] **Step 5: Commit**

```bash
git add Domain/ChartMath.cs Services/DashboardData.cs Components/Stats/DashboardState.cs Program.cs SpotifyTracker.Tests/Domain/ChartMathTests.cs SpotifyTracker.Tests/Services/DashboardDataTests.cs SpotifyTracker.Tests/Components/DashboardStateTests.cs
git commit -m "feat: add dashboard data loader, chart helpers and view state" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_01F2a57FTrQRjA9JFhk6ejcK"
```

---

### Task 6: Dashboard components and page

**Files:**
- Create in `Components/Stats/`: `RangePicker.razor`, `ViewSwitch.razor`, `SummaryTiles.razor`, `TopList.razor`, `TopLists.razor`, `ColumnChart.razor`, `PatternCharts.razor`, `RecentPlays.razor`, `GapNotice.razor`
- Rewrite: `Components/Pages/Dashboard.razor`
- Modify: `Components/_Imports.razor`, `wwwroot/app.css`
- Test: `SpotifyTracker.Tests/Web/DashboardFlowTests.cs`

**Interfaces:**
- Consumes:
  - `DashboardData`, `DashboardModel`, `DashboardState`, `ChartMath` (T5)
  - `RangeSelection` (T1)
  - `Preferences` (T3)
  - `UserContext`, `DbErrors`, `Durations` (foundation)
- Produces:
  - the `/dashboard` page
  - reusable components `SummaryTiles`, `TopList`, `ColumnChart` and `GapNotice`, which T7's preview uses

- [ ] **Step 1: Write the failing tests**

Create `SpotifyTracker.Tests/Web/DashboardFlowTests.cs`:

```csharp
using SpotifyTracker.Tests.Fixtures;

namespace SpotifyTracker.Tests.Web;

[Collection(DbCollection.Name)]
public class DashboardFlowTests(PostgresFixture pg) : AppTestBase(pg)
{
    private async Task<HttpClient> SignedInAsync(string spotifyId, string pin)
    {
        var client = NewClient();
        Assert.Equal("/dashboard", RedirectPath(await LoginAsync(client, spotifyId, pin)));
        return client;
    }

    private static string Between(string html, string start, string end)
    {
        var from = html.IndexOf(start, StringComparison.Ordinal);
        var to = html.IndexOf(end, from + start.Length, StringComparison.Ordinal);
        return html[from..to];
    }

    [Fact]
    public async Task Custom_range_shows_totals_top_lists_and_charts()
    {
        var client = await SignedInAsync("main-user", MainPin);
        var html = await TextOf(await client.GetAsync("/dashboard?from=2026-09-01&to=2026-09-30"));

        Assert.Contains("Sep 1 – Sep 30, 2026", html);
        Assert.Contains("2h 47m", html);
        Assert.Contains("<b>55</b>", html);
        var topTracks = Between(html, "Top tracks", "Top artists");
        Assert.True(topTracks.IndexOf("Full Batch Song", StringComparison.Ordinal) < topTracks.IndexOf("Feature Song", StringComparison.Ordinal));
        Assert.Contains("Peak: 5pm", html);
        Assert.Contains("Peak: Fri", html);
        Assert.Contains("Show as table", html);
        Assert.Contains("Recently played", html);
    }

    [Fact]
    public async Task Invalid_range_shows_the_notice()
    {
        var client = await SignedInAsync("main-user", MainPin);
        Assert.Contains("Invalid range, showing last 30 days", await TextOf(await client.GetAsync("/dashboard?range=bogus")));
    }

    [Fact]
    public async Task Tabs_view_shows_only_the_selected_tab_and_is_remembered()
    {
        var client = await SignedInAsync("main-user", MainPin);

        var patterns = await client.GetAsync("/dashboard?from=2026-09-01&to=2026-09-30&view=tabs&tab=patterns");
        var html = await TextOf(patterns);
        Assert.Contains("By hour of day", html);
        Assert.DoesNotContain("Top tracks", html);
        Assert.Contains("/dashboard?range=7d&tab=patterns", html); // range links keep the tab

        var next = await TextOf(await client.GetAsync("/dashboard?from=2026-09-01&to=2026-09-30"));
        Assert.Contains("Top tracks", next);          // overview tab
        Assert.DoesNotContain("By hour of day", next); // still in tabs view, from the cookie
    }

    [Fact]
    public async Task One_page_view_shows_everything()
    {
        var client = await SignedInAsync("main-user", MainPin);
        var html = await TextOf(await client.GetAsync("/dashboard?from=2026-09-01&to=2026-09-30&view=page"));
        Assert.Contains("Top tracks", html);
        Assert.Contains("By hour of day", html);
        Assert.Contains("Recently played", html);
    }

    [Fact]
    public async Task Unknown_tab_falls_back_to_overview()
    {
        var client = await SignedInAsync("main-user", MainPin);
        Assert.Contains("Top tracks", await TextOf(await client.GetAsync("/dashboard?view=tabs&tab=nope")));
    }

    [Fact]
    public async Task A_user_with_no_plays_sees_empty_states()
    {
        var client = await SignedInAsync("quiet-user", QuietPin);
        var html = await TextOf(await client.GetAsync("/dashboard?range=all"));
        Assert.Contains("No plays in this range.", html);
        Assert.Contains("No plays yet.", html);
        Assert.Contains("<b>0</b>", html);
    }

    [Fact]
    public async Task Each_person_sees_only_their_own_stats()
    {
        var client = await SignedInAsync("fresh-user", FreshPin);
        var html = await TextOf(await client.GetAsync("/dashboard?from=2026-09-01&to=2026-09-30"));
        Assert.Contains("Fresh Song", html);
        Assert.DoesNotContain("Full Batch Song", html);
    }
}
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test SpotifyTracker.Tests/SpotifyTracker.Tests.csproj --filter "FullyQualifiedName~DashboardFlowTests"`
Expected: FAIL. The current dashboard has no totals, lists or charts.

- [ ] **Step 3: Implement the components**

Append to `Components/_Imports.razor`:

```razor
@using SpotifyTracker.Components.Stats
```

Create `Components/Stats/SummaryTiles.razor`:

```razor
<div class="summary-tiles">
    <div class="card-raised tile"><b>@Durations.FormatLong(Summary.ListeningMs)</b><span>listening (approx.)</span></div>
    <div class="card-raised tile"><b>@Summary.Plays</b><span>plays</span></div>
    <div class="card-raised tile"><b>@Summary.DistinctTracks</b><span>different tracks</span></div>
</div>

@code {
    [Parameter, EditorRequired] public StatsSummary Summary { get; set; } = new();
}
```

Create `Components/Stats/TopList.razor`:

```razor
@using System.Globalization

<section class="card-raised top-list">
    <h2 class="chart-title">@Title</h2>
    @if (Items.Count == 0)
    {
        <p class="text-muted">No plays in this range.</p>
    }
    else
    {
        <ol class="top-list-items">
            @for (var i = 0; i < Items.Count; i++)
            {
                var item = Items[i];
                <li title="@Tooltip(item)">
                    <span class="top-rank">@(i + 1)</span>
                    <span class="top-name">@item.Name</span>
                    @if (item.Detail is not null)
                    {
                        <span class="top-detail">@item.Detail</span>
                    }
                    <span class="top-bar"><span style="width: @Percent(item)%"></span></span>
                    <span class="top-plays">@item.Plays</span>
                </li>
            }
        </ol>
    }
</section>

@code {
    [Parameter, EditorRequired] public string Title { get; set; } = "";
    [Parameter, EditorRequired] public IReadOnlyList<TopItem> Items { get; set; } = [];

    private int Max => Items.Count == 0 ? 0 : Items.Max(i => i.Plays);

    private string Percent(TopItem item) =>
        (ChartMath.Fraction(item.Plays, Max) * 100).ToString("0.#", CultureInfo.InvariantCulture);

    private static string Tooltip(TopItem item) =>
        $"{item.Name} · {ChartMath.PlaysText(item.Plays)} · {Durations.FormatLong(item.ListeningMs)}";
}
```

Create `Components/Stats/TopLists.razor`:

```razor
<div class="top-lists">
    <TopList Title="Top tracks" Items="Model.TopTracks" />
    <TopList Title="Top artists" Items="Model.TopArtists" />
    <TopList Title="Top albums" Items="Model.TopAlbums" />
</div>

@code {
    [Parameter, EditorRequired] public DashboardModel Model { get; set; } = default!;
}
```

Create `Components/Stats/ColumnChart.razor`:

```razor
@using System.Globalization

<figure class="card-raised column-chart">
    <figcaption class="chart-title">@Title</figcaption>
    @if (_peak is null)
    {
        <p class="text-muted">No plays in this range.</p>
    }
    else
    {
        <svg class="column-chart-svg" viewBox="0 0 @F(ViewWidth) @F(PlotHeight)" preserveAspectRatio="none" role="img" aria-label="@AriaSummary">
            @for (var i = 0; i < Buckets.Count; i++)
            {
                var bucket = Buckets[i];
                var x = i * Slot;
                var height = ChartMath.Fraction(bucket.Plays, _max) * PlotHeight;
                <g>
                    <title>@Tooltip(bucket)</title>
                    <rect class="hit" x="@F(x)" y="0" width="@F(Slot)" height="@F(PlotHeight)"></rect>
                    @if (bucket.Plays > 0)
                    {
                        <path class="bar" d="@BarPath(x + Gap / 2, PlotHeight - height, Slot - Gap, height)"></path>
                    }
                </g>
            }
            <line class="axis" x1="0" y1="@F(PlotHeight)" x2="@F(ViewWidth)" y2="@F(PlotHeight)"></line>
        </svg>
        <div class="column-chart-ticks" style="grid-template-columns: repeat(@Buckets.Count, 1fr)">
            @for (var i = 0; i < Buckets.Count; i++)
            {
                <span>@(i % TickEvery == 0 ? Label(Buckets[i].Key) : "")</span>
            }
        </div>
        <p class="chart-peak">Peak: @Label(Buckets[_peak.Value].Key)</p>
        <details>
            <summary>Show as table</summary>
            <table class="table table-sm">
                <thead><tr><th>@KeyHeader</th><th>Plays</th><th>Listening</th></tr></thead>
                <tbody>
                    @foreach (var bucket in Buckets)
                    {
                        <tr><td>@Label(bucket.Key)</td><td>@bucket.Plays</td><td>@Durations.FormatLong(bucket.ListeningMs)</td></tr>
                    }
                </tbody>
            </table>
        </details>
    }
</figure>

@code {
    private const double Slot = 10, Gap = 2, PlotHeight = 60, Radius = 2;

    [Parameter, EditorRequired] public string Title { get; set; } = "";
    [Parameter, EditorRequired] public string KeyHeader { get; set; } = "";
    [Parameter, EditorRequired] public IReadOnlyList<Bucket> Buckets { get; set; } = [];
    [Parameter, EditorRequired] public Func<int, string> Label { get; set; } = key => key.ToString(CultureInfo.InvariantCulture);
    [Parameter] public int TickEvery { get; set; } = 1;

    private int? _peak;
    private int _max;

    private double ViewWidth => Buckets.Count * Slot;

    protected override void OnParametersSet()
    {
        _peak = ChartMath.PeakIndex(Buckets);
        _max = Buckets.Count == 0 ? 0 : Buckets.Max(b => b.Plays);
    }

    private string AriaSummary => _peak is { } p
        ? $"{Title}: most listening at {Label(Buckets[p].Key)} ({ChartMath.PlaysText(Buckets[p].Plays)}), {ChartMath.PlaysText(Buckets.Sum(b => b.Plays))} in total"
        : Title;

    private string Tooltip(Bucket bucket) =>
        $"{Label(bucket.Key)} · {ChartMath.PlaysText(bucket.Plays)} · {Durations.FormatLong(bucket.ListeningMs)}";

    private static string F(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    // A column anchored to the baseline with only its top (data-end) corners rounded.
    private static string BarPath(double x, double y, double width, double height)
    {
        var r = Math.Min(Radius, Math.Min(width / 2, height));
        return $"M{F(x)},{F(y + height)} V{F(y + r)} Q{F(x)},{F(y)} {F(x + r)},{F(y)} " +
               $"H{F(x + width - r)} Q{F(x + width)},{F(y)} {F(x + width)},{F(y + r)} V{F(y + height)} Z";
    }
}
```

Create `Components/Stats/PatternCharts.razor`:

```razor
<div class="pattern-charts">
    <ColumnChart Title="By hour of day" KeyHeader="Hour" Buckets="Model.ByHour" Label="ChartMath.HourLabel" TickEvery="6" />
    <ColumnChart Title="By day of week" KeyHeader="Day" Buckets="Model.ByWeekday" Label="ChartMath.WeekdayLabel" />
</div>

@code {
    [Parameter, EditorRequired] public DashboardModel Model { get; set; } = default!;
}
```

Create `Components/Stats/GapNotice.razor`:

```razor
@using System.Globalization

<div class="alert alert-warning gap-notice" role="status">
    <span aria-hidden="true">⚠</span>
    Some plays before @BeforeLocal.ToString("MMM d, h:mm tt", CultureInfo.InvariantCulture) may be missing (Spotify only keeps the last 50).
</div>

@code {
    [Parameter, EditorRequired] public DateTime BeforeLocal { get; set; }
}
```

Create `Components/Stats/RecentPlays.razor`:

```razor
@using System.Globalization

<section class="recent-plays">
    <h2 class="chart-title">Recently played</h2>
    @if (Plays.Count == 0)
    {
        <p>No plays yet.</p>
    }
    else
    {
        <table class="table">
            <thead>
                <tr><th>Song</th><th>Artist</th><th>Album</th><th>Length</th><th>Played</th></tr>
            </thead>
            <tbody>
                @foreach (var play in Plays)
                {
                    <tr>
                        <td>@play.Track</td>
                        <td>@(play.Artist ?? "—")</td>
                        <td>@(play.Album ?? "—")</td>
                        <td>@Durations.FormatTrack(play.DurationMs)</td>
                        <td>@FormatLocal(play.PlayedAtUtc)</td>
                    </tr>
                }
            </tbody>
        </table>
    }
</section>

@code {
    [Parameter, EditorRequired] public IReadOnlyList<PlayRow> Plays { get; set; } = [];
    [Parameter, EditorRequired] public Func<DateTime, DateTime> ToLocal { get; set; } = default!;

    private string FormatLocal(DateTime utc) =>
        ToLocal(utc).ToString("MMM d, h:mm tt", CultureInfo.InvariantCulture);
}
```

Create `Components/Stats/RangePicker.razor`:

```razor
@using System.Globalization

<div class="range-picker">
    <nav class="chips" aria-label="Time range">
        @foreach (var (key, label) in RangeSelection.Presets)
        {
            <a class="chip @(State.Range.Key == key ? "active" : "")" href="@State.Href(rangeKey: key)"
               aria-current="@(State.Range.Key == key ? "page" : null)">@label</a>
        }
    </nav>
    <form method="get" action="/dashboard" class="range-custom">
        <input type="date" name="from" value="@Date(State.Range.FromLocal)" aria-label="From" class="form-control form-control-sm" />
        <span>–</span>
        <input type="date" name="to" value="@Date(State.Range.ToLocal)" aria-label="To" class="form-control form-control-sm" />
        @if (State.View == DashboardState.TabsView && State.Tab != DashboardState.OverviewTab)
        {
            <input type="hidden" name="tab" value="@State.Tab" />
        }
        <button type="submit" class="btn btn-sm btn-outline-primary">Apply</button>
    </form>
</div>

@code {
    [Parameter, EditorRequired] public DashboardState State { get; set; } = default!;

    private static string Date(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
```

Create `Components/Stats/ViewSwitch.razor`:

```razor
<nav class="chips view-switch" aria-label="Layout">
    <a class="chip @(State.View == DashboardState.PageView ? "active" : "")" href="@State.Href(view: DashboardState.PageView)">One page</a>
    <a class="chip @(State.View == DashboardState.TabsView ? "active" : "")" href="@State.Href(view: DashboardState.TabsView)">Tabs</a>
</nav>

@code {
    [Parameter, EditorRequired] public DashboardState State { get; set; } = default!;
}
```

- [ ] **Step 4: Rewrite the page**

Replace the whole of `Components/Pages/Dashboard.razor` with:

```razor
@page "/dashboard"
@attribute [StreamRendering]
@using System.Globalization
@using SpotifyTracker.Data
@inject UserContext UserContext
@inject DashboardData Data
@inject ILogger<Dashboard> Logger

<PageTitle>Dashboard</PageTitle>

<h1>Your listening</h1>

@if (_state == LoadState.Loading)
{
    <p>Loading…</p>
}
else if (_state == LoadState.NoUser)
{
    <p class="text-warning">No Spotify user found in the database. Has the poller run?</p>
}
else if (_state == LoadState.Unavailable)
{
    <p class="text-danger">Can't reach the database right now. Try reloading.</p>
}
else
{
    var model = _model!;
    var ui = _ui!;

    <div class="stats-toolbar">
        <RangePicker State="ui" />
        <ViewSwitch State="ui" />
    </div>

    if (model.Range.Notice is { } notice)
    {
        <p class="text-warning range-notice">@notice</p>
    }

    <p class="text-muted">@model.Range.Label · Last synced: @(UserContext.User.LastPolledAt is { } polled ? FormatLocal(polled) : "never")</p>

    if (model.GapBeforeUtc is { } gap)
    {
        <GapNotice BeforeLocal="UserContext.ToLocal(gap)" />
    }

    <SummaryTiles Summary="model.Summary" />

    if (ui.View == DashboardState.TabsView)
    {
        <nav class="stats-tabs" aria-label="Dashboard sections">
            <a class="@TabClass(DashboardState.OverviewTab)" href="@ui.Href(tab: DashboardState.OverviewTab)">Overview</a>
            <a class="@TabClass(DashboardState.PatternsTab)" href="@ui.Href(tab: DashboardState.PatternsTab)">Patterns</a>
            <a class="@TabClass(DashboardState.RecentTab)" href="@ui.Href(tab: DashboardState.RecentTab)">Recent</a>
        </nav>

        if (ui.Tab == DashboardState.PatternsTab)
        {
            <PatternCharts Model="model" />
        }
        else if (ui.Tab == DashboardState.RecentTab)
        {
            <RecentPlays Plays="model.RecentPlays" ToLocal="UserContext.ToLocal" />
        }
        else
        {
            <TopLists Model="model" />
        }
    }
    else
    {
        <TopLists Model="model" />
        <PatternCharts Model="model" />
        <RecentPlays Plays="model.RecentPlays" ToLocal="UserContext.ToLocal" />
    }
}

@code {
    private enum LoadState { Loading, NoUser, Unavailable, Ready }

    [SupplyParameterFromQuery(Name = "range")] public string? RangeKey { get; set; }
    [SupplyParameterFromQuery] public string? From { get; set; }
    [SupplyParameterFromQuery] public string? To { get; set; }
    [SupplyParameterFromQuery] public string? View { get; set; }
    [SupplyParameterFromQuery] public string? Tab { get; set; }
    [CascadingParameter] public HttpContext HttpContext { get; set; } = default!;

    private LoadState _state = LoadState.Loading;
    private DashboardModel? _model;
    private DashboardState? _ui;

    protected override async Task OnInitializedAsync()
    {
        // Set the view cookie before the first await: the page streams, so headers go out once rendering starts.
        var view = DashboardState.NormalizeView(View);
        if (view is not null)
            HttpContext.Response.Cookies.Append(Preferences.ViewCookie, view, Preferences.CookieOptions());
        view ??= DashboardState.NormalizeView(HttpContext.Request.Cookies[Preferences.ViewCookie]) ?? DashboardState.PageView;
        var tab = DashboardState.NormalizeTab(Tab);

        try
        {
            var user = await UserContext.EnsureLoadedAsync();
            var firstPlay = await Data.GetFirstPlayAtAsync(user.Id);
            var range = RangeSelection.Parse(RangeKey, From, To, UserContext.TimeZone, DateTime.UtcNow, firstPlay);
            _model = await Data.LoadAsync(user.Id, UserContext.TimeZone, range);
            _ui = new DashboardState(range, view, tab);
            _state = LoadState.Ready;
        }
        catch (NoUserException)
        {
            _state = LoadState.NoUser;
        }
        catch (Exception ex) when (DbErrors.IsUnavailable(ex))
        {
            Logger.LogError(ex, "Database unavailable while loading the dashboard");
            _state = LoadState.Unavailable;
        }
        // Anything else (including Postgres errors about the query) goes to the /Error page.
    }

    private string TabClass(string tab) => _ui!.Tab == tab ? "chip active" : "chip";

    private string FormatLocal(DateTime utc) =>
        UserContext.ToLocal(utc).ToString("MMM d, h:mm tt", CultureInfo.InvariantCulture);
}
```

Inside the `else { … }` block, the nested `if` statements correctly have no `@`. If `RangeSelection`, `DashboardModel` or `PlayRow` don't resolve in the `Stats` components, the namespaces `SpotifyTracker.Domain`, `SpotifyTracker.Services` and `SpotifyTracker.Models` are already in `_Imports.razor` from the foundation. Check them, but don't add duplicates.

- [ ] **Step 5: Add the dashboard styles**

Append to `wwwroot/app.css`:

```css
/* Dashboard (Components/Stats). Colors come only from theme variables. */
.stats-toolbar { display: flex; flex-wrap: wrap; gap: 0.75rem 1.5rem; align-items: center; justify-content: space-between; margin-bottom: 0.5rem; }
.range-picker { display: flex; flex-wrap: wrap; gap: 0.5rem; align-items: center; }
.range-custom { display: inline-flex; gap: 0.25rem; align-items: center; }
.range-custom input[type=date] { width: auto; }
.chips { display: flex; flex-wrap: wrap; gap: 0.25rem; }
.chip { display: inline-block; padding: 0.15rem 0.6rem; border: 1px solid var(--border); border-radius: 999px; color: var(--text-muted); text-decoration: none; }
.chip.active { border-color: var(--accent); color: var(--text); font-weight: 600; }
.stats-tabs { display: flex; gap: 0.25rem; margin: 1rem 0 0.5rem; }
.summary-tiles { display: grid; grid-template-columns: repeat(auto-fit, minmax(9rem, 1fr)); gap: 0.75rem; margin: 0.75rem 0; }
.tile b { display: block; font-size: 1.5rem; }
.tile span { color: var(--text-muted); }
.top-lists, .pattern-charts { display: grid; grid-template-columns: repeat(auto-fit, minmax(16rem, 1fr)); gap: 0.75rem; margin: 0.75rem 0; }
.chart-title { font-size: 1rem; font-weight: 600; margin-bottom: 0.5rem; }
.top-list-items { list-style: none; margin: 0; padding: 0; }
.top-list-items li { display: grid; grid-template-columns: 1.5rem 1fr auto; column-gap: 0.5rem; padding: 0.2rem 0; }
.top-rank { grid-row: span 3; color: var(--text-muted); }
.top-name { overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
.top-detail { grid-column: 2; color: var(--text-muted); font-size: 0.85em; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
.top-plays { grid-column: 3; grid-row: 1; color: var(--text-muted); }
.top-bar { grid-column: 2; display: block; height: 6px; }
.top-bar > span { display: block; height: 100%; background: var(--chart-bar); border-radius: 0 3px 3px 0; }
.column-chart { margin: 0; }
.column-chart-svg { display: block; width: 100%; height: 8rem; }
.column-chart-svg .bar { fill: var(--chart-bar); }
.column-chart-svg .hit { fill: transparent; }
.column-chart-svg g:hover .hit { fill: var(--border); fill-opacity: 0.35; }
.column-chart-svg .axis { stroke: var(--border); stroke-width: 1; vector-effect: non-scaling-stroke; }
.column-chart-ticks { display: grid; color: var(--text-muted); font-size: 0.75rem; }
.column-chart-ticks span { white-space: nowrap; }
.chart-peak { color: var(--text-muted); margin: 0.25rem 0; }
.recent-plays { margin-top: 1rem; }
```

- [ ] **Step 6: Run the tests to verify they pass**

Run: `dotnet test SpotifyTracker.Tests/SpotifyTracker.Tests.csproj`
Expected: PASS. That covers the 7 new `DashboardFlowTests` and all earlier tests, including `ProfileFlowTests`: "Signed in as", "Feature Song" from recently played, `<td>—</td>`, and "No plays yet.". There should be 0 warnings, and the guard test must pass.

- [ ] **Step 7: Commit**

```bash
git add Components/ wwwroot/app.css SpotifyTracker.Tests/Web/DashboardFlowTests.cs
git commit -m "feat: stats dashboard with top lists, listening patterns and two views" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_01F2a57FTrQRjA9JFhk6ejcK"
```

---

### Task 7: Theme playground

**Files:**
- Create: `Themes/ThemePlayground.cs`, `Components/Pages/ThemeTry.razor`, `wwwroot/js/theme-try.js`
- Modify: `Components/App.razor` (load the script), `wwwroot/app.css`
- Test: `SpotifyTracker.Tests/Themes/ThemePlaygroundTests.cs`, `SpotifyTracker.Tests/Web/ThemeTryFlowTests.cs`

**Interfaces:**
- Consumes:
  - `Theme`, `ThemeColors`, `ThemeValidator.IsHex`, `ThemeCatalog`, `ThemeCss.Variables`, `Preferences` (T3)
  - `SummaryTiles`, `TopList`, `ColumnChart`, `GapNotice` (T6)
  - `StatsSummary`, `TopItem`, `Bucket` (T2), `ChartMath` (T5)
- Produces:
  - `ThemePlayground`:
    - `static string QueryKey(string colorName)` (lowercase)
    - `static string DeriveId(string name)`
    - `static Theme Build(Func<string, string?> query, Theme current)`
    - `static string ToJson(Theme)`
  - the `/themes/try` page

- [ ] **Step 1: Write the failing tests**

Create `SpotifyTracker.Tests/Themes/ThemePlaygroundTests.cs`:

```csharp
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using SpotifyTracker.Themes;

namespace SpotifyTracker.Tests.Themes;

public class ThemePlaygroundTests
{
    private static Func<string, string?> Query(Dictionary<string, string> values) =>
        key => values.TryGetValue(key, out var v) ? v : null;

    [Theory]
    [InlineData("Night Owl", "night-owl")]
    [InlineData("  Café ☕ Latte!! ", "caf-latte")]
    [InlineData("!!!", "my-theme")]
    [InlineData("A very long theme name that keeps going on", "a-very-long-theme-name-that-keeps-going-")]
    public void Ids_are_derived_from_names(string name, string id) => Assert.Equal(id, ThemePlayground.DeriveId(name));

    [Fact]
    public void Valid_query_colors_are_used_and_others_fall_back_to_the_current_theme()
    {
        var theme = ThemePlayground.Build(Query(new() { ["surface"] = "#000000", ["text"] = "javascript:alert(1)" }), ThemeCatalog.BuiltIn);
        Assert.Equal("#000000", theme.Colors.Surface);
        Assert.Equal(ThemeCatalog.BuiltIn.Colors.Text, theme.Colors.Text);
    }

    [Fact]
    public void Name_defaults_and_dark_follows_the_query_or_the_current_theme()
    {
        var unnamed = ThemePlayground.Build(Query(new()), ThemeCatalog.BuiltIn);
        Assert.Equal("My theme", unnamed.Name);
        Assert.Equal("my-theme", unnamed.Id);
        Assert.True(unnamed.Dark);

        var light = ThemePlayground.Build(Query(new() { ["name"] = "Night Owl", ["dark"] = "false" }), ThemeCatalog.BuiltIn);
        Assert.Equal(("Night Owl", "night-owl", false), (light.Name, light.Id, light.Dark));
    }

    [Fact]
    public void Json_output_loads_back_through_the_real_theme_catalog()
    {
        var theme = ThemePlayground.Build(Query(new() { ["name"] = "Night Owl", ["surface"] = "#000000" }), ThemeCatalog.BuiltIn);
        var json = $$"""{ "Themes": { "Default": "night-owl", "List": [ {{ThemePlayground.ToJson(theme)}} ] } }""";

        var config = new ConfigurationBuilder().AddJsonStream(new MemoryStream(System.Text.Encoding.UTF8.GetBytes(json))).Build();
        var catalog = new ThemeCatalog(config, NullLogger<ThemeCatalog>.Instance);

        Assert.Equal("night-owl", catalog.Default.Id);
        Assert.Equal("#000000", catalog.Default.Colors.Surface);
    }
}
```

Create `SpotifyTracker.Tests/Web/ThemeTryFlowTests.cs`:

```csharp
using SpotifyTracker.Tests.Fixtures;

namespace SpotifyTracker.Tests.Web;

[Collection(DbCollection.Name)]
public class ThemeTryFlowTests(PostgresFixture pg) : AppTestBase(pg)
{
    private async Task<HttpClient> SignedInAsync()
    {
        var client = NewClient();
        Assert.Equal("/dashboard", RedirectPath(await LoginAsync(client, "main-user", MainPin)));
        return client;
    }

    [Fact]
    public async Task Playground_requires_sign_in() =>
        Assert.StartsWith("/profiles", RedirectPath(await NewClient().GetAsync("/themes/try")));

    [Fact]
    public async Task Query_colors_drive_the_preview_and_the_json()
    {
        var client = await SignedInAsync();
        var response = await client.GetAsync("/themes/try?surface=%23000000&name=Night%20Owl");
        var raw = await response.Content.ReadAsStringAsync();
        Assert.Contains("--surface:#000000", raw);

        var text = await TextOf(response);
        Assert.Contains("\"Surface\": \"#000000\"", text);
        Assert.Contains("\"Id\": \"night-owl\"", text);
    }

    [Fact]
    public async Task Non_hex_values_never_reach_the_style()
    {
        var client = await SignedInAsync();
        var raw = await (await client.GetAsync("/themes/try?surface=javascript:alert(1)")).Content.ReadAsStringAsync();
        // The query string itself appears in the theme picker's returnUrl; only the style value matters here.
        Assert.DoesNotContain("--surface:javascript", raw);
        Assert.Contains("--surface:#1e1e2e", raw);
        Assert.DoesNotContain("\"Surface\": \"javascript", await TextOf(await client.GetAsync("/themes/try?surface=javascript:alert(1)")));
    }

    [Fact]
    public async Task Playground_shows_the_sample_dashboard_pieces()
    {
        var client = await SignedInAsync();
        var html = await TextOf(await client.GetAsync("/themes/try"));
        Assert.Contains("Top tracks", html);
        Assert.Contains("Peak:", html);
        Assert.Contains("Wrong PIN.", html);
        Assert.Contains("Send this to the owner", html);
    }
}
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test SpotifyTracker.Tests/SpotifyTracker.Tests.csproj --filter "FullyQualifiedName~ThemePlayground|FullyQualifiedName~ThemeTryFlowTests"`
Expected: the build FAILS, because `ThemePlayground` doesn't exist.

- [ ] **Step 3: Implement**

Create `Themes/ThemePlayground.cs`:

```csharp
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace SpotifyTracker.Themes;

// Backs /themes/try: builds a preview theme from the query string (only strict #rrggbb values are taken) and
// renders it as a themes.json "List" entry. Nothing is ever stored.
public static partial class ThemePlayground
{
    public const string DefaultName = "My theme";

    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static string QueryKey(string colorName) => colorName.ToLowerInvariant();

    // Matches theme-try.js: lowercase, runs of non [a-z0-9] become '-', trim '-', at most 40 characters.
    public static string DeriveId(string name)
    {
        var id = NonIdChars().Replace(name.ToLowerInvariant(), "-").Trim('-');
        if (id.Length > 40) id = id[..40];
        return id.Length == 0 ? "my-theme" : id;
    }

    public static Theme Build(Func<string, string?> query, Theme current)
    {
        var rawName = query("name")?.Trim();
        var name = string.IsNullOrEmpty(rawName) ? DefaultName : rawName;
        if (name.Length > 40) name = name[..40];

        var dark = query("dark") switch { "true" => true, "false" => false, _ => current.Dark };
        var c = current.Colors;

        string Pick(string colorName, string fallback) =>
            query(QueryKey(colorName)) is { } value && ThemeValidator.IsHex(value) ? value.ToLowerInvariant() : fallback.ToLowerInvariant();

        return new Theme
        {
            Id = DeriveId(name),
            Name = name,
            Dark = dark,
            Colors = new ThemeColors
            {
                Surface = Pick(nameof(ThemeColors.Surface), c.Surface),
                SurfaceRaised = Pick(nameof(ThemeColors.SurfaceRaised), c.SurfaceRaised),
                Border = Pick(nameof(ThemeColors.Border), c.Border),
                Text = Pick(nameof(ThemeColors.Text), c.Text),
                TextMuted = Pick(nameof(ThemeColors.TextMuted), c.TextMuted),
                Accent = Pick(nameof(ThemeColors.Accent), c.Accent),
                ChartBar = Pick(nameof(ThemeColors.ChartBar), c.ChartBar),
                Warning = Pick(nameof(ThemeColors.Warning), c.Warning),
                Danger = Pick(nameof(ThemeColors.Danger), c.Danger),
            },
        };
    }

    public static string ToJson(Theme theme) => JsonSerializer.Serialize(new
    {
        theme.Id,
        theme.Name,
        theme.Dark,
        Colors = new
        {
            theme.Colors.Surface, theme.Colors.SurfaceRaised, theme.Colors.Border,
            theme.Colors.Text, theme.Colors.TextMuted, theme.Colors.Accent,
            theme.Colors.ChartBar, theme.Colors.Warning, theme.Colors.Danger,
        },
    }, Json);

    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex NonIdChars();
}
```

Note the `"  Café ☕ Latte!! "` test case: `ToLowerInvariant` gives `"  café ☕ latte!! "`; `é`, `☕` and the spaces are non-`[a-z0-9]` runs, so the result is `-caf-latte-`, trimmed to `caf-latte`. JS's `toLowerCase` and the same regex give the same result.

Create `Components/Pages/ThemeTry.razor`:

```razor
@page "/themes/try"
@inject ThemeCatalog Themes

<PageTitle>Try a theme</PageTitle>

<h1>Try a theme</h1>
<p class="text-muted">
    Pick colors and watch the preview. Nothing is saved: reloading starts again from your current theme.
    When you like it, copy the JSON below. Send this to the owner to add it to themes.json.
</p>

<div class="theme-try">
    <form id="theme-try" method="get" action="/themes/try" class="card-raised theme-try-form">
        <label class="theme-try-field">Name
            <input name="name" value="@_theme.Name" maxlength="40" class="form-control form-control-sm" />
        </label>
        <label class="theme-try-field">Type
            <select name="dark" class="form-select form-select-sm">
                <option value="true" selected="@_theme.Dark">Dark</option>
                <option value="false" selected="@(!_theme.Dark)">Light</option>
            </select>
        </label>
        @foreach (var (token, value) in _theme.Colors.All())
        {
            <div class="theme-try-color">
                <label for="color-@token">@token</label>
                <input id="color-@token" type="color" name="@ThemePlayground.QueryKey(token)" value="@value" data-token="@token" />
                <input type="text" value="@value" data-hex-for="@token" maxlength="7" class="form-control form-control-sm" aria-label="@token hex value" />
            </div>
        }
        <button type="submit" class="btn btn-primary btn-sm">Preview</button>
    </form>

    <div id="theme-preview" class="theme-preview" style="@ThemeCss.Variables(_theme)">
        <SummaryTiles Summary="SampleSummary" />
        <TopList Title="Top tracks" Items="SampleTracks" />
        <ColumnChart Title="By hour of day" KeyHeader="Hour" Buckets="SampleHours" Label="ChartMath.HourLabel" TickEvery="6" />
        <GapNotice BeforeLocal="new DateTime(2026, 9, 1, 17, 0, 0)" />
        <p class="text-danger">Wrong PIN.</p>
        <p><a href="/themes/try">A link</a> and some <span class="text-muted">muted text</span>.</p>
    </div>
</div>

<h2 class="chart-title mt-3">Theme JSON</h2>
<textarea id="theme-json" class="form-control theme-json" rows="18" readonly>@ThemePlayground.ToJson(_theme)</textarea>
<button id="theme-copy" type="button" class="btn btn-outline-primary btn-sm mt-2">Copy</button>

@code {
    [CascadingParameter] public HttpContext HttpContext { get; set; } = default!;

    private Theme _theme = ThemeCatalog.BuiltIn;

    private static readonly StatsSummary SampleSummary = new() { Plays = 812, DistinctTracks = 214, DistinctArtists = 97, ListeningMs = 148_320_000 };

    private static readonly IReadOnlyList<TopItem> SampleTracks =
    [
        new() { Id = "a", Name = "New York City Cops", Detail = "The Strokes", Plays = 23, ListeningMs = 4_853_000 },
        new() { Id = "b", Name = "Love Natural", Detail = "Crystal Fighters", Plays = 18, ListeningMs = 3_582_000 },
        new() { Id = "c", Name = "Still into You", Detail = "Paramore", Plays = 14, ListeningMs = 3_024_000 },
    ];

    private static readonly IReadOnlyList<Bucket> SampleHours =
        new[] { 20, 10, 4, 2, 1, 1, 3, 12, 30, 42, 38, 35, 40, 44, 52, 58, 61, 66, 72, 85, 100, 92, 70, 41 }
            .Select((plays, hour) => new Bucket { Key = hour, Plays = plays, ListeningMs = plays * 200_000L })
            .ToList();

    protected override void OnInitialized()
    {
        var current = Themes.Resolve(HttpContext.Request.Cookies[Preferences.ThemeCookie]);
        var query = HttpContext.Request.Query;
        _theme = ThemePlayground.Build(key => query.TryGetValue(key, out var value) ? value.ToString() : null, current);
    }
}
```

Create `wwwroot/js/theme-try.js`:

```js
// Live preview for /themes/try. Uses document-level event delegation so it keeps working after Blazor's
// enhanced navigation swaps pages in. Only strict #rrggbb values are ever applied. Nothing is stored.
(() => {
  const hex = /^#[0-9a-fA-F]{6}$/;
  const cssName = token => '--' + token.replace(/([a-z])([A-Z])/g, '$1-$2').toLowerCase();

  function refresh(form) {
    const preview = document.getElementById('theme-preview');
    const output = document.getElementById('theme-json');
    if (!preview || !output) return;

    const colors = {};
    for (const input of form.querySelectorAll('input[type=color][data-token]')) {
      if (!hex.test(input.value)) continue;
      preview.style.setProperty(cssName(input.dataset.token), input.value);
      colors[input.dataset.token] = input.value.toLowerCase();
    }

    const dark = form.elements.namedItem('dark').value === 'true';
    preview.style.setProperty('color-scheme', dark ? 'dark' : 'light');

    const name = (form.elements.namedItem('name').value.trim() || 'My theme').slice(0, 40);
    const id = name.toLowerCase().replace(/[^a-z0-9]+/g, '-').replace(/^-+|-+$/g, '').slice(0, 40) || 'my-theme';
    output.value = JSON.stringify({ Id: id, Name: name, Dark: dark, Colors: colors }, null, 2);
  }

  document.addEventListener('input', event => {
    const form = event.target.closest && event.target.closest('#theme-try');
    if (!form) return;

    const hexFor = event.target.dataset.hexFor;
    if (hexFor) {
      if (!hex.test(event.target.value)) return;
      const picker = form.querySelector(`input[type=color][data-token="${hexFor}"]`);
      if (picker) picker.value = event.target.value;
    } else if (event.target.type === 'color') {
      const text = form.querySelector(`input[data-hex-for="${event.target.dataset.token}"]`);
      if (text) text.value = event.target.value;
    }
    refresh(form);
  });

  document.addEventListener('change', event => {
    const form = event.target.closest && event.target.closest('#theme-try');
    if (form) refresh(form);
  });

  document.addEventListener('click', event => {
    if (event.target.id !== 'theme-copy') return;
    const output = document.getElementById('theme-json');
    if (output && navigator.clipboard) navigator.clipboard.writeText(output.value);
  });
})();
```

Server and client JSON differ slightly in key order and spacing. Both are valid `List` entries, and the round-trip test covers the server form.

In `Components/App.razor`, add this directly before the `blazor.web.js` script tag:

```razor
    <script src="@Assets["js/theme-try.js"]" defer></script>
```

Append to `wwwroot/app.css`:

```css
/* Theme playground */
.theme-try { display: grid; grid-template-columns: repeat(auto-fit, minmax(18rem, 1fr)); gap: 1rem; align-items: start; }
.theme-try-form { display: grid; gap: 0.5rem; }
.theme-try-field { display: grid; gap: 0.25rem; }
.theme-try-color { display: grid; grid-template-columns: 7rem 2.5rem 1fr; gap: 0.5rem; align-items: center; }
.theme-try-color input[type=color] { width: 2.5rem; height: 2rem; padding: 0; border: 1px solid var(--border); background: none; }
.theme-preview { display: grid; gap: 0.75rem; padding: 1rem; border-radius: 8px; background: var(--surface); color: var(--text); border: 1px solid var(--border); }
.theme-json { font-family: ui-monospace, SFMono-Regular, Menlo, monospace; font-size: 0.85rem; }
```

- [ ] **Step 4: Run the tests to verify they pass**

Run: `dotnet test SpotifyTracker.Tests/SpotifyTracker.Tests.csproj`
Expected: PASS (7 playground unit + 4 e2e new). The full suite should be about 259, with 0 warnings. The guard test only scans `.cs` and `.razor` files, so the regexes in the `.js` file don't affect it.

- [ ] **Step 5: Commit**

```bash
git add Themes/ThemePlayground.cs Components/Pages/ThemeTry.razor Components/App.razor wwwroot/js/theme-try.js wwwroot/app.css SpotifyTracker.Tests/Themes/ThemePlaygroundTests.cs SpotifyTracker.Tests/Web/ThemeTryFlowTests.cs
git commit -m "feat: add a theme playground with live preview and copyable theme JSON" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_01F2a57FTrQRjA9JFhk6ejcK"
```

---

### Task 8: Verify against the real database (controller, no code)

- [ ] **Step 1: Start the app with a temporary profile PIN**

Set the PIN through an environment variable only, so nothing is persisted. Use a `spotify_id` from `dotnet run -- list-users`. Set `ASPNETCORE_ENVIRONMENT=Development` and run on port 5199. Stop it afterwards with `fuser -k 5199/tcp`.

- [ ] **Step 2: Walk through it with curl and a cookie jar**
1. Sign in.
2. `GET /dashboard?range=all` → totals, three top lists, both charts with "Peak:", and recently played. Check that the top artist's play count matches this SQL against the real DB (read-only role): `count(*)` of plays per primary artist for that user.
3. `GET /dashboard?view=tabs&tab=patterns` → charts only, and the `stv-view` cookie is set.
4. `POST /theme` with `id=catppuccin-latte` → the next page carries `--surface:#eff1f5`.
5. `GET /themes/try?surface=%23000000` → the preview style contains `--surface:#000000`.

- [ ] **Step 3: Record the results.** Nothing to commit unless a step needed a fix.
