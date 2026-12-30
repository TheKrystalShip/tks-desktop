using System.Text.Json;

using TheKrystalShip.Desktop.Screen;

namespace TheKrystalShip.Desktop.App;

/// <summary>What the app keeps from one start to the next.</summary>
/// <param name="Accent">The accent of the palette the person sees: the bubble takes it while the page, which has the palette, is still loading.</param>
/// <param name="Monitor">The number of the monitor the bubble stands on.</param>
/// <param name="SpeechMemory">What of <see cref="SpeechTuning"/> the person chose; null where they did not.</param>
/// <param name="SpeechThreads">The same.</param>
/// <param name="SpeechRate">The same.</param>
/// <param name="Folder">What of <see cref="Selection"/> the person chose, or the first start did; null where nobody has.</param>
/// <param name="Model">The same.</param>
/// <param name="Hearing">The same.</param>
/// <param name="Turn">The same.</param>
/// <param name="Online">The same.</param>
/// <param name="Agents">What is kept of each agent that answered, by its id.</param>
/// <param name="IndexSpeed">The passages a second this card indexed the last time; null before the first with its model.</param>
/// <param name="Finding">What of <see cref="Selection"/> the person chose; null where they did not.</param>
/// <param name="Other">The computer that was found, whether it answers or not.</param>
/// <param name="ChecksUpdates">Whether a newer version of the app is asked for by itself; null until the person says so.</param>
/// <param name="Match">What they set of <see cref="Selection.Match"/>, by the model.</param>
public sealed record Remembered(
    IReadOnlyList<byte>? Accent = null, int Monitor = 1, bool? SpeechMemory = null, int? SpeechThreads = null, int? SpeechRate = null,
    string? Folder = null, string? Model = null, string? Hearing = null, string? Turn = null, string? Online = null, IReadOnlyDictionary<string, AgentKept>? Agents = null,
    double? IndexSpeed = null, string? Finding = null, IReadOnlyDictionary<string, double>? Match = null, OtherComputer? Other = null, bool? ChecksUpdates = null)
{
    /// <summary>What is kept of an agent, which is nothing before it answered.</summary>
    public AgentKept Agent(string id) => Agents?.GetValueOrDefault(id) ?? new AgentKept();

    public Remembered With(string id, AgentKept agent) => this with { Agents = new Dictionary<string, AgentKept>(Agents ?? new Dictionary<string, AgentKept>()) { [id] = agent } };

    /// <summary>How near a passage has to come with a model.</summary>
    public double MatchOf(string finding) => Match?.TryGetValue(finding, out var set) == true ? set : Selection.MatchAtFirst;

    public Remembered WithMatch(string finding, double match) => this with { Match = new Dictionary<string, double>(Match ?? new Dictionary<string, double>()) { [finding] = match } };

    private const string Unread = ".unread";

    /// <summary>What was kept, or nothing when there is no file or it does not read.</summary>
    public static Remembered Read(string file)
    {
        try
        {
            return JsonSerializer.Deserialize(File.ReadAllText(file), AppJson.Default.Remembered) ?? new();
        }
        catch (JsonException ex)
        {
            // What the person chose is not written over: it stays beside the new one.
            DesktopApp.Log($"{file} does not read, and stands beside it as {Unread}: {ex.Message}");
            File.Copy(file, file + Unread, overwrite: true);
            return new();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new();
        }
    }

    public void Write(string file)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, JsonSerializer.Serialize(this, AppJson.Default.Remembered));
    }

    /// <summary>The monitor that is meant, or the first while it is not connected.</summary>
    public MonitorInfo On(IReadOnlyList<MonitorInfo> monitors) => monitors.FirstOrDefault(m => m.Number == Monitor) ?? monitors[0];

    /// <summary>A colour as the bubble takes it; null for what is none.</summary>
    public static (byte R, byte G, byte B)? Colour(IReadOnlyList<byte>? accent) => accent is [var r, var g, var b] ? (r, g, b) : null;
}

/// <summary>What is kept of another company's agent.</summary>
/// <param name="Set">What the person chose of what it lets be set, by its own ids.</param>
/// <param name="Options">What it let be set when it answered last: it is asked while it runs alone, and can be chosen from while it does not.</param>
public sealed record AgentKept(IReadOnlyDictionary<string, string>? Set = null, IReadOnlyList<OutsideOptionTold>? Options = null)
{
    /// <summary>The options, with what was chosen since in them.</summary>
    public IReadOnlyList<OutsideOptionTold> Chosen => [.. (Options ?? []).Select(o => Set?.GetValueOrDefault(o.Id) is { } value ? o with { Value = value } : o)];
}
