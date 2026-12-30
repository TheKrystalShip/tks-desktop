using System.Runtime.Versioning;

using TheKrystalShip.Desktop.App;
using TheKrystalShip.Desktop.Linux.Common;
using TheKrystalShip.Desktop.Linux.Common.Gtk;

namespace TheKrystalShip.Desktop.Linux.X11;

/// <summary>What the app is made of on X11, whichever desktop it is.</summary>
[SupportedOSPlatform("linux")]
internal static class X11App
{
    public static AppParts Make(string title, string kept)
    {
        GtkApp.Open();
        var pages = Path.Combine(kept, "webkit");
        var eyes = new XEyes();
        var cover = new Cover();
        var page = new XPage(eyes, pages);
        var session = Bus.Session();
        return new AppParts
        {
            System = "Linux",
            Window = new GtkApp(title),
            Page = page,
            OpenSettings = asked => new GtkSettings(asked, pages),
            Screen = new XScreen(eyes, cover),
            Windows = new XWindows(eyes),
            Bubble = new XBubble(cover, new Motion(session)) { Under = page.Id },
            WatchMouse = (places, pointed, pressed) => new XMouse(places, pointed, pressed),
            WatchKeys = stop => new XWatch(stop),
            GiveStop = StopSocket.Give,
            Person = new Person(Environment.GetEnvironmentVariable("XDG_CURRENT_DESKTOP") ?? "", () =>
            {
                lock (eyes.Gate)
                    return XIdle.Of(eyes.Display);
            }),
            Machine = new Machine(),
            Notices = session is null ? null : new NoticeBus(session),
            Secrets = new Secrets(),
            Tether = () => new Tether(),
            Beside = Ear.Program is { } ear ? [ear] : [],
            Holds = session is null ? [] : [session],
        };
    }
}
