using System.Diagnostics;
using System.Runtime.Versioning;

using TheKrystalShip.Desktop.App;

namespace TheKrystalShip.Desktop.Windows.App;

/// <summary>What the app is made of on Windows.</summary>
[SupportedOSPlatform("windows10.0.19041")]
internal static class WindowsApp
{
    public static AppStart Start { get; } = new(Alone, Make, problem => AppWindow.Say(Product.Name, problem), Install);

    // It shows how far it is and has nothing to press. By the last argument it starts the app when it is done (deploy/windows/setup.iss).
    private static void Install(string setup) =>
        Process.Start(new ProcessStartInfo(setup, "/SILENT /SUPPRESSMSGBOXES /NOCANCEL /NORESTART /STARTAPP=1") { WorkingDirectory = Path.GetDirectoryName(setup) })?.Dispose();

    // By this name the installer knows that the app runs.
    private static Mutex? Alone()
    {
        var alone = new Mutex(initiallyOwned: true, "TKS Assistant", out var first);
        if (first)
            return alone;
        alone.Dispose();
        return null;
    }

    private static AppParts Make(string title, string kept)
    {
        const uint singleThreaded = 2;
        AppNative.CoInitializeEx(0, singleThreaded);
        var profile = Path.Combine(kept, "webview");
        var page = new PageWindow(profile);
        var windows = new OpenWindows();
        return new AppParts
        {
            System = "Windows",
            Window = new AppWindow(title),
            Page = page,
            OpenSettings = asked => new SettingsWindow(asked, profile),
            Screen = new WindowsScreen(),
            Windows = windows,
            Bubble = new BubbleWindow { Under = page.Handle },
            WatchMouse = (places, pointed, pressed) => new BubbleMouse(places, pointed, pressed),
            WatchKeys = stop => new KeyboardWatch(stop),
            GiveStop = StopSignal.Give,
            Person = new PersonChoices(),
            Machine = new Hardware(),
            Notices = new NoticeCentre(),
            Secrets = new Secret(),
            Tether = () => new Tether(),
            Holds = [windows],
        };
    }
}
