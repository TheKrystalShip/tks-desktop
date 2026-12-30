using TheKrystalShip.Desktop.Bubble;
using TheKrystalShip.Desktop.Captures;
using TheKrystalShip.Desktop.Clipboards;
using TheKrystalShip.Desktop.Linux;
using TheKrystalShip.Desktop.Notices;
using TheKrystalShip.Desktop.Screen;
using TheKrystalShip.Desktop.Stop;
using TheKrystalShip.Desktop.Waiting;
using TheKrystalShip.Desktop.Windows;

namespace TheKrystalShip.Desktop;

/// <summary>
/// A desktop, as the list of its parts. Without the first ones the agent does not work at all. One of the others that is null is not there on this desktop, and
/// what rests on it is not offered to the model: no part answers for something it cannot do.
/// </summary>
public sealed record Platform : IDisposable
{
    /// <summary>The desktop's name, for the log.</summary>
    public required string Name { get; init; }

    /// <summary>The system and its version, as people call it.</summary>
    public required string System { get; init; }

    public required IScreen Screen { get; init; }

    public required IWindows Windows { get; init; }

    public required IHands Hands { get; init; }

    public required IPrograms Programs { get; init; }

    /// <summary>Starts listening for the person's double Escape, and for whatever else pulls the stop here.</summary>
    public required Func<EmergencyStop, IDisposable> Watch { get; init; }

    /// <summary>Where the bubble is shown.</summary>
    public IBubbleSurface? Bubble { get; init; }

    public INames? Names { get; init; }

    public IArranger? Arranger { get; init; }

    /// <summary>The window manager's own, where it lays the windows out itself. A desktop has this or <see cref="Arranger"/>.</summary>
    public ITiles? Tiles { get; init; }

    /// <summary>The system's clipboard, by which the assistant has one of its own.</summary>
    public IClipboard? Clipboard { get; init; }

    public IMedia? Media { get; init; }

    public IVideo? Video { get; init; }

    /// <summary>Where the outline of a capture is shown.</summary>
    public IOutlineSurface? Outline { get; init; }

    public IBin? Bin { get; init; }

    /// <summary>What goes on by itself on the computer and can be waited for.</summary>
    public IReadOnlyList<IGoingOn> GoingOn { get; init; } = [];

    /// <summary>What the system tells of programs that end, of calls and of windows that ask for attention.</summary>
    public Signs Signs { get; init; } = new();

    /// <summary>The notifications of the system, for an agent that runs without the app.</summary>
    public Func<INoticeSource>? Notices { get; init; }

    /// <summary>The keys that open the system's list of notifications, where one that is clicked leads to what it is of; null where there is no such list.</summary>
    public IReadOnlyList<string>? NoticeKeys { get; init; }

    /// <summary>What the parts hold between them, let go of in this order.</summary>
    public IReadOnlyList<IDisposable> Holds { get; init; } = [];

    /// <summary>This desktop, or why the agent has none.</summary>
    /// <exception cref="PlatformNotSupportedException">The agent has no way to work it; the message says why.</exception>
    public static Platform Here()
    {
        if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 19041))
            return WindowsDesktop.Make();
        if (OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("tks-desktop works on Windows 10 from version 2004 on.");
        return OperatingSystem.IsLinux() ? LinuxDesktops.Here() : throw new PlatformNotSupportedException("tks-desktop works on Windows and on Linux with X11.");
    }

    /// <summary>Which desktop it is and what is not there, for the log.</summary>
    public string Told()
    {
        var missing = ((string, object?)[])
            [("bubble", Bubble), ("names", Names), ("arranging", Arranger ?? (object?)Tiles), ("clipboard", Clipboard), ("media", Media), ("video", Video), ("outline", Outline), ("recycle bin", Bin), ("waiting", GoingOn.Count > 0 ? GoingOn : null), ("notifications", Notices)];
        var without = string.Join(", ", missing.Where(m => m.Item2 is null).Select(m => m.Item1));
        return $"The desktop is {Name}{(without.Length == 0 ? "" : $", without: {without}")}.";
    }

    public void Dispose()
    {
        foreach (var held in Holds)
            held.Dispose();
    }
}
