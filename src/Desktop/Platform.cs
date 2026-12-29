using System.Runtime.Versioning;

using TheKrystalShip.Desktop.Bubble;
using TheKrystalShip.Desktop.Captures;
using TheKrystalShip.Desktop.Linux;
using TheKrystalShip.Desktop.Screen;
using TheKrystalShip.Desktop.Stop;
using TheKrystalShip.Desktop.Windows;

namespace TheKrystalShip.Desktop;

/// <summary>The parts of the agent the system it runs on supplies.</summary>
/// <param name="Desktop">The screen and the input.</param>
/// <param name="Bubble">Where the bubble is shown.</param>
/// <param name="Watch">Starts listening for the person's double Escape.</param>
/// <param name="Outline">Where the outline of a capture is shown; null on a system whose screen is not captured for the person.</param>
public sealed record Platform(IDesktop Desktop, IBubbleSurface Bubble, Func<EmergencyStop, IDisposable> Watch, IOutlineSurface? Outline = null)
{
    /// <summary>This system's, or why there is none.</summary>
    /// <exception cref="PlatformNotSupportedException">The agent has no way to work this desktop; the message says why.</exception>
    public static Platform Here()
    {
        if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 19041))
            return new Platform(new WindowsDesktop(), new BubbleWindow(), WatchWindows, new OutlineWindows());
        if (OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("tks-desktop works on Windows 10 from version 2004 on.");
        if (!OperatingSystem.IsLinux())
            throw new PlatformNotSupportedException("tks-desktop works on Windows and on Linux with X11.");
        // Under Wayland the X server shows and hears only the programs that still use X, so what it offers would be half a desktop.
        if (Environment.GetEnvironmentVariable("XDG_SESSION_TYPE") == "wayland" || Environment.GetEnvironmentVariable("WAYLAND_DISPLAY") is { Length: > 0 })
            throw new PlatformNotSupportedException("This session runs Wayland, which tks-desktop does not work: it needs an X11 session.");
        var cover = new Cover();
        return new Platform(new XDesktop(cover), new XBubble(cover), WatchX);
    }

    [SupportedOSPlatform("windows10.0.19041")]
    private static KeyboardWatch WatchWindows(EmergencyStop stop) => new(stop);

    [SupportedOSPlatform("linux")]
    private static XWatch WatchX(EmergencyStop stop) => new(stop);
}
