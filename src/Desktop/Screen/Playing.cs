namespace TheKrystalShip.Desktop.Screen;

/// <summary>What can be asked of a program that plays something.</summary>
[Flags]
public enum MediaActs
{
    None = 0,
    Play = 1,
    Pause = 2,
    Next = 4,
    Previous = 8,
}

/// <summary>Something that plays on the computer, or is paused, as its program tells the system.</summary>
/// <param name="Source">What the system knows its program by.</param>
/// <param name="Number">Which one of its program's it is, from 0.</param>
/// <param name="Program">What a person calls the program.</param>
/// <param name="Title">The song's or the video's name; empty when the program does not say.</param>
/// <param name="Artist">Who made it; empty when the program does not say.</param>
/// <param name="Plays">Whether it plays now.</param>
/// <param name="Meant">Whether it is the one the system takes the person to mean, as their keyboard's keys do.</param>
/// <param name="Can">What its program does at this moment when it is asked.</param>
public sealed record Playing(string Source, int Number, string Program, string Title, string Artist, bool Plays, bool Meant, MediaActs Can)
{
    /// <summary>How far it is; null when the program does not say.</summary>
    public TimeSpan? Position { get; init; }

    /// <summary>How long it is; null for what has no end, and when the program does not say.</summary>
    public TimeSpan? Length { get; init; }

    private const int Longest = 60;

    /// <summary>Its name and its maker, in the words of the model's text. A web page writes both.</summary>
    public string Called
    {
        get
        {
            var (title, artist) = (Cut(Title), Cut(Artist));
            return (title.Length, artist.Length) switch { (0, _) => "something without a name", (_, 0) => $"'{title}'", _ => $"'{title}' by {artist}" };
        }
    }

    private static string Cut(string text) => ComputerState.Plain(text).Trim() is var plain && plain.Length > Longest ? plain[..Longest] + "…" : plain;

    /// <summary>What plays, or else what is paused and meant, for the text beside a person's message; empty when nothing is.</summary>
    public static string Told(IReadOnlyList<Playing> all) =>
        all.Where(p => p.Plays).ToList() is { Count: > 0 } now ? $"Playing: {string.Join("; ", now.Take(3).Select(p => $"{p.Called}, in {p.Program}"))}."
        : all.FirstOrDefault(p => p.Meant) is { } paused ? $"Paused: {paused.Called}, in {paused.Program}."
        : "";

    /// <summary>
    /// The one an act is for: of the program that was named, or of all. What plays comes before what is paused; to play, the one the system takes the
    /// person to mean comes first, whichever it is.
    /// </summary>
    public static Playing? For(MediaActs act, string? program, IReadOnlyList<Playing> all) =>
        all.Where(p => string.IsNullOrWhiteSpace(program) || Of(p, program.Trim()))
            .OrderByDescending(p => act == MediaActs.Play ? p.Meant : p.Plays).ThenByDescending(p => p.Meant).FirstOrDefault();

    // A person says the page, "Spotify", as often as the browser it is in.
    private static bool Of(Playing playing, string program) =>
        playing.Program.Contains(program, StringComparison.OrdinalIgnoreCase) || program.Contains(playing.Program, StringComparison.OrdinalIgnoreCase)
        || playing.Source.Contains(program, StringComparison.OrdinalIgnoreCase);
}
