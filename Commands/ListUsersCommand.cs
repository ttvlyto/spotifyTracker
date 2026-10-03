using SpotifyTracker.Auth;
using SpotifyTracker.Models;
using SpotifyTracker.Queries;

namespace SpotifyTracker.Commands;

// `dotnet run -- list-users`: every user's spotify_id and display name, and whether a PIN is configured.
public static class ListUsersCommand
{
    public static async Task<int> RunAsync(IServiceProvider services, TextWriter output)
    {
        var users = await services.GetRequiredService<UserQueries>().ListUsersAsync();
        var withPin = services.GetRequiredService<ProfileDirectory>().ConfiguredHashes().Keys.ToHashSet(StringComparer.Ordinal);
        foreach (var line in Format(users, withPin))
            output.WriteLine(line);
        return 0;
    }

    public static IEnumerable<string> Format(IEnumerable<UserInfo> users, IReadOnlySet<string> withPin)
    {
        yield return "spotify_id\tdisplay_name\tPIN";
        foreach (var user in users)
            yield return $"{user.SpotifyId}\t{user.DisplayName ?? "(none)"}\t{(withPin.Contains(user.SpotifyId) ? "set" : "not set")}";
    }
}
