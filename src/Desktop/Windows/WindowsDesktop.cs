using System.Runtime.Versioning;

using TheKrystalShip.Desktop.Captures;
using TheKrystalShip.Desktop.Screen;
using TheKrystalShip.Desktop.Stop;
using TheKrystalShip.Desktop.Waiting;

namespace TheKrystalShip.Desktop.Windows;

/// <summary>What the desktop of Windows is made of.</summary>
[SupportedOSPlatform("windows10.0.19041")]
internal static class WindowsDesktop
{
    public static Platform Make()
    {
        // First of all, for it is what has Windows count in real pixels.
        var screen = new WindowsScreen();
        var windows = new OpenWindows();
        var names = new WindowsNames();
        var clipboard = new SystemClipboard();
        var runs = new RunningPrograms();
        return new Platform
        {
            Name = "Windows",
            System = $"Windows {(Environment.OSVersion.Version.Build >= 22000 ? 11 : 10)} (build {Environment.OSVersion.Version.Build})",
            Screen = screen,
            Windows = windows,
            Hands = new WindowsHands(),
            Programs = new StartMenu(),
            Watch = stop => new Watches(new KeyboardWatch(stop), new StopSignal(stop)),
            Bubble = new BubbleWindow(),
            Names = names,
            Arranger = windows,
            Clipboard = clipboard,
            Media = new Playback(),
            Video = new Videos(),
            Outline = new OutlineWindows(),
            Bin = new Bin(names),
            GoingOn = Waits.Of(windows),
            Signs = new Signs { Runs = runs, Calls = new Microphones(runs), Attention = new Flashing(), Folders = Waits.Folders(), Drives = PluggedDrives.Now, Headsets = SoundDevices.Headsets, Power = Waits.Power, Internet = Waits.Internet, Printing = new PrintQueues() },
            Notices = () => new NoticeCentre(),
            // Windows 11 has them on another key.
            NoticeKeys = ["win", Environment.OSVersion.Version.Build >= 22000 ? "n" : "a"],
            Holds = [windows, clipboard, names],
        };
    }

    /// <summary>The person's keys, and the Stop button of the app, which is another process.</summary>
    private sealed class Watches(KeyboardWatch keys, StopSignal button) : IDisposable
    {
        public void Dispose()
        {
            button.Dispose();
            keys.Dispose();
        }
    }

    private sealed class StartMenu : IPrograms
    {
        public IReadOnlyList<string> Names() => [.. Programs.StartMenu().Select(a => a.Name)];

        public bool Open(string program)
        {
            OpenWindows.MayComeForward();
            return Programs.Open(program);
        }

        public bool OpenPath(string path)
        {
            OpenWindows.MayComeForward();
            return Programs.Start(path);
        }

        public bool OpenAddress(Uri address)
        {
            OpenWindows.MayComeForward();
            return Programs.Start(address.AbsoluteUri);
        }
    }

    private sealed class Playback : IMedia
    {
        public IReadOnlyList<Playing> Now() => Media.Now();

        public bool Ask(Playing playing, MediaActs act) => Media.Ask(playing, act);
    }

    private sealed class Videos : IVideo
    {
        public IClipWriter Begin(string path, int width, int height, int perSecond) => new VideoFile(path, width, height, perSecond);
    }

    private sealed class Bin(WindowsNames names) : IBin
    {
        public bool AsksToDeleteForGood(WindowInfo window) => RecycleBin.Asks(window, () => names.Within(window));

        // Files are listed by File Explorer, the desktop, and every program's dialog to open or save one.
        public bool DeletesUnasked(WindowInfo window, string what) =>
            (window.Program == FileExplorer.Program || window.Class == "#32770") && (what is "delete" or "del" or "ctrl+d" || RecycleBin.Deletes(what)) && RecycleBin.IsOff();
    }
}
