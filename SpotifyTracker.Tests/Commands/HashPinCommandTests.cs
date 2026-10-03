using System.Text.RegularExpressions;
using SpotifyTracker.Auth;
using SpotifyTracker.Commands;

namespace SpotifyTracker.Tests.Commands;

public class HashPinCommandTests
{
    private static Func<string, string?> Answers(params string?[] answers)
    {
        var queue = new Queue<string?>(answers);
        return _ => queue.Dequeue();
    }

    [Fact]
    public void Extra_arguments_are_rejected()
    {
        Assert.Equal(2, HashPinCommand.Run(["hash-pin", "x"]));
    }

    [Fact]
    public void Matching_valid_pins_print_a_verifiable_hash_and_the_command()
    {
        var output = new StringWriter();

        var exit = HashPinCommand.Execute(Answers("2468", " 2468 "), output);

        Assert.Equal(0, exit);
        var hash = Regex.Match(output.ToString(), "^Hash: (\\S+)$", RegexOptions.Multiline).Groups[1].Value;
        Assert.True(PinHasher.Verify(hash, "2468"));
        Assert.Contains("dotnet user-secrets set \"Profiles:<spotify_id>:PinHash\" \"" + hash + "\"", output.ToString());
    }

    [Fact]
    public void Mismatched_pins_fail_without_printing_a_hash()
    {
        var output = new StringWriter();
        Assert.Equal(1, HashPinCommand.Execute(Answers("2468", "2469"), output));
        Assert.Contains("PINs don't match.", output.ToString());
        Assert.DoesNotContain("Hash:", output.ToString());
    }

    [Fact]
    public void Invalid_pin_fails_before_asking_again()
    {
        var output = new StringWriter();
        Assert.Equal(1, HashPinCommand.Execute(Answers("12"), output)); // a second read would throw: queue empty
        Assert.Contains("PIN must be 4–8 digits.", output.ToString());
    }
}
