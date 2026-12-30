using System.Runtime.InteropServices;
using System.Runtime.Versioning;

using TheKrystalShip.Desktop.Linux.Common;
using TheKrystalShip.Desktop.Waiting;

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
        var session = Bus.Session();
        var clipboard = new XClipboard(eyes);
        var motion = new Motion(session);
        var names = session is null ? null : new AtSpiNames(session);
        var windows = new XWindows(eyes);
        var runs = new ProcRuns();
        return new Platform
        {
            Name = "X11",
            System = RuntimeInformation.OSDescription,
            Screen = new XScreen(eyes, cover),
            Windows = windows,
            Hands = hands,
            Programs = new MenuPrograms(),
            Watch = stop => new Watches(new XWatch(stop), new StopSocket(stop)),
            Bubble = new XBubble(cover, motion),
            Names = names,
            Clipboard = clipboard,
            Tiles = I3Socket(eyes) is { } i3 ? new I3(i3) : null,
            Media = session is null ? null : new Mpris(session),
            Video = new FfmpegVideo(),
            Outline = new XOutline(motion),
            GoingOn = Waits.Of(windows),
            Signs = new Signs { Runs = runs, Calls = PulseCalls.There ? new PulseCalls(runs) : null, Attention = new XAttention(eyes, windows), Folders = Waits.Folders(), Drives = Devices.Drives, Headsets = PulseCalls.There ? PulseSinks.Now : null, Power = Devices.Power, Internet = new Network().Now, Printing = new CupsJobs() },
            Notices = session is null ? null : () => new NoticeBus(session),
            Holds = [hands, clipboard, .. names is null ? (IDisposable[])[] : [names, session!]],
        };
    }

    // i3 says on the desktop where it can be spoken to.
    private static string? I3Socket(XEyes eyes)
    {
        lock (eyes.Gate)
            return eyes.Properties.Text(eyes.Root, "I3_SOCKET_PATH").TrimEnd('\0') is { Length: > 0 } there && File.Exists(there) ? there : null;
    }

    private sealed class Watches(XWatch keys, StopSocket button) : IDisposable
    {
        public void Dispose()
        {
            keys.Dispose();
            button.Dispose();
        }
    }
}
