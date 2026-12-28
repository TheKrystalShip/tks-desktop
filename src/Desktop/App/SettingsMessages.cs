using System.Text.Json;
using System.Text.Json.Serialization;

using TheKrystalShip.Desktop.Tools;

namespace TheKrystalShip.Desktop.App;

/// <summary>What the settings page asks of the app (<c>voice/src/settings/appSettings.js</c>); the kind says which of the rest is there.</summary>
public sealed record FromSettings(string Kind, int Number = 0, bool On = false, string? Program = null);

/// <summary>A monitor as the person picks one.</summary>
public sealed record MonitorChoice(int Number, int Width, int Height);

/// <summary>What the app holds of its settings, told whole when the page opens and after each change: the page shows what is and not what was asked for.</summary>
/// <param name="Version">The app's.</param>
/// <param name="Model">The file of the model, without its ending.</param>
/// <param name="Monitor">The one the bubble stands on.</param>
/// <param name="Terminals">Whether terminals are off limits; null when the person's own list has no such group.</param>
/// <param name="Programs">The programs the person keeps the assistant out of.</param>
/// <param name="Open">The programs that are open and not among them.</param>
/// <param name="Speech">What the speech daemon runs with.</param>
/// <param name="Restarting">The assistant's programs are starting again.</param>
public sealed record ToSettings(
    string Version, string Model, IReadOnlyList<MonitorChoice> Monitors, int Monitor, bool StartsWithWindows, bool? Terminals,
    IReadOnlyList<ChosenProgram> Programs, IReadOnlyList<ChosenProgram> Open, SpeechTuning Speech, bool Restarting)
{
    [JsonPropertyOrder(-1)]
    public string Kind => "settings";
}

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(FromSettings))]
[JsonSerializable(typeof(ToSettings))]
public sealed partial class SettingsJson : JsonSerializerContext;
