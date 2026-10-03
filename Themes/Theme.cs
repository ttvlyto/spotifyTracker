namespace SpotifyTracker.Themes;

// The nine colors every theme defines. Order matches the CSS variables and the playground.
public sealed record ThemeColors
{
    public string Surface { get; init; } = "";
    public string SurfaceRaised { get; init; } = "";
    public string Border { get; init; } = "";
    public string Text { get; init; } = "";
    public string TextMuted { get; init; } = "";
    public string Accent { get; init; } = "";
    public string ChartBar { get; init; } = "";
    public string Warning { get; init; } = "";
    public string Danger { get; init; } = "";

    public IEnumerable<(string Name, string Value)> All() =>
    [
        (nameof(Surface), Surface), (nameof(SurfaceRaised), SurfaceRaised), (nameof(Border), Border),
        (nameof(Text), Text), (nameof(TextMuted), TextMuted), (nameof(Accent), Accent),
        (nameof(ChartBar), ChartBar), (nameof(Warning), Warning), (nameof(Danger), Danger),
    ];
}

// One entry of themes.json.
public sealed record Theme
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public bool Dark { get; init; }
    public ThemeColors Colors { get; init; } = new();
}
