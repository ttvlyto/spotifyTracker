using System.Text;
using SpotifyTracker.Auth;

namespace SpotifyTracker.Commands;

// `dotnet run -- hash-pin`: asks for a PIN twice (not echoed) and prints its hash for the Profiles config.
public static class HashPinCommand
{
    public static int Run(string[] args)
    {
        if (args.Length != 1)
        {
            Console.Error.WriteLine("hash-pin takes no arguments.");
            return 2;
        }
        return Execute(ReadHidden, Console.Out);
    }

    public static int Execute(Func<string, string?> readPin, TextWriter output)
    {
        var pin = readPin("PIN (4–8 digits): ")?.Trim();
        if (!PinHasher.IsValidPin(pin))
        {
            output.WriteLine("PIN must be 4–8 digits.");
            return 1;
        }

        if (readPin("Repeat PIN: ")?.Trim() != pin)
        {
            output.WriteLine("PINs don't match.");
            return 1;
        }

        var hash = PinHasher.Hash(pin!);
        output.WriteLine($"Hash: {hash}");
        output.WriteLine("Store it for a profile with:");
        output.WriteLine($"  dotnet user-secrets set \"Profiles:<spotify_id>:PinHash\" \"{hash}\"");
        output.WriteLine("Or, outside Development, set the environment variable Profiles__<spotify_id>__PinHash (needs an app restart),");
        output.WriteLine("or add it under \"Profiles\" in appsettings.Production.json.");
        output.WriteLine("Tip: start the command with a space so it stays out of shell history.");
        output.WriteLine("Find spotify_ids with: dotnet run -- list-users");
        return 0;
    }

    // Prompts go to stderr so stdout carries only the result (scripts can capture the hash line).
    private static string? ReadHidden(string prompt)
    {
        Console.Error.Write(prompt);
        if (Console.IsInputRedirected) return Console.ReadLine();

        var pin = new StringBuilder();
        while (true)
        {
            var key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Enter)
            {
                Console.Error.WriteLine();
                return pin.ToString();
            }
            if (key.Key == ConsoleKey.Backspace)
            {
                if (pin.Length > 0) pin.Length--;
                continue;
            }
            if (!char.IsControl(key.KeyChar)) pin.Append(key.KeyChar);
        }
    }
}
