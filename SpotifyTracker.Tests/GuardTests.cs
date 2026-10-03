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
        (@"\b\w+\.\*", "list columns explicitly; a column-list wildcard like t.* could pull in refresh_token"),
        (@"DateTime\.Now\b", "use DateTime.UtcNow; the server's timezone must not matter"),
        (@"DateTime\.Today\b", "use the user's local date via TimeRange; the server's timezone must not matter"),
        (@"DateTimeOffset\.Now\b", "use DateTime.UtcNow; the server's timezone must not matter"),
        (@"TimeZoneInfo\.Local\b", "use the user's timezone from UserContext; the server's timezone must not matter"),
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
