using Npgsql;
using SpotifyTracker.Data;
using Testcontainers.PostgreSql;

namespace SpotifyTracker.Tests.Fixtures;

// One throwaway postgres:17.11 (schema.sql's \restrict lines need psql >= 17.6) per test run. The app's queries run as spotifystats with the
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

    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17.11")
        .Build();

    public NpgsqlDataSource AppDataSource { get; private set; } = null!;
    public Db Db { get; private set; } = null!;
    public string AppConnectionString { get; private set; } = "";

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
        AppConnectionString = appConnectionString;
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
