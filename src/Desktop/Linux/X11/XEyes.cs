using System.Runtime.Versioning;

namespace TheKrystalShip.Desktop.Linux.X11;

/// <summary>
/// The connection everything is read over, by whoever holds its lock. Input has one of its own, so letting go of the keys at an emergency stop never waits
/// for a picture being taken.
/// </summary>
[SupportedOSPlatform("linux")]
internal sealed class XEyes
{
    public XEyes()
    {
        Display = X.Connect();
        Root = X.XDefaultRootWindow(Display);
        Properties = new XProperties(Display);
    }

    public Lock Gate { get; } = new();

    public nint Display { get; }

    public nint Root { get; }

    public XProperties Properties { get; }
}
