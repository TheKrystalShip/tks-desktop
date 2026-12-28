using System.Text.Json;
using System.Text.Json.Serialization;

namespace TheKrystalShip.Desktop.App;

/// <summary>What the voice page tells the app (<c>voice/src/appLink.js</c>); the kind says which of the rest is there.</summary>
/// <param name="Accent">The palette's accent: red, green and blue.</param>
/// <param name="Sides">Where the words beside the bubble stand on the page.</param>
/// <param name="Card">Where the last exchange stands on it, while it shows.</param>
public sealed record FromPage(
    string Kind, string? State = null, bool Muted = false, bool Talking = false, double Level = 0, string? Text = null,
    IReadOnlyList<byte>? Accent = null, IReadOnlyList<PagePlace>? Sides = null, PagePlace? Card = null);

/// <summary>A place on the page, in its own pixels.</summary>
public sealed record PagePlace(double X, double Y, double Width, double Height);

/// <summary>What the app tells the voice page.</summary>
public sealed record ToPage(string Kind, bool Muted = false, string? Over = null, double? X = null, double? Y = null)
{
    /// <summary>The person pulled the emergency stop: what is being said is no longer wanted either.</summary>
    public static readonly ToPage Hush = new("hush");

    public static ToPage Mute(bool muted) => new("mute", muted);

    /// <summary>What the person's mouse is on now.</summary>
    public static ToPage Point(PointerOver over) => new("point", Over: over switch
    {
        PointerOver.Bubble => "bubble",
        PointerOver.Side => "side",
        PointerOver.Card => "card",
        _ => "",
    });

    /// <summary>The person pressed the card, at a place of the page.</summary>
    public static ToPage Press(double x, double y) => new("press", X: x, Y: y);
}

/// <summary>What the front answers of its health: whether the harness holds the agent.</summary>
public sealed record FrontHealth(bool Registered);

/// <summary>What the front answers of speech: whether it hears now.</summary>
public sealed record SpeechHealth(bool Hear, bool? Loaded = null);

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(FromPage))]
[JsonSerializable(typeof(ToPage))]
[JsonSerializable(typeof(Remembered))]
[JsonSerializable(typeof(FrontHealth))]
[JsonSerializable(typeof(SpeechHealth))]
public sealed partial class AppJson : JsonSerializerContext;
