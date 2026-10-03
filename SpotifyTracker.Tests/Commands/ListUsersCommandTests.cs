using SpotifyTracker.Commands;
using SpotifyTracker.Models;

namespace SpotifyTracker.Tests.Commands;

public class ListUsersCommandTests
{
    [Fact]
    public void Formats_one_tab_separated_line_per_user_with_pin_status()
    {
        var users = new[]
        {
            new UserInfo { SpotifyId = "main-user", DisplayName = "Main User" },
            new UserInfo { SpotifyId = "quiet-user", DisplayName = null },
        };

        var lines = ListUsersCommand.Format(users, new HashSet<string> { "main-user" }).ToList();

        Assert.Equal(new[]
        {
            "spotify_id\tdisplay_name\tPIN",
            "main-user\tMain User\tset",
            "quiet-user\t(none)\tnot set",
        }, lines);
    }
}
