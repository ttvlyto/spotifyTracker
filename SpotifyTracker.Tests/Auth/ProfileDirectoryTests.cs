using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using SpotifyTracker.Auth;
using SpotifyTracker.Queries;
using SpotifyTracker.Tests.Fixtures;

namespace SpotifyTracker.Tests.Auth;

[Collection(DbCollection.Name)]
public class ProfileDirectoryTests(PostgresFixture pg)
{
    private static readonly string ValidHash = PinHasher.Hash("1234");

    private (ProfileDirectory Directory, IConfigurationRoot Config) NewDirectory(Dictionary<string, string?> settings)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        return (new ProfileDirectory(new UserQueries(pg.Db), config, NullLogger<ProfileDirectory>.Instance), config);
    }

    private (ProfileDirectory Directory, IConfigurationRoot Config, CapturingLogger Logger) NewDirectoryWithCapturingLogger(Dictionary<string, string?> settings)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var logger = new CapturingLogger();
        return (new ProfileDirectory(new UserQueries(pg.Db), config, logger), config, logger);
    }

    private sealed class CapturingLogger : ILogger<ProfileDirectory>
    {
        public List<(LogLevel Level, string Message)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            var message = formatter(state, exception);
            Entries.Add((logLevel, message));
        }
    }

    [Fact]
    public async Task Lists_configured_profiles_sorted_by_name_with_spotify_id_fallback()
    {
        var (directory, _) = NewDirectory(new()
        {
            ["Profiles:quiet-user:PinHash"] = ValidHash,
            ["Profiles:main-user:PinHash"] = ValidHash,
            ["Profiles:fresh-user:PinHash"] = ValidHash,
        });

        var profiles = await directory.ListAsync();

        Assert.Equal(new[] { "Fresh User", "Main User", "quiet-user" }, profiles.Select(p => p.DisplayName));
        Assert.Equal(Seed.MainUserId, profiles.Single(p => p.SpotifyId == "main-user").UserId);
    }

    [Fact]
    public async Task Blank_malformed_and_unknown_profiles_are_hidden()
    {
        var (directory, _) = NewDirectory(new()
        {
            ["Profiles:main-user:PinHash"] = ValidHash,
            ["Profiles:disabled-user:PinHash"] = "",
            ["Profiles:fresh-user:PinHash"] = "not-a-hash",
            ["Profiles:ghost-user:PinHash"] = ValidHash, // no such user in the DB
        });

        var profiles = await directory.ListAsync();

        Assert.Equal(new[] { "main-user" }, profiles.Select(p => p.SpotifyId));
        Assert.Equal(new[] { "ghost-user", "main-user" }, directory.ConfiguredHashes().Keys.Order());
    }

    [Fact]
    public async Task Config_keys_must_match_the_spotify_id_exactly()
    {
        var (directory, _) = NewDirectory(new() { ["Profiles:MAIN-USER:PinHash"] = ValidHash });
        Assert.Empty(await directory.ListAsync());
        Assert.Null(await directory.FindAsync("main-user"));
    }

    [Fact]
    public async Task Empty_config_lists_nothing()
    {
        var (directory, _) = NewDirectory(new());
        Assert.Empty(await directory.ListAsync());
    }

    [Fact]
    public async Task Find_returns_a_configured_profile_and_its_hash()
    {
        var (directory, _) = NewDirectory(new() { ["Profiles:main-user:PinHash"] = ValidHash });

        var profile = await directory.FindAsync("main-user");

        Assert.Equal(new Profile(Seed.MainUserId, "main-user", "Main User"), profile);
        Assert.True(PinHasher.Verify(directory.PinHashFor("main-user"), "1234"));
    }

    [Fact]
    public async Task Find_returns_null_for_an_unconfigured_user()
    {
        var (directory, _) = NewDirectory(new() { ["Profiles:main-user:PinHash"] = ValidHash });
        Assert.Null(await directory.FindAsync("fresh-user"));
    }

    [Fact]
    public async Task FindByUserId_stops_matching_once_the_hash_is_removed()
    {
        var (directory, config) = NewDirectory(new() { ["Profiles:main-user:PinHash"] = ValidHash });
        Assert.NotNull(await directory.FindByUserIdAsync(Seed.MainUserId));

        config["Profiles:main-user:PinHash"] = "";

        Assert.Null(await directory.FindByUserIdAsync(Seed.MainUserId));
    }

    [Fact]
    public async Task Warnings_fire_once_name_the_profile_and_never_include_the_hash()
    {
        var ghostHash = PinHasher.Hash("5678");
        var malformedHash = "AQAAAAEAACcQ-malformed-secret";

        var (directory, _, logger) = NewDirectoryWithCapturingLogger(new()
        {
            ["Profiles:main-user:PinHash"] = ValidHash,
            ["Profiles:ghost-user:PinHash"] = ghostHash,
            ["Profiles:fresh-user:PinHash"] = malformedHash,
        });

        // Call methods that trigger warnings
        await directory.ListAsync();
        await directory.ListAsync();
        directory.ConfiguredHashes();
        directory.ConfiguredHashes();

        // Assert exactly 2 Warning entries
        var warnings = logger.Entries.Where(e => e.Level == LogLevel.Warning).ToList();
        Assert.Equal(2, warnings.Count);

        // Assert messages contain the profile names
        var warningMessages = warnings.Select(w => w.Message).ToList();
        Assert.Contains(warningMessages, m => m.Contains("fresh-user"));
        Assert.Contains(warningMessages, m => m.Contains("ghost-user"));

        // Assert no warning contains any hash
        foreach (var (level, message) in logger.Entries)
        {
            if (level == LogLevel.Warning)
            {
                Assert.DoesNotContain(ghostHash, message);
                Assert.DoesNotContain(malformedHash, message);
                Assert.DoesNotContain(ValidHash, message);
            }
        }
    }
}
