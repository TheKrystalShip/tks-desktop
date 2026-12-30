using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

using TheKrystalShip.Desktop.Captures;

namespace TheKrystalShip.Desktop.App;

/// <summary>What the voice page tells the app (<c>voice/src/appLink.js</c>); the kind says which of the rest is there.</summary>
/// <param name="Working">A request is at work.</param>
/// <param name="Saying">The assistant is heard.</param>
/// <param name="Stuck">It stands beside the bubble why the assistant cannot answer.</param>
/// <param name="Accent">The palette's accent: red, green and blue.</param>
/// <param name="Sides">Where the words beside the bubble stand on the page.</param>
/// <param name="Card">Where the last exchange stands on it, while it shows.</param>
/// <param name="Voice">Where the speaker at the bubble's foot does.</param>
/// <param name="Stop">Where the stop does.</param>
/// <param name="Crosses">Where those of the card stand that end a wait.</param>
/// <param name="Count">How many things are waited for.</param>
/// <param name="Place">What was pressed is about: a file, a game's address, or what the app gets.</param>
public sealed record FromPage(
    string Kind, string? State = null, bool Muted = false, bool Talking = false, double Level = 0, string? Text = null,
    IReadOnlyList<byte>? Accent = null, IReadOnlyList<PagePlace>? Sides = null, PagePlace? Card = null,
    bool Working = false, bool Saying = false, bool Stuck = false, PagePlace? Voice = null, PagePlace? Stop = null,
    IReadOnlyList<PagePlace>? Crosses = null, int Count = 0, string? Place = null);

/// <summary>A place on the page, in its own pixels.</summary>
public sealed record PagePlace(double X, double Y, double Width, double Height);

/// <summary>What the app tells the voice page.</summary>
public sealed record ToPage(
    string Kind, bool Muted = false, string? Over = null, double? X = null, double? Y = null, string? Words = null, IReadOnlyList<PageAct>? Acts = null, bool? Failed = null,
    bool? On = null, string? Still = null, string? Detail = null, int? Row = null, IReadOnlyList<Getting>? Things = null)
{
    /// <summary>The person pulled the emergency stop: what is being said is no longer wanted either.</summary>
    public static readonly ToPage Hush = new("hush");

    public static ToPage Mute(bool muted) => new("mute", muted);

    /// <summary>What the person's mouse is on now, and which cross of the card.</summary>
    public static ToPage Point(PointerOver over, int cross = -1) => new("point", Row: cross < 0 ? null : cross, Over: over switch
    {
        PointerOver.Bubble => "bubble",
        PointerOver.Side => "side",
        PointerOver.Card => "card",
        PointerOver.Voice => "voice",
        PointerOver.Stop => "stop",
        _ => "",
    });

    /// <summary>The person pressed something of the page, at a place of it.</summary>
    public static ToPage Press(double x, double y) => new("press", X: x, Y: y);

    /// <summary>Why the assistant does not answer, which stands until something is done about it.</summary>
    /// <param name="why">Null for a request that failed by itself.</param>
    public static ToPage Cannot(Cannot? why) => new("cannot", Words: why?.Words, Acts: why?.Acts, Failed: true);

    /// <summary>What keeps the assistant from answering for a while, shown to whoever points at the bubble; null once it is over.</summary>
    public static ToPage Busy(string? words) => new("busy", Words: words, Acts: words is null ? null : [new(PageAct.StopIndexing, "Stop indexing")]);

    /// <summary>The screen is being recorded, or is no longer.</summary>
    public static ToPage Records(bool on) => new("records", On: on);

    /// <summary>What was captured, for whoever points at the bubble: the file's name, a small picture of it, how long it is and what it weighs.</summary>
    public static ToPage Captured(CaptureTold told)
    {
        var weight = told.Bytes < 1_000_000 ? $"{Math.Max(1, told.Bytes / 1000)} KB" : (told.Bytes / 1e6).ToString("0.0", CultureInfo.InvariantCulture) + " MB";
        return new("captured", Words: Path.GetFileName(told.Path), Still: told.Still is null ? null : "data:image/png;base64," + Convert.ToBase64String(told.Still),
            Detail: told.Seconds is { } seconds ? $"{Math.Max(1, (int)Math.Round(seconds))} s, {weight}" : weight, On: told.Seconds is not null);
    }

    /// <summary>Whether nobody was at the computer as something that was waited for ended.</summary>
    public static ToPage Away(bool on) => new("away", On: on);

    /// <summary>What the app gets itself now.</summary>
    public static ToPage Gets(DownloadStanding standing) => new("gets", Things: standing.Running ? [.. standing.Parts.Where(p => !p.Done).Select(Getting.Of)] : []);

    /// <summary>Something was done about why it did not answer.</summary>
    public static readonly ToPage Can = new("cannot");
}

/// <summary>Something the app gets itself, as a row of what is waited for.</summary>
public sealed record Getting(string Id, string Name, string How, int Percent)
{
    public static Getting Of(PartStanding part)
    {
        var large = part.Bytes >= 1_000_000_000;
        string Size(long bytes) => large ? (bytes / 1e9).ToString("0.0", CultureInfo.InvariantCulture) : (bytes / 1_000_000).ToString(CultureInfo.InvariantCulture);
        return new(part.Id, part.Name, $"{Product.Name} · {Size(part.Got)} of {Size(part.Bytes)} {(large ? "GB" : "MB")}", (int)(part.Got * 100 / Math.Max(1, part.Bytes)));
    }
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
[JsonSerializable(typeof(OutsideTold))]
[JsonSerializable(typeof(Release))]
public sealed partial class AppJson : JsonSerializerContext;
