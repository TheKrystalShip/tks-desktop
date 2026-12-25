namespace TheKrystalShip.Desktop.App;

/// <summary>How the bubble shows where the voice stands: whole while it hears, faded while it does not, and with the crossed microphone when that is the person's doing.</summary>
/// <param name="Faded">What is said now is not heard.</param>
/// <param name="Mark">The microphone is crossed out.</param>
/// <param name="Talking">The person is speaking.</param>
public readonly record struct VoiceStanding(bool Faded, bool Mark, bool Talking)
{
    /// <summary>Before the page has said anything: the models are loading.</summary>
    public static VoiceStanding Of(FromPage? told, bool muted) => new(
        muted || told?.State is not ("listening" or "capturing" or "reading"),
        muted || told?.State is "denied" or "unavailable",
        told is { Talking: true } && !muted);
}
