# Foundation Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Replace the stale EF scaffolding and the buggy `PlayHistoryService` with a read-only Dapper data layer, correct timezone handling and a `refresh_token`-proof test setup, then rebuild `/dashboard` on top of it.

**Architecture:** Query classes hold `const` SQL strings and run them through a thin `Db` wrapper (Dapper over the existing `NpgsqlDataSource`), returning small immutable records. A scoped `UserContext` resolves the single user and their `TimeZoneInfo`. `TimeRange` turns local dates into UTC bounds. Integration tests run every query as a `spotifystats` role, in a Testcontainers `postgres:17`, with the column-level grant applied.

**Tech Stack:** .NET 10, Blazor Web App (static SSR for `/dashboard`), Npgsql 10 (`Npgsql.DependencyInjection` 10.0.3), Dapper 2.1.89, xUnit 2.9.3, Testcontainers.PostgreSql 4.15.0, Docker.

**Spec:** `docs/superpowers/specs/2026-10-02-foundation-design.md`

## Global Constraints

- App code (everything outside `SpotifyTracker.Tests/`) never contains `refresh_token`, `RefreshToken`, `SELECT *`, `.ToLocalTime(` or `DateTime.Now`. The guard test in Task 6 enforces this.
- Every query selects explicit columns, filters `user_id = @userId` (except the user lookup), and filters time on raw UTC `played_at` with half-open bounds `played_at >= @startUtc AND played_at < @endUtc`.
- "Primary artist" = `track_artists.position = 0`.
- Timestamps from the DB are `DateTime` with `Kind = Utc`. Every method that takes a UTC `DateTime` rejects other kinds with `ArgumentException`.
- Display conversion uses `UserContext.ToLocal(utc)` only.
- The connection string key is `ConnectionStrings:Listening` (user secrets). No password in any tracked file.
- Timezone fallback: `America/Los_Angeles`.
- Possible-gap threshold: a poll batch (same `inserted_at`) of **50** or more plays.
- Recent-plays limit: default **50**, clamped to **1–500**.
- Every commit message ends with these two trailer lines:
  ```
  Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
  Claude-Session: https://claude.ai/code/session_01F2a57FTrQRjA9JFhk6ejcK
  ```
- Run tests with `dotnet test SpotifyTracker.Tests/SpotifyTracker.Tests.csproj` from the repo root. Docker must be reachable (your user is in the `docker` group).

## Deviations from the spec (decided while planning)

1. **Dapper mapping uses explicit `AS PascalCase` column aliases** instead of the global `DefaultTypeMap.MatchNamesWithUnderscores` switch. The mapping is visible in each query, and there's no static global state.
2. **The primary artist is picked with `LEFT JOIN LATERAL (... LIMIT 1)`** instead of a plain join. The schema allows two `position = 0` rows for one track, and a plain join (like `play_detail`'s) would duplicate that play.
3. **Postgres error responses are not reported as "can't reach the database".** `PostgresException` is a subclass of `NpgsqlException`, and it means the SQL or the permissions are wrong, which is a bug. Those go to the `/Error` page. `DbErrors.IsUnavailable` decides which is which.
4. **`/dashboard` is static SSR** (the app has no global render mode, and the page doesn't set one), so `UserContext`'s scope is one HTTP request rather than one circuit. Nothing else changes.
5. **The guard test also bans `.ToLocalTime(` and `DateTime.Now`**, enforcing spec timezone rule 3.
6. **No `.sln`/`.slnx`.** With one next to `SpotifyTracker.csproj`, a plain `dotnet build` in the root fails with "multiple project files". Tests are run by project path.

## Review Focus

These failure modes are implied by the spec but not covered by its listed tests. Each is pinned by a test in the task named.

1. **The server process's timezone isn't the user's** (e.g. UTC in a container). Times must still render in `users.timezone`. Pinned in Task 5 (`ConvertToLocal` with `Asia/Tokyo`) and Task 6 (guard bans `.ToLocalTime(`/`DateTime.Now`).
2. **A Postgres error response** (permission denied, undefined column after a poller migration) must go to the error page and be logged, not show "can't reach the database". Pinned in Task 6 (`DbErrorsTests`).
3. **A track with two `position = 0` artists** must still give exactly one row per play. Pinned in Task 4 (`Duo` seed track).
4. **A track with no `position = 0` artist** must still appear, with `Artist = null`, rendered as "—". Pinned in Task 4 (`No Primary` seed track).
5. **A user with no plays** gets an empty list, and the page shows "No plays yet." without crashing. Pinned in Task 4 (unknown user ID) and Task 6 (markup).

## File Structure

```
SpotifyTracker.csproj                 (modify) exclude test dir; +Dapper; −EF packages
Program.cs                            (rewrite) DI wiring, ConnectionStrings:Listening
appsettings.Development.json          (modify) drop ConnectionStrings
Data/Db.cs                            (create) Dapper helpers over NpgsqlDataSource
Data/DbErrors.cs                      (create) outage vs. bug classification
Domain/Durations.cs                   (create) ms → "3h 12m" / "4:05"
Domain/TimeRange.cs                   (create) local dates → [StartUtc, EndUtc)
Models/UserInfo.cs                    (create) user record without secrets
Models/PlayRow.cs                     (create) one play joined to track/artist/album
Models/PossibleGap.cs                 (create) full-batch gap marker
Queries/UserQueries.cs                (create) GetPrimaryUserAsync
Queries/PlayQueries.cs                (create) GetRecentPlaysAsync, GetPossibleGapsAsync, ClampLimit
Services/UserContext.cs               (create) user + TimeZoneInfo + ToLocal; NoUserException
Components/_Imports.razor             (modify) add namespaces
Components/Pages/Dashboard.razor      (rewrite)
Components/Layout/NavMenu.razor       (modify) remove Counter/Weather links
DELETE: Data/ListeningDbContext.cs, Data/Models/*.cs, Models/Play.cs,
        Services/PlayHistoryService.cs, ConfigurationHelper.cs,
        Components/Pages/Counter.razor, Components/Pages/Weather.razor

SpotifyTracker.Tests/
  SpotifyTracker.Tests.csproj
  schema.sql                          pg_dump --schema-only --no-owner --no-acl (live DB)
  Fixtures/PostgresFixture.cs         container + role + schema + grants + seed
  Fixtures/DbCollection.cs            xUnit collection sharing one container
  Fixtures/Seed.cs                    seed SQL + IDs
  Domain/DurationsTests.cs
  Domain/TimeRangeTests.cs
  Queries/UserQueriesTests.cs
  Queries/PlayQueriesTests.cs
  Queries/PlayQueriesLimitTests.cs
  Services/UserContextTests.cs
  Services/UserContextDbTests.cs
  Data/DbErrorsTests.cs
  GuardTests.cs
```

---

### Task 1: Baseline commit, test project, `Durations`

**Files:**
- Modify: `SpotifyTracker.csproj`
- Create: `SpotifyTracker.Tests/SpotifyTracker.Tests.csproj`
- Create: `Domain/Durations.cs`
- Test: `SpotifyTracker.Tests/Domain/DurationsTests.cs`

**Interfaces:**
- Consumes: nothing.
- Produces: `SpotifyTracker.Domain.Durations.FormatLong(long ms) : string`, `Durations.FormatTrack(int ms) : string`. A test project that later tasks add files to.

- [ ] **Step 1: Commit the existing code as a baseline**

The repo already has `.gitignore` (which excludes `bin/`, `obj/`, `.idea/`, `*.user`, `*.dump`, `appsettings.Development.json`) and the spec commits.

```bash
git add -A
git status --short
```
Expected: the list includes `Program.cs`, `Components/`, `Data/` etc., and does **not** include `appsettings.Development.json`, `prod.dump`, `bin/`, `obj/` or `.idea/`. If any of those appear, stop and fix `.gitignore` first.

```bash
git commit -m "chore: baseline existing app before foundation work" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_01F2a57FTrQRjA9JFhk6ejcK"
```

- [ ] **Step 2: Stop the app project from compiling the test project's files**

The test project lives inside the app's folder, and SDK projects glob `**/*.cs`. In `SpotifyTracker.csproj`, add this line inside the existing `<PropertyGroup>`:

```xml
    <DefaultItemExcludes>$(DefaultItemExcludes);SpotifyTracker.Tests/**</DefaultItemExcludes>
```

- [ ] **Step 3: Create the test project**

Create `SpotifyTracker.Tests/SpotifyTracker.Tests.csproj`:

```xml
<Project Sdk="Microsoft.NET.Sdk">

  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
    <IsPackable>false</IsPackable>
  </PropertyGroup>

  <ItemGroup>
    <PackageReference Include="coverlet.collector" Version="6.0.4" />
    <PackageReference Include="Microsoft.NET.Test.Sdk" Version="17.14.1" />
    <PackageReference Include="xunit" Version="2.9.3" />
    <PackageReference Include="xunit.runner.visualstudio" Version="3.1.4" />
  </ItemGroup>

  <ItemGroup>
    <Using Include="Xunit" />
  </ItemGroup>

  <ItemGroup>
    <ProjectReference Include="../SpotifyTracker.csproj" />
  </ItemGroup>

</Project>
```

- [ ] **Step 4: Write the failing tests**

Create `SpotifyTracker.Tests/Domain/DurationsTests.cs`:

```csharp
using SpotifyTracker.Domain;

namespace SpotifyTracker.Tests.Domain;

public class DurationsTests
{
    [Theory]
    [InlineData(0L, "0s")]
    [InlineData(999L, "0s")]
    [InlineData(45_000L, "45s")]
    [InlineData(59_999L, "59s")]
    [InlineData(60_000L, "1m")]
    [InlineData(3_599_999L, "59m")]
    [InlineData(3_600_000L, "1h 0m")]
    [InlineData(11_520_000L, "3h 12m")]
    [InlineData(93_784_000L, "26h 3m")] // hours don't roll into days
    public void FormatLong(long ms, string expected) =>
        Assert.Equal(expected, Durations.FormatLong(ms));

    [Theory]
    [InlineData(0, "0:00")]
    [InlineData(59_999, "0:59")]
    [InlineData(245_000, "4:05")]
    [InlineData(3_725_000, "62:05")]
    public void FormatTrack(int ms, string expected) =>
        Assert.Equal(expected, Durations.FormatTrack(ms));

    [Fact]
    public void Negative_durations_are_rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Durations.FormatLong(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Durations.FormatTrack(-1));
    }
}
```

- [ ] **Step 5: Run the tests to verify they fail**

Run: `dotnet test SpotifyTracker.Tests/SpotifyTracker.Tests.csproj`
Expected: build FAILS with `CS0234`/`CS0103`, because the `SpotifyTracker.Domain` namespace / `Durations` doesn't exist yet.

- [ ] **Step 6: Implement `Durations`**

Create `Domain/Durations.cs`:

```csharp
namespace SpotifyTracker.Domain;

public static class Durations
{
    // Listening time: "45s", "12m", "3h 12m". Hours are not rolled into days.
    public static string FormatLong(long ms)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(ms);
        var totalSeconds = ms / 1000;
        if (totalSeconds < 60) return $"{totalSeconds}s";
        var totalMinutes = totalSeconds / 60;
        if (totalMinutes < 60) return $"{totalMinutes}m";
        return $"{totalMinutes / 60}h {totalMinutes % 60}m";
    }

    // Track length as m:ss, e.g. "4:05".
    public static string FormatTrack(int ms)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(ms);
        var totalSeconds = ms / 1000;
        return $"{totalSeconds / 60}:{totalSeconds % 60:D2}";
    }
}
```

- [ ] **Step 7: Run the tests to verify they pass**

Run: `dotnet test SpotifyTracker.Tests/SpotifyTracker.Tests.csproj`
Expected: PASS, 14 tests. Also run `dotnet build SpotifyTracker.csproj` and confirm it succeeds. If the exclude in Step 2 is missing, you'd see duplicate-type or xunit errors here.

- [ ] **Step 8: Commit**

```bash
git add SpotifyTracker.csproj SpotifyTracker.Tests/SpotifyTracker.Tests.csproj Domain/Durations.cs SpotifyTracker.Tests/Domain/DurationsTests.cs
git commit -m "feat: add test project and duration formatting" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_01F2a57FTrQRjA9JFhk6ejcK"
```

---

### Task 2: `TimeRange`

**Files:**
- Create: `Domain/TimeRange.cs`
- Test: `SpotifyTracker.Tests/Domain/TimeRangeTests.cs`

**Interfaces:**
- Consumes: nothing.
- Produces: `SpotifyTracker.Domain.TimeRange` (sealed record) with properties `DateTime StartUtc`, `DateTime EndUtc`, `TimeSpan Duration`. Constructor `TimeRange(DateTime startUtc, DateTime endUtc)`. Static factories `LocalDates(DateOnly fromInclusive, DateOnly toInclusive, TimeZoneInfo tz)`, `Today(TimeZoneInfo tz, DateTime nowUtc)`, `LastDays(int days, TimeZoneInfo tz, DateTime nowUtc)`, `ThisMonth(TimeZoneInfo tz, DateTime nowUtc)`, `Month(int year, int month, TimeZoneInfo tz)`.

- [ ] **Step 1: Write the failing tests**

Create `SpotifyTracker.Tests/Domain/TimeRangeTests.cs`:

```csharp
using SpotifyTracker.Domain;

namespace SpotifyTracker.Tests.Domain;

public class TimeRangeTests
{
    private static readonly TimeZoneInfo La = TimeZoneInfo.FindSystemTimeZoneById("America/Los_Angeles");

    // 2026-10-03 02:40 UTC is still Oct 2 (19:40) in Los Angeles.
    private static readonly DateTime NowUtc = new(2026, 10, 3, 2, 40, 0, DateTimeKind.Utc);

    private static DateTime Utc(int y, int mo, int d, int h = 0, int mi = 0) =>
        new(y, mo, d, h, mi, 0, DateTimeKind.Utc);

    [Fact]
    public void Normal_local_day_is_24_hours_offset_to_utc()
    {
        var r = TimeRange.LocalDates(new DateOnly(2026, 10, 2), new DateOnly(2026, 10, 2), La);
        Assert.Equal(Utc(2026, 10, 2, 7), r.StartUtc);
        Assert.Equal(Utc(2026, 10, 3, 7), r.EndUtc);
        Assert.Equal(TimeSpan.FromHours(24), r.Duration);
        Assert.Equal(DateTimeKind.Utc, r.StartUtc.Kind);
        Assert.Equal(DateTimeKind.Utc, r.EndUtc.Kind);
    }

    [Fact]
    public void Fall_back_day_is_25_hours()
    {
        var r = TimeRange.LocalDates(new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 1), La);
        Assert.Equal(Utc(2026, 11, 1, 7), r.StartUtc);
        Assert.Equal(Utc(2026, 11, 2, 8), r.EndUtc);
        Assert.Equal(TimeSpan.FromHours(25), r.Duration);
    }

    [Fact]
    public void Spring_forward_day_is_23_hours()
    {
        var r = TimeRange.LocalDates(new DateOnly(2027, 3, 14), new DateOnly(2027, 3, 14), La);
        Assert.Equal(Utc(2027, 3, 14, 8), r.StartUtc);
        Assert.Equal(Utc(2027, 3, 15, 7), r.EndUtc);
        Assert.Equal(TimeSpan.FromHours(23), r.Duration);
    }

    [Fact]
    public void Midnight_inside_a_dst_gap_moves_to_the_first_valid_local_time()
    {
        // Synthetic zone: UTC-5, DST (+1h) starts at 00:00 on the 2nd Sunday of March,
        // so local 2027-03-14 00:00–00:59 doesn't exist and the day starts at 01:00 (UTC-4).
        var rule = TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(
            new DateTime(2000, 1, 1), new DateTime(2099, 12, 31), TimeSpan.FromHours(1),
            TimeZoneInfo.TransitionTime.CreateFloatingDateRule(new DateTime(1, 1, 1, 0, 0, 0), 3, 2, DayOfWeek.Sunday),
            TimeZoneInfo.TransitionTime.CreateFloatingDateRule(new DateTime(1, 1, 1, 1, 0, 0), 11, 1, DayOfWeek.Sunday));
        var tz = TimeZoneInfo.CreateCustomTimeZone("Test/MidnightDst", TimeSpan.FromHours(-5),
            "Midnight DST", "MST", "MDT", [rule]);

        var r = TimeRange.LocalDates(new DateOnly(2027, 3, 14), new DateOnly(2027, 3, 14), tz);

        Assert.Equal(Utc(2027, 3, 14, 5), r.StartUtc);
    }

    [Fact]
    public void Today_uses_the_local_date_not_the_utc_date()
    {
        var r = TimeRange.Today(La, NowUtc);
        Assert.Equal(Utc(2026, 10, 2, 7), r.StartUtc);
        Assert.Equal(Utc(2026, 10, 3, 7), r.EndUtc);
    }

    [Fact]
    public void LastDays_7_covers_exactly_seven_local_days_ending_today()
    {
        var r = TimeRange.LastDays(7, La, NowUtc);
        Assert.Equal(Utc(2026, 9, 26, 7), r.StartUtc);
        Assert.Equal(Utc(2026, 10, 3, 7), r.EndUtc);
    }

    [Fact]
    public void LastDays_requires_at_least_one_day() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => TimeRange.LastDays(0, La, NowUtc));

    [Fact]
    public void ThisMonth_runs_from_local_first_to_local_first_of_next_month()
    {
        var r = TimeRange.ThisMonth(La, NowUtc);
        Assert.Equal(Utc(2026, 10, 1, 7), r.StartUtc);
        Assert.Equal(Utc(2026, 11, 1, 7), r.EndUtc);
    }

    [Fact]
    public void Month_in_winter_uses_standard_time()
    {
        var r = TimeRange.Month(2026, 2, La);
        Assert.Equal(Utc(2026, 2, 1, 8), r.StartUtc);
        Assert.Equal(Utc(2026, 3, 1, 8), r.EndUtc);
    }

    [Theory]
    [InlineData(DateTimeKind.Local)]
    [InlineData(DateTimeKind.Unspecified)]
    public void Non_utc_now_is_rejected(DateTimeKind kind)
    {
        var now = DateTime.SpecifyKind(NowUtc, kind);
        Assert.Throws<ArgumentException>(() => TimeRange.Today(La, now));
    }

    [Fact]
    public void Non_utc_bounds_are_rejected() =>
        Assert.Throws<ArgumentException>(() =>
            new TimeRange(new DateTime(2026, 1, 1), Utc(2026, 1, 2)));

    [Fact]
    public void End_must_be_after_start()
    {
        Assert.Throws<ArgumentException>(() => new TimeRange(Utc(2026, 1, 2), Utc(2026, 1, 1)));
        Assert.Throws<ArgumentException>(() => new TimeRange(Utc(2026, 1, 1), Utc(2026, 1, 1)));
        Assert.Throws<ArgumentException>(() =>
            TimeRange.LocalDates(new DateOnly(2026, 1, 2), new DateOnly(2026, 1, 1), La));
    }
}
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test SpotifyTracker.Tests/SpotifyTracker.Tests.csproj --filter FullyQualifiedName~TimeRangeTests`
Expected: build FAILS, because `TimeRange` is not defined.

- [ ] **Step 3: Implement `TimeRange`**

Create `Domain/TimeRange.cs`:

```csharp
namespace SpotifyTracker.Domain;

// Half-open UTC interval [StartUtc, EndUtc), usually built from dates in the user's timezone.
// Callers pass "now" in, so nothing here reads the clock.
public sealed record TimeRange
{
    public DateTime StartUtc { get; }
    public DateTime EndUtc { get; }
    public TimeSpan Duration => EndUtc - StartUtc;

    public TimeRange(DateTime startUtc, DateTime endUtc)
    {
        RequireUtc(startUtc, nameof(startUtc));
        RequireUtc(endUtc, nameof(endUtc));
        if (endUtc <= startUtc)
            throw new ArgumentException("endUtc must be after startUtc.", nameof(endUtc));
        StartUtc = startUtc;
        EndUtc = endUtc;
    }

    // From local midnight of fromInclusive to local midnight after toInclusive.
    public static TimeRange LocalDates(DateOnly fromInclusive, DateOnly toInclusive, TimeZoneInfo tz)
    {
        if (toInclusive < fromInclusive)
            throw new ArgumentException("toInclusive must not be before fromInclusive.", nameof(toInclusive));
        return new TimeRange(LocalMidnightToUtc(fromInclusive, tz), LocalMidnightToUtc(toInclusive.AddDays(1), tz));
    }

    public static TimeRange Today(TimeZoneInfo tz, DateTime nowUtc)
    {
        var today = LocalToday(tz, nowUtc);
        return LocalDates(today, today, tz);
    }

    // The last `days` local days, ending at the end of today.
    public static TimeRange LastDays(int days, TimeZoneInfo tz, DateTime nowUtc)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(days, 1);
        var today = LocalToday(tz, nowUtc);
        return LocalDates(today.AddDays(-(days - 1)), today, tz);
    }

    public static TimeRange ThisMonth(TimeZoneInfo tz, DateTime nowUtc)
    {
        var today = LocalToday(tz, nowUtc);
        return Month(today.Year, today.Month, tz);
    }

    public static TimeRange Month(int year, int month, TimeZoneInfo tz)
    {
        var first = new DateOnly(year, month, 1);
        return LocalDates(first, first.AddMonths(1).AddDays(-1), tz);
    }

    private static DateOnly LocalToday(TimeZoneInfo tz, DateTime nowUtc)
    {
        RequireUtc(nowUtc, nameof(nowUtc));
        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(nowUtc, tz));
    }

    // Local midnight as UTC. If midnight doesn't exist (DST gap), use the first valid local minute after it.
    private static DateTime LocalMidnightToUtc(DateOnly date, TimeZoneInfo tz)
    {
        var local = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        while (tz.IsInvalidTime(local))
            local = local.AddMinutes(1);
        return TimeZoneInfo.ConvertTimeToUtc(local, tz);
    }

    private static void RequireUtc(DateTime value, string paramName)
    {
        if (value.Kind != DateTimeKind.Utc)
            throw new ArgumentException($"{paramName} must have DateTimeKind.Utc.", paramName);
    }
}
```

- [ ] **Step 4: Run the tests to verify they pass**

Run: `dotnet test SpotifyTracker.Tests/SpotifyTracker.Tests.csproj --filter FullyQualifiedName~TimeRangeTests`
Expected: PASS, 13 tests.

- [ ] **Step 5: Commit**

```bash
git add Domain/TimeRange.cs SpotifyTracker.Tests/Domain/TimeRangeTests.cs
git commit -m "feat: add TimeRange for local-date UTC bounds" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_01F2a57FTrQRjA9JFhk6ejcK"
```

---

### Task 3: `Db`, Postgres test fixture, `UserQueries`

**Files:**
- Modify: `SpotifyTracker.csproj` (add Dapper)
- Modify: `SpotifyTracker.Tests/SpotifyTracker.Tests.csproj` (add Testcontainers, copy schema.sql)
- Create: `SpotifyTracker.Tests/schema.sql` (generated)
- Create: `Data/Db.cs`, `Models/UserInfo.cs`, `Queries/UserQueries.cs`
- Create: `SpotifyTracker.Tests/Fixtures/PostgresFixture.cs`, `Fixtures/DbCollection.cs`, `Fixtures/Seed.cs`
- Test: `SpotifyTracker.Tests/Queries/UserQueriesTests.cs`

**Interfaces:**
- Consumes: nothing from earlier tasks.
- Produces:
  - `SpotifyTracker.Data.Db(NpgsqlDataSource dataSource)` with `Task<IReadOnlyList<T>> QueryAsync<T>(string sql, object? param = null, CancellationToken ct = default)` and `Task<T?> QuerySingleOrDefaultAsync<T>(string sql, object? param = null, CancellationToken ct = default)`.
  - `SpotifyTracker.Models.UserInfo` record: `Guid Id`, `string? DisplayName`, `string Timezone`, `DateTime? LastPolledAt`, `DateTime? LastPlayedAt`, `bool PollEnabled`, `string? LastError`.
  - `SpotifyTracker.Queries.UserQueries(Db db)` with `Task<UserInfo?> GetPrimaryUserAsync(CancellationToken ct = default)`.
  - Test fixture `SpotifyTracker.Tests.Fixtures.PostgresFixture` exposing `Db Db` and `NpgsqlDataSource AppDataSource` (both connect as `spotifystats`). `DbCollection.Name == "db"`. `Seed` constants: `MainUserId`, `DisabledUserId`, `MainPlayCount` (105), `Sql`.

- [ ] **Step 1: Add packages**

```bash
dotnet add SpotifyTracker.csproj package Dapper --version 2.1.89
dotnet add SpotifyTracker.Tests/SpotifyTracker.Tests.csproj package Testcontainers.PostgreSql --version 4.15.0
```

Then add this to `SpotifyTracker.Tests/SpotifyTracker.Tests.csproj`, inside a new `<ItemGroup>`:

```xml
  <ItemGroup>
    <None Update="schema.sql" CopyToOutputDirectory="PreserveNewest" />
  </ItemGroup>
```

- [ ] **Step 2: Generate `schema.sql` from the live database**

The read-only connection string is in user secrets. Show it with `dotnet user-secrets list` and take the password from it. Then run:

```bash
PGPASSWORD='<password from user secrets>' pg_dump --schema-only --no-owner --no-acl \
  -h 10.42.79.19 -U spotifystats -d spotify_history -f SpotifyTracker.Tests/schema.sql
```

If the live DB is unreachable, the local copy has the same schema (restored from prod 2026-10-03):
`docker exec spotify-dev pg_dump -U postgres --schema-only --no-owner --no-acl spotify_history > SpotifyTracker.Tests/schema.sql`

Verify:
```bash
grep -c '^CREATE TABLE' SpotifyTracker.Tests/schema.sql        # expect 6
grep -c '^CREATE VIEW public.play_detail' SpotifyTracker.Tests/schema.sql   # expect 1
grep -cE '^(GRANT|REVOKE)|OWNER TO' SpotifyTracker.Tests/schema.sql   # expect 0
```
The file starts with a `\restrict <key>` line and ends with `\unrestrict <key>`. Leave them in. The fixture runs the file through `psql`, which understands them.

- [ ] **Step 3: Write the seed data**

Create `SpotifyTracker.Tests/Fixtures/Seed.cs`:

```csharp
namespace SpotifyTracker.Tests.Fixtures;

// Small, hand-written data with known answers. All times are UTC.
// America/Los_Angeles is UTC-7 (PDT) throughout September 2026.
public static class Seed
{
    public static readonly Guid MainUserId = Guid.Parse("00000000-0000-0000-0000-000000000001");
    public static readonly Guid DisabledUserId = Guid.Parse("00000000-0000-0000-0000-000000000002");

    // 50 (full batch) + 49 + 2 (midnight) + 4 (join edge cases)
    public const int MainPlayCount = 105;

    public const string Sql = """
        -- The disabled user is older, to prove the poll-enabled user wins.
        INSERT INTO public.users (id, spotify_id, display_name, refresh_token, poll_enabled, timezone, last_polled_at, created_at, updated_at) VALUES
          ('00000000-0000-0000-0000-000000000002', 'disabled-user', 'Disabled User', 'SECRET-DISABLED', false, 'America/New_York', NULL, '2026-01-01 00:00+00', '2026-01-01 00:00+00'),
          ('00000000-0000-0000-0000-000000000001', 'main-user', 'Main User', 'SECRET-MAIN', true, 'America/Los_Angeles', '2026-09-20 19:00+00', '2026-06-01 00:00+00', '2026-06-01 00:00+00');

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
          ('t_duo', 'Duo Song', 'al_main', 220000, false, NULL, now());

        INSERT INTO public.track_artists (track_id, artist_id, position) VALUES
          ('t_full', 'ar_main', 0),
          ('t_feat', 'ar_main', 0),
          ('t_feat', 'ar_feat', 1),
          ('t_noalbum', 'ar_main', 0),
          ('t_noprimary', 'ar_feat', 1),   -- no position-0 artist at all
          ('t_duo', 'ar_b', 0),            -- two position-0 artists
          ('t_duo', 'ar_a', 0);

        -- One poll inserted exactly 50 plays: Spotify's whole window was new, so earlier plays may be lost.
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

        -- The disabled user's only play is the newest in the table, to prove queries filter by user.
        INSERT INTO public.plays (user_id, played_at, track_id, inserted_at) VALUES
          ('00000000-0000-0000-0000-000000000002', '2026-09-21 12:00+00', 't_full', '2026-09-21 12:30+00');
        """;
}
```

- [ ] **Step 4: Write the fixture and collection**

Create `SpotifyTracker.Tests/Fixtures/PostgresFixture.cs`:

```csharp
using Npgsql;
using SpotifyTracker.Data;
using Testcontainers.PostgreSql;

namespace SpotifyTracker.Tests.Fixtures;

// One throwaway postgres:17 per test run. The app's queries run as spotifystats with the
// production column grant applied, so any query touching refresh_token fails here.
public sealed class PostgresFixture : IAsyncLifetime
{
    private const string AppRole = "spotifystats";
    private const string AppPassword = "spotifystats-test";

    // Same column list as the spec's "Database follow-up": every users column except refresh_token.
    private const string Grants = """
        GRANT SELECT ON public.albums, public.artists, public.tracks, public.track_artists,
                        public.plays, public.play_detail TO spotifystats;
        GRANT SELECT (id, spotify_id, display_name, email, country, scopes,
                      last_polled_at, last_played_at, poll_enabled, poll_failures,
                      last_error, timezone, created_at, updated_at)
          ON public.users TO spotifystats;
        """;

    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder()
        .WithImage("postgres:17")
        .Build();

    public NpgsqlDataSource AppDataSource { get; private set; } = null!;
    public Db Db { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        await _container.StartAsync();
        await RunScriptAsync($"CREATE ROLE {AppRole} LOGIN PASSWORD '{AppPassword}';");
        await RunScriptAsync(await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "schema.sql")));
        await RunScriptAsync(Grants);
        await RunScriptAsync(Seed.Sql);

        var appConnectionString = new NpgsqlConnectionStringBuilder(_container.GetConnectionString())
        {
            Username = AppRole,
            Password = AppPassword,
        }.ConnectionString;
        AppDataSource = NpgsqlDataSource.Create(appConnectionString);
        Db = new Db(AppDataSource);
    }

    public async Task DisposeAsync()
    {
        if (AppDataSource is not null) await AppDataSource.DisposeAsync();
        await _container.DisposeAsync();
    }

    // Runs SQL through psql inside the container as the superuser, stopping at the first error.
    private async Task RunScriptAsync(string sql)
    {
        var result = await _container.ExecScriptAsync("\\set ON_ERROR_STOP on\n" + sql);
        if (result.ExitCode != 0)
            throw new InvalidOperationException($"psql exited with {result.ExitCode}:\n{result.Stderr}");
    }
}
```

Create `SpotifyTracker.Tests/Fixtures/DbCollection.cs`:

```csharp
namespace SpotifyTracker.Tests.Fixtures;

[CollectionDefinition(Name)]
public sealed class DbCollection : ICollectionFixture<PostgresFixture>
{
    public const string Name = "db";
}
```

- [ ] **Step 5: Write the failing tests**

Create `SpotifyTracker.Tests/Queries/UserQueriesTests.cs`:

```csharp
using Npgsql;
using SpotifyTracker.Queries;
using SpotifyTracker.Tests.Fixtures;

namespace SpotifyTracker.Tests.Queries;

[Collection(DbCollection.Name)]
public class UserQueriesTests(PostgresFixture pg)
{
    [Fact]
    public async Task Primary_user_is_the_poll_enabled_one_even_when_a_disabled_user_is_older()
    {
        var user = await new UserQueries(pg.Db).GetPrimaryUserAsync();

        Assert.NotNull(user);
        Assert.Equal(Seed.MainUserId, user.Id);
        Assert.Equal("Main User", user.DisplayName);
        Assert.Equal("America/Los_Angeles", user.Timezone);
        Assert.True(user.PollEnabled);
        Assert.Null(user.LastError);
        Assert.Equal(new DateTime(2026, 9, 20, 19, 0, 0, DateTimeKind.Utc), user.LastPolledAt);
        Assert.Equal(DateTimeKind.Utc, user.LastPolledAt!.Value.Kind);
    }

    [Fact]
    public async Task App_role_cannot_read_refresh_token()
    {
        // Proves the fixture really applies the column grant the app is tested under.
        await using var cmd = pg.AppDataSource.CreateCommand("SELECT refresh_token FROM public.users");
        var ex = await Assert.ThrowsAsync<PostgresException>(() => cmd.ExecuteScalarAsync());
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, ex.SqlState);
    }
}
```

- [ ] **Step 6: Run the tests to verify they fail**

Run: `dotnet test SpotifyTracker.Tests/SpotifyTracker.Tests.csproj --filter FullyQualifiedName~UserQueriesTests`
Expected: build FAILS, because `SpotifyTracker.Data.Db` and `SpotifyTracker.Queries.UserQueries` are not defined.

- [ ] **Step 7: Implement `Db`, `UserInfo`, `UserQueries`**

Create `Data/Db.cs`:

```csharp
using Dapper;
using Npgsql;

namespace SpotifyTracker.Data;

// Read-only query helpers. Each call opens a pooled connection, runs one statement, and returns it.
// Map columns with explicit "AS PascalCase" aliases in the SQL.
public sealed class Db(NpgsqlDataSource dataSource)
{
    public async Task<IReadOnlyList<T>> QueryAsync<T>(string sql, object? param = null, CancellationToken ct = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        var rows = await connection.QueryAsync<T>(new CommandDefinition(sql, param, cancellationToken: ct));
        return rows.AsList();
    }

    public async Task<T?> QuerySingleOrDefaultAsync<T>(string sql, object? param = null, CancellationToken ct = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        return await connection.QuerySingleOrDefaultAsync<T>(new CommandDefinition(sql, param, cancellationToken: ct));
    }
}
```

Create `Models/UserInfo.cs`:

```csharp
namespace SpotifyTracker.Models;

// The current user as the web app sees it. Deliberately has no OAuth token field.
public sealed record UserInfo
{
    public Guid Id { get; init; }
    public string? DisplayName { get; init; }
    public string Timezone { get; init; } = "";
    public DateTime? LastPolledAt { get; init; }
    public DateTime? LastPlayedAt { get; init; }
    public bool PollEnabled { get; init; }
    public string? LastError { get; init; }
}
```

Create `Queries/UserQueries.cs`:

```csharp
using SpotifyTracker.Data;
using SpotifyTracker.Models;

namespace SpotifyTracker.Queries;

public sealed class UserQueries(Db db)
{
    // The poll-enabled user created first; otherwise the first user overall.
    private const string PrimaryUserSql = """
        SELECT id             AS Id,
               display_name   AS DisplayName,
               timezone       AS Timezone,
               last_polled_at AS LastPolledAt,
               last_played_at AS LastPlayedAt,
               poll_enabled   AS PollEnabled,
               last_error     AS LastError
          FROM users
         ORDER BY poll_enabled DESC, created_at ASC
         LIMIT 1
        """;

    public Task<UserInfo?> GetPrimaryUserAsync(CancellationToken ct = default) =>
        db.QuerySingleOrDefaultAsync<UserInfo>(PrimaryUserSql, null, ct);
}
```

- [ ] **Step 8: Run the tests to verify they pass**

Run: `dotnet test SpotifyTracker.Tests/SpotifyTracker.Tests.csproj --filter FullyQualifiedName~UserQueriesTests`
Expected: PASS, 2 tests. (A CS0618 "obsolete" warning on `new PostgreSqlBuilder()` is fine.) The first run pulls `postgres:17` and the Testcontainers Ryuk image, which can take a minute.
If the fixture fails with `psql exited with 3`, read the stderr in the message. It points at the line of `schema.sql` or `Seed.Sql` that failed.

- [ ] **Step 9: Commit**

```bash
git add SpotifyTracker.csproj Data/Db.cs Models/UserInfo.cs Queries/UserQueries.cs SpotifyTracker.Tests/
git commit -m "feat: add Dapper Db wrapper, UserQueries and Postgres test fixture" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_01F2a57FTrQRjA9JFhk6ejcK"
```

---

### Task 4: `PlayQueries` (recent plays, possible gaps)

**Files:**
- Create: `Models/PlayRow.cs`, `Models/PossibleGap.cs`, `Queries/PlayQueries.cs`
- Test: `SpotifyTracker.Tests/Queries/PlayQueriesTests.cs`, `SpotifyTracker.Tests/Queries/PlayQueriesLimitTests.cs`

**Interfaces:**
- Consumes: `Db` (Task 3), `TimeRange` (Task 2), `PostgresFixture`/`Seed`/`DbCollection` (Task 3).
- Produces:
  - `SpotifyTracker.Models.PlayRow` record: `DateTime PlayedAtUtc`, `string TrackId`, `string Track`, `string? ArtistId`, `string? Artist`, `string? Album`, `int DurationMs`, `string? ContextType`, `string? ContextUri`.
  - `SpotifyTracker.Models.PossibleGap` record: `DateTime BeforeUtc`, `DateTime DetectedAtUtc`.
  - `SpotifyTracker.Queries.PlayQueries(Db db)` with `const int FullPollBatch = 50`, `static int ClampLimit(int limit)`, `Task<IReadOnlyList<PlayRow>> GetRecentPlaysAsync(Guid userId, int limit = 50, CancellationToken ct = default)`, `Task<IReadOnlyList<PossibleGap>> GetPossibleGapsAsync(Guid userId, TimeRange? range = null, CancellationToken ct = default)`.

- [ ] **Step 1: Write the failing tests**

Create `SpotifyTracker.Tests/Queries/PlayQueriesLimitTests.cs`:

```csharp
using SpotifyTracker.Queries;

namespace SpotifyTracker.Tests.Queries;

public class PlayQueriesLimitTests
{
    [Theory]
    [InlineData(-5, 1)]
    [InlineData(0, 1)]
    [InlineData(1, 1)]
    [InlineData(50, 50)]
    [InlineData(500, 500)]
    [InlineData(501, 500)]
    [InlineData(int.MaxValue, 500)]
    public void ClampLimit_keeps_limit_between_1_and_500(int requested, int expected) =>
        Assert.Equal(expected, PlayQueries.ClampLimit(requested));
}
```

Create `SpotifyTracker.Tests/Queries/PlayQueriesTests.cs`:

```csharp
using SpotifyTracker.Domain;
using SpotifyTracker.Queries;
using SpotifyTracker.Tests.Fixtures;

namespace SpotifyTracker.Tests.Queries;

[Collection(DbCollection.Name)]
public class PlayQueriesTests(PostgresFixture pg)
{
    private static readonly TimeZoneInfo La = TimeZoneInfo.FindSystemTimeZoneById("America/Los_Angeles");
    private PlayQueries Plays => new(pg.Db);

    [Fact]
    public async Task Recent_plays_are_newest_first_and_only_for_the_given_user()
    {
        var plays = await Plays.GetRecentPlaysAsync(Seed.MainUserId, 500);

        Assert.Equal(Seed.MainPlayCount, plays.Count);
        Assert.Equal(plays.Select(p => p.PlayedAtUtc).OrderDescending(), plays.Select(p => p.PlayedAtUtc));
        // The disabled user's play (2026-09-21 12:00 UTC) is the newest in the table.
        Assert.DoesNotContain(plays, p => p.PlayedAtUtc == new DateTime(2026, 9, 21, 12, 0, 0, DateTimeKind.Utc));
    }

    [Fact]
    public async Task Newest_play_has_primary_artist_album_duration_and_utc_time()
    {
        var newest = (await Plays.GetRecentPlaysAsync(Seed.MainUserId, 1)).Single();

        Assert.Equal("t_feat", newest.TrackId);
        Assert.Equal("Feature Song", newest.Track);
        Assert.Equal("ar_main", newest.ArtistId);
        Assert.Equal("Primary Artist", newest.Artist); // not the featured artist
        Assert.Equal("Main Album", newest.Album);
        Assert.Equal(245000, newest.DurationMs);
        Assert.Equal("album", newest.ContextType);
        Assert.Equal("spotify:album:al_main", newest.ContextUri);
        Assert.Equal(new DateTime(2026, 9, 20, 18, 15, 0, DateTimeKind.Utc), newest.PlayedAtUtc);
        Assert.Equal(DateTimeKind.Utc, newest.PlayedAtUtc.Kind);
    }

    [Fact]
    public async Task Limit_is_respected()
    {
        var plays = await Plays.GetRecentPlaysAsync(Seed.MainUserId, 3);
        Assert.Equal(new[] { "t_feat", "t_duo", "t_noprimary" }, plays.Select(p => p.TrackId));
    }

    [Fact]
    public async Task Default_limit_is_50() =>
        Assert.Equal(50, (await Plays.GetRecentPlaysAsync(Seed.MainUserId)).Count);

    [Fact]
    public async Task Zero_limit_is_clamped_to_one() =>
        Assert.Single(await Plays.GetRecentPlaysAsync(Seed.MainUserId, 0));

    [Fact]
    public async Task Track_without_album_has_null_album()
    {
        var play = (await Plays.GetRecentPlaysAsync(Seed.MainUserId, 10)).Single(p => p.TrackId == "t_noalbum");
        Assert.Null(play.Album);
        Assert.Equal("Primary Artist", play.Artist);
    }

    [Fact]
    public async Task Track_without_primary_artist_still_appears_with_null_artist()
    {
        var play = (await Plays.GetRecentPlaysAsync(Seed.MainUserId, 10)).Single(p => p.TrackId == "t_noprimary");
        Assert.Null(play.ArtistId);
        Assert.Null(play.Artist);
    }

    [Fact]
    public async Task Track_with_two_primary_artists_gives_one_row_per_play()
    {
        var duo = (await Plays.GetRecentPlaysAsync(Seed.MainUserId, 10)).Where(p => p.TrackId == "t_duo").ToList();
        var play = Assert.Single(duo);
        Assert.Equal("ar_a", play.ArtistId); // lowest artist id wins, deterministically
    }

    [Fact]
    public async Task Unknown_user_has_no_plays() =>
        Assert.Empty(await Plays.GetRecentPlaysAsync(Guid.NewGuid()));

    [Fact]
    public async Task Only_a_full_50_play_poll_counts_as_a_possible_gap()
    {
        var gap = Assert.Single(await Plays.GetPossibleGapsAsync(Seed.MainUserId));
        Assert.Equal(new DateTime(2026, 9, 1, 0, 0, 0, DateTimeKind.Utc), gap.BeforeUtc);
        Assert.Equal(new DateTime(2026, 9, 1, 4, 0, 0, DateTimeKind.Utc), gap.DetectedAtUtc);
        Assert.Equal(DateTimeKind.Utc, gap.BeforeUtc.Kind);
    }

    [Fact]
    public async Task Gap_range_filters_on_local_dates()
    {
        // 2026-09-01 00:00 UTC is 2026-08-31 17:00 in Los Angeles.
        var aug31 = TimeRange.LocalDates(new DateOnly(2026, 8, 31), new DateOnly(2026, 8, 31), La);
        var september = TimeRange.Month(2026, 9, La);

        Assert.Single(await Plays.GetPossibleGapsAsync(Seed.MainUserId, aug31));
        Assert.Empty(await Plays.GetPossibleGapsAsync(Seed.MainUserId, september));
    }

    [Fact]
    public async Task Gaps_are_per_user() =>
        Assert.Empty(await Plays.GetPossibleGapsAsync(Seed.DisabledUserId));
}
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test SpotifyTracker.Tests/SpotifyTracker.Tests.csproj --filter "FullyQualifiedName~PlayQueries"`
Expected: build FAILS, because `PlayQueries` is not defined.

- [ ] **Step 3: Implement the models and `PlayQueries`**

Create `Models/PlayRow.cs`:

```csharp
namespace SpotifyTracker.Models;

// One play joined to its track, primary artist (position 0) and album.
// Artist/Album are null when the track has no primary artist or no album.
public sealed record PlayRow
{
    public DateTime PlayedAtUtc { get; init; }
    public string TrackId { get; init; } = "";
    public string Track { get; init; } = "";
    public string? ArtistId { get; init; }
    public string? Artist { get; init; }
    public string? Album { get; init; }
    public int DurationMs { get; init; }
    public string? ContextType { get; init; }
    public string? ContextUri { get; init; }
}
```

Create `Models/PossibleGap.cs`:

```csharp
namespace SpotifyTracker.Models;

// A poll returned Spotify's full 50-play window, so plays before BeforeUtc may be missing.
public sealed record PossibleGap
{
    public DateTime BeforeUtc { get; init; }
    public DateTime DetectedAtUtc { get; init; }
}
```

Create `Queries/PlayQueries.cs`:

```csharp
using SpotifyTracker.Data;
using SpotifyTracker.Domain;
using SpotifyTracker.Models;

namespace SpotifyTracker.Queries;

public sealed class PlayQueries(Db db)
{
    // Spotify's recently-played endpoint returns at most this many plays per poll.
    public const int FullPollBatch = 50;

    // LATERAL ... LIMIT 1 keeps one row per play even if a track has two position-0 artists.
    private const string RecentPlaysSql = """
        SELECT p.played_at    AS PlayedAtUtc,
               t.id           AS TrackId,
               t.name         AS Track,
               a.id           AS ArtistId,
               a.name         AS Artist,
               al.name        AS Album,
               t.duration_ms  AS DurationMs,
               p.context_type AS ContextType,
               p.context_uri  AS ContextUri
          FROM plays p
          JOIN tracks t ON t.id = p.track_id
          LEFT JOIN albums al ON al.id = t.album_id
          LEFT JOIN LATERAL (
                SELECT ar.id, ar.name
                  FROM track_artists ta
                  JOIN artists ar ON ar.id = ta.artist_id
                 WHERE ta.track_id = t.id AND ta.position = 0
                 ORDER BY ar.id
                 LIMIT 1
               ) a ON true
         WHERE p.user_id = @userId
         ORDER BY p.played_at DESC
         LIMIT @limit
        """;

    // Plays from one poll share inserted_at; a full batch means the window overflowed.
    private const string PossibleGapsSql = """
        SELECT min(played_at) AS BeforeUtc,
               inserted_at    AS DetectedAtUtc
          FROM plays
         WHERE user_id = @userId
         GROUP BY inserted_at
        HAVING count(*) >= @fullBatch
         ORDER BY BeforeUtc DESC
        """;

    private const string PossibleGapsInRangeSql = """
        SELECT min(played_at) AS BeforeUtc,
               inserted_at    AS DetectedAtUtc
          FROM plays
         WHERE user_id = @userId
         GROUP BY inserted_at
        HAVING count(*) >= @fullBatch
           AND min(played_at) >= @startUtc
           AND min(played_at) <  @endUtc
         ORDER BY BeforeUtc DESC
        """;

    public static int ClampLimit(int limit) => Math.Clamp(limit, 1, 500);

    public Task<IReadOnlyList<PlayRow>> GetRecentPlaysAsync(Guid userId, int limit = 50, CancellationToken ct = default) =>
        db.QueryAsync<PlayRow>(RecentPlaysSql, new { userId, limit = ClampLimit(limit) }, ct);

    // Gaps whose BeforeUtc falls in range (all gaps when range is null), newest first.
    public Task<IReadOnlyList<PossibleGap>> GetPossibleGapsAsync(Guid userId, TimeRange? range = null, CancellationToken ct = default) =>
        range is null
            ? db.QueryAsync<PossibleGap>(PossibleGapsSql, new { userId, fullBatch = FullPollBatch }, ct)
            : db.QueryAsync<PossibleGap>(PossibleGapsInRangeSql,
                new { userId, fullBatch = FullPollBatch, startUtc = range.StartUtc, endUtc = range.EndUtc }, ct);
}
```

- [ ] **Step 4: Run the tests to verify they pass**

Run: `dotnet test SpotifyTracker.Tests/SpotifyTracker.Tests.csproj --filter "FullyQualifiedName~PlayQueries"`
Expected: PASS, 19 tests (7 limit + 12 integration).
If `Gap_range_filters_on_local_dates` fails with "Cannot write DateTime with Kind=UTC to PostgreSQL type 'timestamp without time zone'", Dapper is sending the bounds as `timestamp`. Add explicit casts in `PossibleGapsInRangeSql` (`@startUtc::timestamptz`, `@endUtc::timestamptz`) and rerun. Don't change the `DateTime` kinds.

- [ ] **Step 5: Commit**

```bash
git add Models/PlayRow.cs Models/PossibleGap.cs Queries/PlayQueries.cs SpotifyTracker.Tests/Queries/PlayQueriesTests.cs SpotifyTracker.Tests/Queries/PlayQueriesLimitTests.cs
git commit -m "feat: add PlayQueries for recent plays and possible gaps" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_01F2a57FTrQRjA9JFhk6ejcK"
```

---

### Task 5: `UserContext`

**Files:**
- Create: `Services/UserContext.cs`
- Test: `SpotifyTracker.Tests/Services/UserContextTests.cs`, `SpotifyTracker.Tests/Services/UserContextDbTests.cs`

**Interfaces:**
- Consumes: `UserQueries.GetPrimaryUserAsync` and `UserInfo` (Task 3), the fixture (Task 3).
- Produces:
  - `SpotifyTracker.Services.NoUserException : Exception`.
  - `SpotifyTracker.Services.UserContext(UserQueries users, ILogger<UserContext> logger)` with `const string FallbackTimeZoneId = "America/Los_Angeles"`, `Task<UserInfo> EnsureLoadedAsync(CancellationToken ct = default)`, `UserInfo User`, `TimeZoneInfo TimeZone` (both throw `InvalidOperationException` before loading), `DateTime ToLocal(DateTime utc)`, `static TimeZoneInfo ResolveTimeZone(string? id, ILogger logger)`, `static DateTime ConvertToLocal(DateTime utc, TimeZoneInfo tz)`.

- [ ] **Step 1: Write the failing tests**

Create `SpotifyTracker.Tests/Services/UserContextTests.cs`:

```csharp
using Microsoft.Extensions.Logging.Abstractions;
using SpotifyTracker.Services;

namespace SpotifyTracker.Tests.Services;

public class UserContextTests
{
    [Fact]
    public void Valid_iana_timezone_is_used() =>
        Assert.Equal("Asia/Tokyo", UserContext.ResolveTimeZone("Asia/Tokyo", NullLogger.Instance).Id);

    [Theory]
    [InlineData("Mars/Olympus_Mons")]
    [InlineData("")]
    [InlineData(null)]
    public void Invalid_timezone_falls_back_to_los_angeles(string? id) =>
        Assert.Equal(UserContext.FallbackTimeZoneId, UserContext.ResolveTimeZone(id, NullLogger.Instance).Id);

    [Fact]
    public void Conversion_uses_the_given_zone_not_the_servers()
    {
        // Tokyo has no DST and is unlikely to be the machine's zone, so ToLocalTime() can't pass this.
        var tokyo = TimeZoneInfo.FindSystemTimeZoneById("Asia/Tokyo");
        var local = UserContext.ConvertToLocal(new DateTime(2026, 10, 3, 2, 40, 0, DateTimeKind.Utc), tokyo);
        Assert.Equal(new DateTime(2026, 10, 3, 11, 40, 0), local);
    }

    [Fact]
    public void Conversion_rejects_non_utc_input()
    {
        var tokyo = TimeZoneInfo.FindSystemTimeZoneById("Asia/Tokyo");
        Assert.Throws<ArgumentException>(() =>
            UserContext.ConvertToLocal(new DateTime(2026, 10, 3, 2, 40, 0, DateTimeKind.Unspecified), tokyo));
    }
}
```

Create `SpotifyTracker.Tests/Services/UserContextDbTests.cs`:

```csharp
using Microsoft.Extensions.Logging.Abstractions;
using SpotifyTracker.Queries;
using SpotifyTracker.Services;
using SpotifyTracker.Tests.Fixtures;

namespace SpotifyTracker.Tests.Services;

[Collection(DbCollection.Name)]
public class UserContextDbTests(PostgresFixture pg)
{
    private UserContext NewContext() => new(new UserQueries(pg.Db), NullLogger<UserContext>.Instance);

    [Fact]
    public async Task Loads_the_primary_user_and_their_timezone()
    {
        var context = NewContext();

        var user = await context.EnsureLoadedAsync();

        Assert.Equal(Seed.MainUserId, user.Id);
        Assert.Same(user, context.User);
        Assert.Equal("America/Los_Angeles", context.TimeZone.Id);
        // 2026-10-03 02:40 UTC = 2026-10-02 19:40 PDT
        Assert.Equal(new DateTime(2026, 10, 2, 19, 40, 0),
            context.ToLocal(new DateTime(2026, 10, 3, 2, 40, 0, DateTimeKind.Utc)));
    }

    [Fact]
    public async Task Loading_twice_returns_the_same_user()
    {
        var context = NewContext();
        var first = await context.EnsureLoadedAsync();
        var second = await context.EnsureLoadedAsync();
        Assert.Same(first, second);
    }

    [Fact]
    public void Accessing_user_before_loading_throws()
    {
        var context = NewContext();
        Assert.Throws<InvalidOperationException>(() => context.User);
        Assert.Throws<InvalidOperationException>(() => context.TimeZone);
    }
}
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test SpotifyTracker.Tests/SpotifyTracker.Tests.csproj --filter "FullyQualifiedName~UserContext"`
Expected: build FAILS, because `UserContext` is not defined.

- [ ] **Step 3: Implement `UserContext`**

Create `Services/UserContext.cs`:

```csharp
using SpotifyTracker.Models;
using SpotifyTracker.Queries;

namespace SpotifyTracker.Services;

public sealed class NoUserException()
    : Exception("No Spotify user found in the database. Has the poller run?");

// "Which user, which timezone" for one request/circuit (registered as scoped).
// There is one user and no login today; this is the only class to change when login arrives.
public sealed class UserContext(UserQueries users, ILogger<UserContext> logger)
{
    public const string FallbackTimeZoneId = "America/Los_Angeles";

    private Task<UserInfo>? _loading;
    private UserInfo? _user;
    private TimeZoneInfo? _timeZone;

    public UserInfo User => _user ?? throw NotLoaded();
    public TimeZoneInfo TimeZone => _timeZone ?? throw NotLoaded();

    // Loads once; a failed load is retried on the next call instead of being cached.
    public Task<UserInfo> EnsureLoadedAsync(CancellationToken ct = default)
    {
        if (_loading is null || _loading.IsFaulted || _loading.IsCanceled)
            _loading = LoadAsync(ct);
        return _loading;
    }

    public DateTime ToLocal(DateTime utc) => ConvertToLocal(utc, TimeZone);

    public static DateTime ConvertToLocal(DateTime utc, TimeZoneInfo tz)
    {
        if (utc.Kind != DateTimeKind.Utc)
            throw new ArgumentException("Expected a UTC DateTime.", nameof(utc));
        return TimeZoneInfo.ConvertTimeFromUtc(utc, tz);
    }

    public static TimeZoneInfo ResolveTimeZone(string? id, ILogger logger)
    {
        if (!string.IsNullOrWhiteSpace(id))
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById(id);
            }
            catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
            {
                logger.LogWarning(ex, "Unknown timezone {TimeZoneId}; falling back to {Fallback}", id, FallbackTimeZoneId);
            }
        }
        else
        {
            logger.LogWarning("User has no timezone; falling back to {Fallback}", FallbackTimeZoneId);
        }
        return TimeZoneInfo.FindSystemTimeZoneById(FallbackTimeZoneId);
    }

    private async Task<UserInfo> LoadAsync(CancellationToken ct)
    {
        var user = await users.GetPrimaryUserAsync(ct) ?? throw new NoUserException();
        _timeZone = ResolveTimeZone(user.Timezone, logger);
        _user = user;
        return user;
    }

    private static InvalidOperationException NotLoaded() =>
        new("UserContext is not loaded; await EnsureLoadedAsync() first.");
}
```

`ILogger<T>` comes from `Microsoft.Extensions.Logging`, which the Web SDK's implicit usings already include.

- [ ] **Step 4: Run the tests to verify they pass**

Run: `dotnet test SpotifyTracker.Tests/SpotifyTracker.Tests.csproj --filter "FullyQualifiedName~UserContext"`
Expected: PASS, 9 tests (6 unit + 3 integration).

- [ ] **Step 5: Commit**

```bash
git add Services/UserContext.cs SpotifyTracker.Tests/Services/
git commit -m "feat: add UserContext for user and timezone resolution" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_01F2a57FTrQRjA9JFhk6ejcK"
```

---

### Task 6: Wire up the app, rebuild `/dashboard`, remove the old code

**Files:**
- Create: `Data/DbErrors.cs`
- Test: `SpotifyTracker.Tests/Data/DbErrorsTests.cs`, `SpotifyTracker.Tests/GuardTests.cs`
- Rewrite: `Program.cs`, `Components/Pages/Dashboard.razor`
- Modify: `Components/_Imports.razor`, `Components/Layout/NavMenu.razor`, `SpotifyTracker.csproj`, `appsettings.Development.json`
- Delete: `Data/ListeningDbContext.cs`, `Data/Models/` (all six files), `Models/Play.cs`, `Services/PlayHistoryService.cs`, `ConfigurationHelper.cs`, `Components/Pages/Counter.razor`, `Components/Pages/Weather.razor`

**Interfaces:**
- Consumes: `Db` (T3), `UserQueries` (T3), `PlayQueries`, `PlayRow` (T4), `UserContext`, `NoUserException` (T5), `TimeRange` (T2), `Durations` (T1).
- Produces: `SpotifyTracker.Data.DbErrors.IsUnavailable(Exception ex) : bool`. The finished `/dashboard` page.

- [ ] **Step 1: Write the guard test and the `DbErrors` tests**

Create `SpotifyTracker.Tests/GuardTests.cs`:

```csharp
using System.Text.RegularExpressions;

namespace SpotifyTracker.Tests;

// Cheap early warning over the app's source. The column grant in PostgresFixture is the real
// enforcement for refresh_token; this also catches timezone mistakes the DB can't see.
public class GuardTests
{
    private static readonly (string Pattern, string Why)[] Banned =
    [
        (@"refresh_token", "the web app must never read users.refresh_token"),
        (@"RefreshToken", "the web app must never read users.refresh_token"),
        (@"select\s+(\w+\.)?\*", "list columns explicitly; SELECT * could pull in refresh_token"),
        (@"\.ToLocalTime\(", "convert with UserContext.ToLocal; the server's timezone must not matter"),
        (@"DateTime\.Now\b", "use DateTime.UtcNow; the server's timezone must not matter"),
    ];

    private static readonly HashSet<string> ExcludedTopLevel =
        ["bin", "obj", "SpotifyTracker.Tests", ".idea", "docs"];

    [Fact]
    public void App_source_contains_no_banned_patterns()
    {
        var root = FindAppRoot();
        var files = Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
            .Where(f => f.EndsWith(".cs", StringComparison.Ordinal) || f.EndsWith(".razor", StringComparison.Ordinal))
            .Where(f => !ExcludedTopLevel.Contains(Path.GetRelativePath(root, f).Split(Path.DirectorySeparatorChar)[0]))
            .ToList();
        Assert.Contains(files, f => Path.GetFileName(f) == "Program.cs"); // the scan isn't vacuous

        var violations = (
            from file in files
            let text = File.ReadAllText(file)
            from banned in Banned
            where Regex.IsMatch(text, banned.Pattern, RegexOptions.IgnoreCase)
            select $"{Path.GetRelativePath(root, file)}: /{banned.Pattern}/ ({banned.Why})"
        ).ToList();

        Assert.True(violations.Count == 0, "Banned patterns in app source:\n" + string.Join("\n", violations));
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

Create `SpotifyTracker.Tests/Data/DbErrorsTests.cs`:

```csharp
using Npgsql;
using SpotifyTracker.Data;

namespace SpotifyTracker.Tests.Data;

public class DbErrorsTests
{
    private static PostgresException Pg(string sqlState) => new("test", "ERROR", "ERROR", sqlState);

    [Fact]
    public void Connection_failures_and_timeouts_are_outages()
    {
        Assert.True(DbErrors.IsUnavailable(new NpgsqlException("connection refused")));
        Assert.True(DbErrors.IsUnavailable(new TimeoutException()));
    }

    [Theory]
    [InlineData("08006")] // connection failure
    [InlineData("57P01")] // admin shutdown
    [InlineData("57P03")] // cannot connect now
    [InlineData("53300")] // too many connections
    public void Server_side_availability_errors_are_outages(string sqlState) =>
        Assert.True(DbErrors.IsUnavailable(Pg(sqlState)));

    [Theory]
    [InlineData(PostgresErrorCodes.InsufficientPrivilege)] // 42501: e.g. selecting refresh_token
    [InlineData(PostgresErrorCodes.UndefinedColumn)]       // 42703: schema changed under us
    [InlineData(PostgresErrorCodes.SyntaxError)]           // 42601
    public void Postgres_errors_about_the_query_are_bugs_not_outages(string sqlState) =>
        Assert.False(DbErrors.IsUnavailable(Pg(sqlState)));

    [Fact]
    public void Unrelated_exceptions_are_not_outages() =>
        Assert.False(DbErrors.IsUnavailable(new InvalidOperationException()));
}
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test SpotifyTracker.Tests/SpotifyTracker.Tests.csproj --filter "FullyQualifiedName~GuardTests|FullyQualifiedName~DbErrorsTests"`
Expected: build FAILS, because `DbErrors` is not defined. (Once `DbErrors` exists, `GuardTests` will still fail on `Data/ListeningDbContext.cs`, `Data/Models/User.cs` and `Components/Pages/Dashboard.razor` (`.ToLocalTime(`). The steps below fix that.)

- [ ] **Step 3: Implement `DbErrors`**

Create `Data/DbErrors.cs`:

```csharp
using Npgsql;

namespace SpotifyTracker.Data;

public static class DbErrors
{
    // True when the database couldn't be reached or refused service. False when Postgres
    // answered with an error about the query itself (bad SQL, permission denied): that's a bug.
    public static bool IsUnavailable(Exception ex) => ex switch
    {
        PostgresException pg => pg.SqlState.StartsWith("08", StringComparison.Ordinal)
                                || pg.SqlState is "53300" or "57P01" or "57P02" or "57P03",
        NpgsqlException => true,
        TimeoutException => true,
        _ => false,
    };
}
```

- [ ] **Step 4: Delete the old code**

```bash
git rm Data/ListeningDbContext.cs Data/Models/Album.cs Data/Models/Artist.cs Data/Models/Play.cs \
       Data/Models/Track.cs Data/Models/TrackArtist.cs Data/Models/User.cs \
       Models/Play.cs Services/PlayHistoryService.cs ConfigurationHelper.cs \
       Components/Pages/Counter.razor Components/Pages/Weather.razor
dotnet remove SpotifyTracker.csproj package Microsoft.EntityFrameworkCore.Design
dotnet remove SpotifyTracker.csproj package Npgsql.EntityFrameworkCore.PostgreSQL
```
Confirm `SpotifyTracker.csproj` still references `Npgsql.DependencyInjection` 10.0.3 and `Dapper` 2.1.89.

- [ ] **Step 5: Rewrite `Program.cs`**

Replace the whole file with:

```csharp
using SpotifyTracker.Components;
using SpotifyTracker.Data;
using SpotifyTracker.Queries;
using SpotifyTracker.Services;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Listening")
    ?? throw new InvalidOperationException(
        "Connection string 'ConnectionStrings:Listening' not found. Set it with: " +
        "dotnet user-secrets set \"ConnectionStrings:Listening\" " +
        "\"Host=...;Port=5432;Database=spotify_history;Username=spotifystats;Password=...\"");

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

// Read-only data access; the app connects as the spotifystats role.
builder.Services.AddNpgsqlDataSource(connectionString);
builder.Services.AddSingleton<Db>();
builder.Services.AddSingleton<UserQueries>();
builder.Services.AddSingleton<PlayQueries>();
builder.Services.AddScoped<UserContext>();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();
app.UseAntiforgery();
app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
```

- [ ] **Step 6: Add the namespaces to `Components/_Imports.razor`**

Append these lines to the end of the file:

```razor
@using SpotifyTracker.Domain
@using SpotifyTracker.Models
@using SpotifyTracker.Queries
@using SpotifyTracker.Services
```

- [ ] **Step 7: Rewrite `Components/Pages/Dashboard.razor`**

Replace the whole file with:

```razor
@page "/dashboard"
@using System.Globalization
@using SpotifyTracker.Data
@inject UserContext UserContext
@inject PlayQueries PlayQueries
@inject ILogger<Dashboard> Logger

<PageTitle>Spotify Dashboard</PageTitle>

<h1>Recently played</h1>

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
    <p class="text-muted">Last synced: @(UserContext.User.LastPolledAt is { } polled ? FormatLocal(polled) : "never")</p>

    if (_gapBeforeUtc is { } gap)
    {
        <div class="alert alert-warning">
            Some plays before @FormatLocal(gap) may be missing (Spotify only keeps the last 50).
        </div>
    }

    if (_plays.Count == 0)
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
                @foreach (var play in _plays)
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
}

@code {
    private enum LoadState { Loading, NoUser, Unavailable, Ready }

    private LoadState _state = LoadState.Loading;
    private IReadOnlyList<PlayRow> _plays = [];
    private DateTime? _gapBeforeUtc;

    protected override async Task OnInitializedAsync()
    {
        try
        {
            var user = await UserContext.EnsureLoadedAsync();
            _plays = await PlayQueries.GetRecentPlaysAsync(user.Id);

            var lastWeek = TimeRange.LastDays(7, UserContext.TimeZone, DateTime.UtcNow);
            var gaps = await PlayQueries.GetPossibleGapsAsync(user.Id, lastWeek);
            _gapBeforeUtc = gaps.Count > 0 ? gaps.Max(g => g.BeforeUtc) : null;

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

    private string FormatLocal(DateTime utc) =>
        UserContext.ToLocal(utc).ToString("MMM d, h:mm tt", CultureInfo.InvariantCulture);
}
```

Note: inside the `else { ... }` block, the nested `if` statements have **no** `@`. That's correct Razor for code-level statements, and adding `@` there is a compile error.

- [ ] **Step 8: Remove the template nav links**

In `Components/Layout/NavMenu.razor`, delete these two blocks (the Counter and Weather links), leaving Home and Dashboard:

```razor
        <div class="nav-item px-3">
            <NavLink class="nav-link" href="counter">
                <span class="bi bi-plus-square-fill-nav-menu" aria-hidden="true"></span> Counter
            </NavLink>
        </div>

        <div class="nav-item px-3">
            <NavLink class="nav-link" href="weather">
                <span class="bi bi-list-nested-nav-menu" aria-hidden="true"></span> Weather
            </NavLink>
        </div>
```

- [ ] **Step 9: Take the password out of `appsettings.Development.json`**

First confirm that user secrets hold the connection under the new key:
```bash
dotnet user-secrets list | grep -c '^ConnectionStrings:Listening = '
```
Expected: `1`. If it's `0`, stop and ask the user to run `dotnet user-secrets set "ConnectionStrings:Listening" "<connection string>"` themselves. Don't copy the password into any command or file.

Then replace the whole file with:

```json
{
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning"
    }
  }
}
```

The file stays git-ignored, so this change is local only.

- [ ] **Step 10: Run the whole suite and the build**

Run: `dotnet build SpotifyTracker.csproj && dotnet test SpotifyTracker.Tests/SpotifyTracker.Tests.csproj`
Expected: build succeeds with 0 errors, and all tests PASS (14 Durations + 13 TimeRange + 2 UserQueries + 19 PlayQueries + 9 UserContext + 9 DbErrors + 1 Guard = 67).
If the guard test fails, its message lists the file and pattern. Fix the app source, not the guard.

- [ ] **Step 11: Commit**

```bash
git add -A
git status --short   # appsettings.Development.json and prod.dump must NOT be listed
git commit -m "feat: rebuild dashboard on the new data layer, remove EF scaffolding" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_01F2a57FTrQRjA9JFhk6ejcK"
```

---

### Task 7: Verify against the real database

**Files:** none changed (fix-ups go in whichever task's files they belong to).

**Interfaces:**
- Consumes: the running app from Task 6.
- Produces: evidence that `/dashboard` renders real data in Pacific time.

- [ ] **Step 1: Start the app in Development (user secrets load only in Development)**

```bash
ASPNETCORE_ENVIRONMENT=Development dotnet run --project SpotifyTracker.csproj --no-launch-profile --urls http://127.0.0.1:5199
```
Run it in the background. Expected log: `Now listening on: http://127.0.0.1:5199`. A warning about not finding the HTTPS port is expected and harmless here.

- [ ] **Step 2: Fetch the page and check the first row**

```bash
curl -s http://127.0.0.1:5199/dashboard | grep -A7 '<tbody>' | head -9
```
Expected: a row with song, artist, album, an `m:ss` length and a time like `Oct 2, 7:40 PM`. No "—" in the Artist column (live data has a primary artist for every track).

Compare the time with the database (read-only role, password from user secrets):
```bash
PGPASSWORD='<password from user secrets>' psql -h 10.42.79.19 -U spotifystats -d spotify_history -XAt \
  -c "select to_char(played_at at time zone 'America/Los_Angeles', 'Mon FMDD, FMHH12:MI AM') from plays order by played_at desc limit 1"
```
Expected: the same local time as the first table row.

- [ ] **Step 3: Check the error state**

Stop the app, then start it again with a connection string pointing at a closed port:
```bash
ASPNETCORE_ENVIRONMENT=Development ConnectionStrings__Listening='Host=127.0.0.1;Port=1;Database=x;Username=x;Password=x;Timeout=3' \
  dotnet run --project SpotifyTracker.csproj --no-launch-profile --urls http://127.0.0.1:5199
curl -s http://127.0.0.1:5199/dashboard | grep -o "Can't reach the database right now[^<]*"
```
Expected: `Can't reach the database right now. Try reloading.` Stop the app afterwards.

- [ ] **Step 4: Record completion**

Nothing to commit unless Steps 2–3 needed a fix. Report the curl output from Steps 2 and 3, and the final `dotnet test` summary.
