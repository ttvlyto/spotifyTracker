using SpotifyTracker.Auth;
using SpotifyTracker.Models;
using SpotifyTracker.Queries;

namespace SpotifyTracker.Services;

public sealed class NoUserException()
    : Exception("No Spotify user found in the database. Has the poller run?");

// "Which user, which timezone" for one request (registered as scoped).
// The user is whoever signed in with a profile PIN (see Auth/ProfileClaims).
public sealed class UserContext(UserQueries users, IHttpContextAccessor httpContextAccessor, ILogger<UserContext> logger)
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
        var userId = ProfileClaims.GetUserId(httpContextAccessor.HttpContext?.User) ?? throw new NoUserException();
        var user = await users.GetUserByIdAsync(userId, ct) ?? throw new NoUserException();
        _timeZone = ResolveTimeZone(user.Timezone, logger);
        _user = user;
        return user;
    }

    private static InvalidOperationException NotLoaded() =>
        new("UserContext is not loaded; await EnsureLoadedAsync() first.");
}
