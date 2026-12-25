using System.Text.Json;
using System.Text.Json.Serialization;

namespace TheKrystalShip.Desktop.App;

/// <summary>What the voice page tells the app (<c>voice/src/appLink.js</c>); the kind says which of the rest is there.</summary>
public sealed record FromPage(string Kind, string? State = null, bool Muted = false, bool Talking = false, double Level = 0, string? Text = null);

/// <summary>What the app tells the voice page.</summary>
public sealed record ToPage(string Kind, bool Muted = false)
{
    /// <summary>The person pulled the emergency stop: what is being said is no longer wanted either.</summary>
    public static readonly ToPage Hush = new("hush");

    public static ToPage Mute(bool muted) => new("mute", muted);
}

/// <summary>What the front answers of its health: whether the harness holds the agent.</summary>
public sealed record FrontHealth(bool Registered);

/// <summary>What the front answers of speech: whether it hears now.</summary>
public sealed record SpeechHealth(bool Hear);

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(FromPage))]
[JsonSerializable(typeof(ToPage))]
[JsonSerializable(typeof(FrontHealth))]
[JsonSerializable(typeof(SpeechHealth))]
public sealed partial class AppJson : JsonSerializerContext;
