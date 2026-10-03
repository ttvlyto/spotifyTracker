namespace SpotifyTracker.Auth;

// In-memory lockout per profile: MaxFailures consecutive wrong PINs lock it for LockDuration.
// State is lost on restart, which is acceptable at family scale.
public sealed class LoginThrottle(TimeProvider clock)
{
    public const int MaxFailures = 5;
    public static readonly TimeSpan LockDuration = TimeSpan.FromMinutes(15);

    private readonly Lock _gate = new();
    private readonly Dictionary<string, (int Failures, DateTimeOffset? LockedUntil)> _state = new(StringComparer.Ordinal);

    public bool IsLocked(string profileId, out TimeSpan remaining)
    {
        lock (_gate)
        {
            if (_state.TryGetValue(profileId, out var s) && s.LockedUntil is { } until)
            {
                var now = clock.GetUtcNow();
                if (now < until)
                {
                    remaining = until - now;
                    return true;
                }
                _state.Remove(profileId);
            }
            remaining = TimeSpan.Zero;
            return false;
        }
    }

    public void RecordFailure(string profileId)
    {
        lock (_gate)
        {
            var now = clock.GetUtcNow();
            var s = _state.GetValueOrDefault(profileId);
            if (s.LockedUntil is { } until)
            {
                if (now < until) return; // already locked
                s = default;             // lock expired: start over
            }
            var failures = s.Failures + 1;
            _state[profileId] = failures >= MaxFailures ? (0, now + LockDuration) : (failures, null);
        }
    }

    public void RecordSuccess(string profileId)
    {
        lock (_gate) _state.Remove(profileId);
    }
}
