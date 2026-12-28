using TheKrystalShip.Desktop.Bubble;

namespace TheKrystalShip.Desktop.App;

/// <summary>How the bubble shows where the voice stands: whole while it hears, faded while it does not, and with the crossed microphone when that is the person's doing.</summary>
/// <param name="Faded">What is said now is not heard.</param>
/// <param name="Mark">The microphone is crossed out.</param>
/// <param name="Talking">The person is speaking.</param>
/// <param name="Avatar">What the one in the bubble does, where there is one.</param>
public readonly record struct VoiceStanding(bool Faded, bool Mark, bool Talking, AvatarPose Avatar)
{
    /// <summary>Before the page has said anything: the models are loading.</summary>
    public static VoiceStanding Of(FromPage? told, bool muted)
    {
        var faded = muted || told is { Stuck: true } || told?.State is not ("listening" or "capturing" or "reading");
        var talking = told is { Talking: true } && !muted;
        return new(faded, muted || told?.State is "denied" or "unavailable", talking,
            faded ? AvatarPose.Sleeps : told!.Saying ? AvatarPose.Talks : talking ? AvatarPose.Hears : told.Working ? AvatarPose.Works : AvatarPose.Rests);
    }
}
