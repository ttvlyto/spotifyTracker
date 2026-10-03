# Profiles: family profile picker with PINs

**Date:** 2026-10-02
**Status:** Draft, awaiting review
**Sub-project:** 0.5, inserted after the foundation and before the stats dashboard
**Builds on:** `feature/foundation` (spec `2026-10-02-foundation-design.md`)

## Purpose

SpotifyTracker started as a single-user app. Now a few family members will use it on
the home network. The owner onboards each of them with `spotify-poller login` (after
adding them to the Spotify developer-dashboard allowlist), so the poller already
collects their plays into `users` / `plays`. The web app has to show each person their
own data, and it must not show anyone else's data without their PIN.

When this sub-project is done:

- Opening the site shows a "Who's listening?" picker listing every configured profile.
- Picking a profile and entering its PIN logs that person in for 30 days on that
  device. The login slides: each visit pushes the expiry out again.
- Every page shows only the logged-in person's data. "Switch profile" logs out.
- The owner sets PINs with a helper command. PINs are stored only as salted hashes in
  the app's config. The database stays read-only and the poller is unchanged.
- A new user no longer gets a false "plays may be missing" notice from their very
  first poll.

## Threat model (what the PIN is for)

The PIN keeps family members out of each other's profiles on a home network. It is
**not** protection for exposure to the public internet:

- A 4–8 digit PIN is guessable, and only the lockout slows guessing.
- On plain `http://` on the LAN, the PIN crosses the network unencrypted.

Exposing the site beyond the home network requires a different design (Spotify OAuth
login and HTTPS). That is out of scope here.

## Decisions

| Decision | Choice | Why |
|---|---|---|
| Identity | Profile picker + per-profile PIN | Family-only, home network; owner onboards everyone |
| Who sets PINs | The owner, via `dotnet run -- hash-pin` | Keeps the DB read-only; no "unclaimed profile" problem |
| PIN storage | `Profiles:<spotify_id>:PinHash` in app configuration (user secrets in dev, env vars / local settings file elsewhere) | Small, owner-managed, nothing new in the DB |
| Hashing | `Microsoft.AspNetCore.Identity.PasswordHasher<T>` (PBKDF2, salted; in the ASP.NET Core shared framework) | Standard and well-tested; no new package |
| Session | ASP.NET Core cookie authentication; no Identity user store | Built in; only one claim is needed |
| Lockout | 5 consecutive failures → that profile is locked for 15 minutes; in memory | Family scale; resets on restart, which is acceptable |
| Profile key | `users.spotify_id` | Stable and readable; matches what the poller writes |

## User flows

**Family member**
1. Any page while logged out → redirect to `/profiles` (the "Who's listening?" picker).
   The picker shows the display name of each configured profile, falling back to
   `spotify_id` when there is no display name, sorted by name.
2. Clicking a profile → `/profiles/{spotifyId}`, a PIN form.
3. Correct PIN → cookie set → redirect to `ReturnUrl` if it is a local URL, otherwise
   to `/dashboard`.
4. The header shows "Signed in as <name>" and a **Switch profile** button. The button
   POSTs to `/logout`, which clears the cookie and redirects to `/profiles`.

**Owner adding a person**
1. Allowlist them in the Spotify developer dashboard, then run `spotify-poller login`
   and have them sign in.
2. Run `dotnet run -- list-users`. It prints `spotify_id` and `display_name` for every
   user (read-only, no secrets).
3. Run `dotnet run -- hash-pin`. It prompts for the PIN twice without echoing it,
   validates that it is 4–8 digits, and prints the hash plus the exact command to run:
   `dotnet user-secrets set "Profiles:<spotify_id>:PinHash" "<hash>"`.
4. Run that command. The profile appears on the picker without a restart, because
   configuration reloads on change.

Removing a person's `Profiles:<spotify_id>` entry hides them from the picker and ends
their existing sessions on their next request.

## Architecture

```
Program.cs                      -- "hash-pin" / "list-users" commands before the web host starts;
                                   cookie auth, fallback "require authenticated user" policy,
                                   anonymous: /profiles*, /logout, /Error, /not-found, static assets
Auth/ProfileOptions.cs          -- binds Profiles:<spotify_id>:PinHash (IOptionsMonitor)
Auth/PinHasher.cs               -- Hash(pin), Verify(hash, pin); IsValidPin(pin): 4–8 ASCII digits
Auth/LoginThrottle.cs           -- per-spotify_id failure count + lock-until; uses TimeProvider
Auth/ProfileDirectory.cs        -- configured profiles ∩ DB users → list for the picker; lookup by spotify_id
Auth/SessionValidator.cs        -- cookie OnValidatePrincipal: user still exists and still has a PIN, else reject
Queries/UserQueries.cs          -- + GetUserByIdAsync(Guid), + GetUsersBySpotifyIdsAsync(IReadOnlyCollection<string>);
                                   − GetPrimaryUserAsync
Queries/PlayQueries.cs          -- possible-gap queries skip each user's first poll batch
Services/UserContext.cs         -- user id from the authenticated principal → GetUserByIdAsync
Components/Pages/Profiles.razor     -- /profiles picker  (anonymous)
Components/Pages/ProfileLogin.razor -- /profiles/{spotifyId} PIN form, POST handler (anonymous)
Auth/LogoutEndpoint.cs              -- minimal-API POST /logout (antiforgery-validated) → SignOutAsync → /profiles
Components/Layout/MainLayout.razor  -- "Signed in as …" + Switch profile form
```

### Units

**`PinHasher`**: wraps `PasswordHasher<ProfileUser>`, where `ProfileUser` is a marker
type. `Verify` returns false on a malformed or empty hash instead of throwing.
`IsValidPin` accepts exactly 4–8 characters, all in `0`–`9`.

**`ProfileOptions` / `ProfileDirectory`**:
- `ProfileOptions` is a dictionary `spotify_id → PinHash`, read through
  `IOptionsMonitor` so changes apply without a restart.
- `ProfileDirectory.ListAsync()` loads the DB users whose `spotify_id` is configured
  (`GetUsersBySpotifyIdsAsync`) and returns `(UserId, SpotifyId, DisplayName)` items.
- Configured IDs with no DB row, and entries with a blank hash, are skipped. Each one
  is logged once per distinct problem, as a warning that names the `spotify_id` and
  never the hash.

**`LoginThrottle`**: a singleton with thread-safe, per-`spotify_id` state.
- `IsLocked(id, out TimeSpan remaining)`.
- `RecordFailure(id)`: the 5th consecutive failure sets the lock to now + 15 min.
- `RecordSuccess(id)` clears the state.
- An expired lock clears the count.
- It uses `TimeProvider`, so tests can drive the clock.

**Login handler** (`ProfileLogin.razor`, static SSR form with antiforgery). It checks,
in order:
1. The profile is unknown or not configured → redirect to `/profiles`.
2. The profile is locked → "Too many tries. Try again in N minutes." The PIN is not
   checked.
3. The PIN is not 4–8 digits → "PIN is 4–8 digits." This does not count as a failure.
4. `Verify` fails → `RecordFailure` and "Wrong PIN." The response gives no
   tries-remaining hint.
5. Success → `RecordSuccess`, then `SignInAsync` with a single claim:
   `ClaimTypes.NameIdentifier = users.id`. The PIN and hash never appear in logs.

**Cookie**:
- name `.SpotifyTracker.Profile`
- `HttpOnly`, `SameSite=Lax`, `SecurePolicy=SameAsRequest` (LAN http)
- sliding expiration, 30 days
- `LoginPath=/profiles`
- Data-protection keys use the ASP.NET Core default location (the user profile), so
  cookies survive restarts.

**`SessionValidator`** (`CookieAuthenticationEvents.OnValidatePrincipal`): on each
request it parses the `users.id` claim and loads the user. If the claim is malformed,
the user no longer exists, or their `spotify_id` no longer has a configured hash, it
calls `RejectPrincipal()` and signs out, which redirects to `/profiles`. One small
query per request is acceptable at this data size.

**`UserContext`**: the public surface (`EnsureLoadedAsync`, `User`, `TimeZone`,
`ToLocal`) is unchanged. It now reads the user ID from the current `HttpContext.User`
through `IHttpContextAccessor`; the pages are static SSR. No authenticated user, or
`GetUserByIdAsync` returning null, throws `NoUserException`. With the session validator
in place this "can't happen" in practice, but the existing page handling still covers
it. The "first poll-enabled user" fallback is removed.

**Gap query fix**: both possible-gap queries exclude the batch whose `inserted_at`
equals the user's earliest `inserted_at`. A full first poll means "new user", not "lost
plays". This matches the poller, which doesn't report a gap when `last_played_at` is
null.

**Authorization**:
- A fallback policy requires an authenticated user on every endpoint.
- `/profiles`, `/profiles/{spotifyId}`, `/logout`, `/Error`, `/not-found` and the static
  assets (`MapStaticAssets().AllowAnonymous()`) allow anonymous access, so the picker
  has its CSS.
- No page shows another user's data. Every query already takes the `userId` from
  `UserContext`.

## Error handling

| Situation | Behavior |
|---|---|
| Wrong PIN | "Wrong PIN." Counts toward the lockout |
| Locked | "Too many tries. Try again in N minutes." (rounded up) |
| PIN not 4–8 digits | "PIN is 4–8 digits." Not counted |
| Unknown / unconfigured profile in URL | Redirect to `/profiles` |
| No profiles configured | Picker says "No profiles set up yet. Run `dotnet run -- hash-pin`." |
| Configured ID with no DB user, or blank or malformed hash | Not listed; warning logged with the ID only |
| DB unreachable on picker or login | "Can't reach the database right now. Try reloading." (same `DbErrors` rule as the dashboard) |
| Cookie for a removed user or profile | Signed out, redirected to `/profiles` |
| `hash-pin` with mismatched or invalid PIN | Message and non-zero exit; nothing printed as a hash |

## Testing

**Unit tests**
- `PinHasher`:
  - a hash/verify round trip
  - a wrong PIN
  - an empty or malformed hash returns false
  - two hashes of the same PIN differ (salted)
  - `IsValidPin` boundaries: 3, 4, 8 and 9 digits, non-digits, and full-width digits
- `LoginThrottle`, with `FakeTimeProvider` from `Microsoft.Extensions.TimeProvider.Testing`:
  - 4 failures don't lock and 5 do
  - a success resets the count
  - the lock expires after 15 minutes
  - profiles are independent of each other
- `ProfileDirectory` filtering: blank hash and missing DB user. This is an integration
  test against the fixture.

**Integration tests** (existing Testcontainers fixture)
- Seed changes:
  - the main user gets an earlier 3-play first batch, so the existing 50-play batch is
    still a genuine gap
  - a third user, "Fresh User", whose only batch is a full 50-play first poll
- `GetUserByIdAsync`: a hit, a miss, and no `refresh_token` column needed.
- `GetUsersBySpotifyIdsAsync` returns only the requested IDs.
- Gap queries:
  - "Fresh User" has no gaps
  - the main user still has exactly the one 50-play gap
  - the existing range tests stay green

**Full-app tests** (`WebApplicationFactory<Program>` against the fixture DB as
`spotifystats`, with test profile hashes injected as config; adds
`Microsoft.AspNetCore.Mvc.Testing`)
- GET `/dashboard` while anonymous → redirect to `/profiles`.
- The picker lists exactly the configured profiles with DB rows.
- A wrong PIN shows "Wrong PIN.", and 5 wrong PINs lock the profile, after which the
  correct PIN is refused.
- The correct PIN → redirect → `/dashboard` contains the logged-in user's track names
  and **none of the other user's**, in both directions.
- The "—" and "No plays yet." states render. This closes foundation Review Focus 4/5.
- POST `/logout` clears the session, and `/dashboard` redirects again.
- A removed profile: after the config entry is deleted, the next request is signed out.
- A non-local `ReturnUrl` is ignored (no open redirect).

The guard test keeps its current rules. App code must not log PIN values. Review
checks this, since a regex can't reliably catch it.

## Out of scope

- Spotify OAuth login in the web app
- HTTPS and hosting
- Self-service PIN setting or reset
- Per-user admin pages
- Exposure to the public internet (see Threat model)
- Changes to the poller or the DB grants

The production column grant from the foundation spec is still pending, and it is still
the owner's action.
