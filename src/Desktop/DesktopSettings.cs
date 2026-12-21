using System.Globalization;

namespace TheKrystalShip.Desktop;

/// <summary>What the agent runs with, read from the variables the harness gives it (<c>Assistant:Agents:&lt;id&gt;:Environment</c>).</summary>
public sealed record DesktopSettings
{
    /// <summary><c>TKS_DESKTOP_HARNESS</c>: where the harness listens, told when the person pulls the stop.</summary>
    public Uri Harness { get; init; } = new("http://127.0.0.1:8082");

    /// <summary><c>TKS_DESKTOP_AGENT</c>: the id the harness knows this agent by.</summary>
    public string Agent { get; init; } = "desktop";

    /// <summary><c>TKS_DESKTOP_TERMINALS</c>: whether the agent may use a terminal.</summary>
    public bool Terminals { get; init; }

    /// <summary><c>TKS_DESKTOP_CHAT_TITLE</c>: the title of the page the person talks to the agent on, which the agent never uses.</summary>
    public string ChatTitle { get; init; } = "Assistant";

    /// <summary><c>TKS_DESKTOP_PICTURE</c>: the size a screenshot is made to fit, <c>1600x1200</c>.</summary>
    public (int Width, int Height) Picture { get; init; } = (1600, 1200);

    /// <summary><c>TKS_DESKTOP_ACCENT</c>: the bubble's colour, <c>#40A0C0</c>.</summary>
    public (byte R, byte G, byte B) Accent { get; init; } = (0x40, 0xA0, 0xC0);

    /// <summary>The settings <paramref name="variable"/> answers, each its default when it is not set.</summary>
    /// <exception cref="FormatException">A variable holds something that is not what it is for.</exception>
    public static DesktopSettings From(Func<string, string?> variable)
    {
        var settings = new DesktopSettings();
        T Read<T>(string name, T otherwise, Func<string, T?> parse)
            where T : struct =>
            variable(name) is not { Length: > 0 } text ? otherwise : parse(text) ?? throw new FormatException($"{name} is '{text}', which it cannot be.");

        return settings with
        {
            Harness = variable("TKS_DESKTOP_HARNESS") is not { Length: > 0 } address
                ? settings.Harness
                : Uri.TryCreate(address, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https"
                    ? new Uri(address)
                    : throw new FormatException($"TKS_DESKTOP_HARNESS is '{address}', which is not an http address."),
            Agent = variable("TKS_DESKTOP_AGENT") is { Length: > 0 } agent ? agent : settings.Agent,
            ChatTitle = variable("TKS_DESKTOP_CHAT_TITLE") is { Length: > 0 } title ? title : settings.ChatTitle,
            Terminals = Read<bool>("TKS_DESKTOP_TERMINALS", settings.Terminals, t => bool.TryParse(t, out var on) ? on : null),
            Picture = Read<(int, int)>("TKS_DESKTOP_PICTURE", settings.Picture, t =>
                t.Split('x') is [var w, var h] && int.TryParse(w, out var width) && int.TryParse(h, out var height) && width >= 320 && height >= 240
                    ? (width, height)
                    : null),
            Accent = Read<(byte, byte, byte)>("TKS_DESKTOP_ACCENT", settings.Accent, t =>
                t is ['#', .. { Length: 6 } hex] && int.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var rgb)
                    ? ((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb)
                    : null),
        };
    }
}
