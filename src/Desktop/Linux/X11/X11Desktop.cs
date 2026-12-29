using System.Runtime.InteropServices;
using System.Runtime.Versioning;

using TheKrystalShip.Desktop.Linux.Common;

namespace TheKrystalShip.Desktop.Linux.X11;

/// <summary>What a desktop on X11 is made of, whichever it is.</summary>
[SupportedOSPlatform("linux")]
internal static class X11Desktop
{
    public static Platform Make()
    {
        var cover = new Cover();
        var eyes = new XEyes();
        var hands = new XHands();
        return new Platform
        {
            Name = "X11",
            System = RuntimeInformation.OSDescription,
            Screen = new XScreen(eyes, cover),
            Windows = new XWindows(eyes),
            Hands = hands,
            Programs = new MenuPrograms(),
            Watch = stop => new XWatch(stop),
            Bubble = new XBubble(cover),
            Holds = [hands],
        };
    }
}
