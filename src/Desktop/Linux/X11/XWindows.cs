using System.Runtime.Versioning;

using TheKrystalShip.Desktop.Linux.Common;
using TheKrystalShip.Desktop.Screen;

namespace TheKrystalShip.Desktop.Linux.X11;

/// <summary>The windows of an X11 session, whatever its window manager, as far as it keeps the common window hints.</summary>
[SupportedOSPlatform("linux")]
internal sealed unsafe class XWindows(XEyes eyes) : IWindows
{
    // The server tells of windows, and nobody listens yet: they are looked for.
    public WindowSignals? Signals => null;

    public WindowInfo? Focused()
    {
        lock (eyes.Gate)
            return eyes.Properties.Numbers(eyes.Root, "_NET_ACTIVE_WINDOW") is [var window and not 0, ..] ? Describe((nint)window) : null;
    }

    // The front one first. One on another workspace is listed as minimized is elsewhere: open, and out of sight.
    public IReadOnlyList<WindowInfo> All()
    {
        lock (eyes.Gate)
            return [.. Stacked().Select(Describe).OfType<WindowInfo>().Where(w => !w.Shell)];
    }

    // The managers' own lists are not to be relied on: i3 leaves out a window that just came, the one in front too, until something else changes places. The server's order of what
    // stands on the desktop is always right. A window is its manager's when it says how it stands, and is found on the desktop or in the frame its manager put around it.
    private IEnumerable<nint> Stacked()
    {
        var there = eyes.Properties.Children(eyes.Root).Reverse()
            .SelectMany(w => IsManaged(w) ? [w] : eyes.Properties.Children(w).Reverse().Where(IsManaged)).ToList();
        var listed = eyes.Properties.Numbers(eyes.Root, "_NET_CLIENT_LIST_STACKING").Reverse().Select(w => (nint)w).ToList();
        // Another manager may put a frame within the frame, and there its list is what there is.
        return listed.All(there.Contains) ? there : [.. there.Where(w => !listed.Contains(w)), .. listed];
    }

    private bool IsManaged(nint window) => eyes.Properties.Numbers(window, "WM_STATE") is [not 0, ..];

    private WindowInfo? Describe(nint window)
    {
        if (eyes.Properties.Place(window) is not var (area, shown, _))
            return null;
        var inside = area;
        // The title bar is part of the window, and stands in the frame its manager put around it.
        if (eyes.Properties.Numbers(window, "_NET_FRAME_EXTENTS") is [var left, var right, var top, var bottom])
            area = new Area(area.X - (int)left, area.Y - (int)top, area.Width + (int)(left + right), area.Height + (int)(top + bottom));
        var title = eyes.Properties.Text(window, "_NET_WM_NAME") is { Length: > 0 } name ? name : eyes.Properties.Text(window, "WM_NAME");
        var type = eyes.Properties.Text(window, "WM_CLASS").Split('\0', StringSplitOptions.RemoveEmptyEntries);
        var kinds = eyes.Properties.Numbers(window, "_NET_WM_WINDOW_TYPE");
        var bar = kinds.Contains(eyes.Properties.Atom("_NET_WM_WINDOW_TYPE_DOCK")) || kinds.Contains(eyes.Properties.Atom("_NET_WM_WINDOW_TYPE_DESKTOP"));
        var program = ProgramOf(type.LastOrDefault() ?? "");
        var states = eyes.Properties.Numbers(window, "_NET_WM_STATE");
        bool Is(string state) => states.Contains(eyes.Properties.Atom(state));
        return new WindowInfo(window, title, program, type.FirstOrDefault() ?? "", area, Minimized: !shown, Shell: bar,
            Maximized: Is("_NET_WM_STATE_FULLSCREEN") || (Is("_NET_WM_STATE_MAXIMIZED_HORZ") && Is("_NET_WM_STATE_MAXIMIZED_VERT")))
        {
            Sort = FileManagers.SortOf(program), Process = (uint)eyes.Properties.Numbers(window, "_NET_WM_PID").FirstOrDefault(), Inside = inside,
            Workspace = WorkspaceOf(window),
        };
    }

    // Its number is a place in the list of their names. One that is on every workspace, or kept out of sight, has none there.
    private string? WorkspaceOf(nint window) =>
        eyes.Properties.Numbers(window, "_NET_WM_DESKTOP") is [>= 0 and var at, ..] && eyes.Properties.Text(eyes.Root, "_NET_DESKTOP_NAMES").Split('\0', StringSplitOptions.RemoveEmptyEntries) is { Length: > 0 } names && at < names.Length
            ? names[at].Split(':')[0] : null;

    // A program names its windows after itself, or after its address read backwards: org.xfce.mousepad is mousepad.
    internal static string ProgramOf(string type)
    {
        var name = type.ToLowerInvariant();
        return name.Length == 0 ? "unknown" : name.Split('.') is { Length: >= 3 } parts && parts[^1].Length > 0 ? parts[^1] : name;
    }

    public WindowInfo? At(int x, int y)
    {
        lock (eyes.Gate)
            return Stacked().Select(Describe).FirstOrDefault(w => w is { Minimized: false } && w.Bounds.Contains(x, y));
    }

    // A menu is a window its manager does not manage, of the same program.
    public IReadOnlyList<Area> Popups(WindowInfo window)
    {
        lock (eyes.Gate)
        {
            var process = eyes.Properties.Numbers(window.Id, "_NET_WM_PID").FirstOrDefault();
            var type = eyes.Properties.Text(window.Id, "WM_CLASS");
            var areas = new List<Area>();
            if (X.XQueryTree(eyes.Display, eyes.Root, out _, out _, out var children, out var count) == 0 || children is null)
                return areas;
            for (var i = 0; i < count; i++)
            {
                if (eyes.Properties.Place(children[i]) is (var area, true, true) && area is { Width: > 8, Height: > 8 }
                    && ((type.Length > 0 && eyes.Properties.Text(children[i], "WM_CLASS") == type)
                        || eyes.Properties.Numbers(children[i], "WM_TRANSIENT_FOR").Contains(window.Id)
                        || (process != 0 && eyes.Properties.Numbers(children[i], "_NET_WM_PID").Contains(process))))
                    areas.Add(area);
            }

            X.XFree((nint)children);
            return areas;
        }
    }

    // Asked as a taskbar asks, which every manager follows: to the window's workspace, and out of hiding.
    public void Bring(WindowInfo window) => AskManager(window, "_NET_ACTIVE_WINDOW", 2);

    // The manager asks the program, which may ask the person first.
    public void Close(WindowInfo window) => AskManager(window, "_NET_CLOSE_WINDOW", 0, 2);

    // The 2 says that it is the person's wish, as a pager's is, and no program's own.
    private void AskManager(WindowInfo window, string what, long first, long second = 0)
    {
        const int clientMessage = 33;
        const nint toTheManager = 0x180000;
        lock (eyes.Gate)
        {
            var e = new X.Event { Type = clientMessage, Window = window.Id, MessageType = eyes.Properties.Atom(what), Format = 32 };
            e.Longs[0] = first;
            e.Longs[1] = second;
            X.XSendEvent(eyes.Display, eyes.Root, 0, toTheManager, ref e);
            X.XSync(eyes.Display, 0);
        }
    }
}
