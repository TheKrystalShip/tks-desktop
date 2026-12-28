namespace TheKrystalShip.Desktop.App;

/// <summary>What the person may tune of the speech daemon. It reads its settings as it starts, so a change starts it again, and it alone.</summary>
/// <param name="KeepMemory">Whether the recogniser keeps its working memory on the card between recordings.</param>
/// <param name="Threads">The processor threads that work out whether the person has finished.</param>
/// <param name="Rate">How fast it speaks, in percent of the voice's own pace.</param>
public sealed record SpeechTuning(bool KeepMemory, int Threads, int Rate)
{
    private const string KeepVariable = "Speech__KeepMemory", ThreadsVariable = "Speech__TurnThreads", RateVariable = "Speech__SpeechRate";

    /// <summary>What the person chose; where they did not, what <c>settings.env</c> says, and else the daemon's own, with the card's memory left to the model.</summary>
    public static SpeechTuning Of(Remembered chosen, IReadOnlyDictionary<string, string> settings) => new(
        chosen.SpeechMemory ?? (settings.TryGetValue(KeepVariable, out var keep) && bool.TryParse(keep, out var kept) && kept),
        chosen.SpeechThreads ?? Number(settings, ThreadsVariable, 2),
        chosen.SpeechRate ?? Number(settings, RateVariable, 100));

    private static int Number(IReadOnlyDictionary<string, string> settings, string name, int otherwise) =>
        settings.TryGetValue(name, out var text) && int.TryParse(text, out var number) ? number : otherwise;

    /// <summary>The settings with this in them.</summary>
    public IReadOnlyDictionary<string, string> In(IReadOnlyDictionary<string, string> settings) => new Dictionary<string, string>(settings, StringComparer.Ordinal)
    {
        [KeepVariable] = KeepMemory ? "true" : "false", [ThreadsVariable] = $"{Threads}", [RateVariable] = $"{Rate}",
    };
}
