using Microsoft.Extensions.Time.Testing;
using SpotifyTracker.Auth;

namespace SpotifyTracker.Tests.Auth;

public class LoginThrottleTests
{
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 10, 2, 12, 0, 0, TimeSpan.Zero));
    private LoginThrottle NewThrottle() => new(_clock);

    private static void Fail(LoginThrottle t, string id, int times)
    {
        for (var i = 0; i < times; i++) t.RecordFailure(id);
    }

    [Fact]
    public void Four_failures_do_not_lock()
    {
        var t = NewThrottle();
        Fail(t, "main-user", 4);
        Assert.False(t.IsLocked("main-user", out _));
    }

    [Fact]
    public void Fifth_failure_locks_for_15_minutes()
    {
        var t = NewThrottle();
        Fail(t, "main-user", 5);
        Assert.True(t.IsLocked("main-user", out var remaining));
        Assert.Equal(TimeSpan.FromMinutes(15), remaining);
    }

    [Fact]
    public void Lock_expires_after_15_minutes_and_the_count_starts_over()
    {
        var t = NewThrottle();
        Fail(t, "main-user", 5);
        _clock.Advance(TimeSpan.FromMinutes(15));
        Assert.False(t.IsLocked("main-user", out _));
        Fail(t, "main-user", 4);
        Assert.False(t.IsLocked("main-user", out _));
    }

    [Fact]
    public void Success_resets_the_count()
    {
        var t = NewThrottle();
        Fail(t, "main-user", 4);
        t.RecordSuccess("main-user");
        Fail(t, "main-user", 4);
        Assert.False(t.IsLocked("main-user", out _));
    }

    [Fact]
    public void Profiles_are_independent()
    {
        var t = NewThrottle();
        Fail(t, "main-user", 5);
        Assert.False(t.IsLocked("fresh-user", out _));
    }

    [Fact]
    public void Failure_after_an_expired_lock_without_a_check_starts_fresh()
    {
        var t = NewThrottle();
        Fail(t, "main-user", 5);
        _clock.Advance(TimeSpan.FromMinutes(16));
        t.RecordFailure("main-user"); // no IsLocked call in between
        Assert.False(t.IsLocked("main-user", out _));
    }

    [Fact]
    public void Concurrent_failures_still_lock()
    {
        var t = NewThrottle();
        Parallel.For(0, 50, _ => t.RecordFailure("main-user"));
        Assert.True(t.IsLocked("main-user", out _));
    }

    [Fact]
    public async Task EnterAsync_serializes_attempts_for_the_same_profile()
    {
        var t = NewThrottle();
        var first = await t.EnterAsync("main-user");

        var second = t.EnterAsync("main-user");
        await Task.Delay(100);
        Assert.False(second.IsCompleted);

        first.Dispose();
        using var _ = await second.WaitAsync(TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task EnterAsync_does_not_block_other_profiles()
    {
        var t = NewThrottle();
        using var main = await t.EnterAsync("main-user");

        using var fresh = await t.EnterAsync("fresh-user").WaitAsync(TimeSpan.FromSeconds(5));
    }
}
