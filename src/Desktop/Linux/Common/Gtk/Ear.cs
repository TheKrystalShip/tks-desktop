using TheKrystalShip.Desktop.App;

namespace TheKrystalShip.Desktop.Linux.Common.Gtk;

/// <summary>The program that takes what the computer plays out of the microphone (<c>ear.conf</c>).</summary>
internal static class Ear
{
    private const string PipeWire = "/usr/bin/pipewire";

    /// <summary>Null where the computer's sound is not PipeWire's. The assistant then does not listen while it speaks.</summary>
    public static StackProgram? Program => File.Exists(PipeWire) ? new StackProgram("ear", PipeWire, $"-c \"{Path.Combine(AppContext.BaseDirectory, "ear.conf")}\"") : null;
}
