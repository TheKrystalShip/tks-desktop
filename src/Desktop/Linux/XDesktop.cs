using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;

using TheKrystalShip.Desktop.Screen;

namespace TheKrystalShip.Desktop.Linux;

/// <summary>The desktop of an X11 session, whatever its window manager, as far as it keeps the common window hints.</summary>
/// <remarks>
/// Input has a connection of its own, so letting go of the keys at an emergency stop never waits for a picture being taken.
/// </remarks>
[SupportedOSPlatform("linux")]
internal sealed unsafe class XDesktop : IDesktop, IDisposable
{
    private readonly Lock _eyes = new();
    private readonly Lock _hands = new();
    private readonly nint _look = X.Connect();
    private readonly nint _act = X.Connect();
    private readonly nint _root;
    private readonly XProperties _properties;
    private readonly XKeyboard _keyboard;
    private readonly HashSet<MouseButton> _held = [];
    private readonly Cover _cover;

    /// <param name="cover">Where the bubble stands.</param>
    public XDesktop(Cover cover)
    {
        _cover = cover;
        _root = X.XDefaultRootWindow(_look);
        _properties = new XProperties(_look);
        _keyboard = new XKeyboard(_act);
    }

    // ---- monitors and windows ------------------------------------------------------------------

    public IReadOnlyList<MonitorInfo> Monitors()
    {
        lock (_eyes)
        {
            var scale = Scale();
            var found = new List<(Area Bounds, bool Primary)>();
            var monitors = X.XRRGetMonitors(_look, _root, 1, out var count);
            for (var i = 0; i < count; i++)
                found.Add((new Area(monitors[i].X, monitors[i].Y, monitors[i].Width, monitors[i].Height), monitors[i].Primary != 0));
            if (monitors is not null)
                X.XRRFreeMonitors(monitors);
            if (found.Count == 0)
                found.Add((_properties.Place(_root)?.Area ?? throw new InvalidOperationException("This session has no monitor."), true));
            return [.. found.OrderByDescending(m => m.Primary).ThenBy(m => m.Bounds.X).ThenBy(m => m.Bounds.Y).Select((m, i) => new MonitorInfo(i + 1, m.Bounds, i == 0, scale))];
        }
    }

    // X has one scale for every monitor, the dots an inch the programs are told: 96 is a scale of 1.
    private double Scale()
    {
        var resources = Marshal.PtrToStringUTF8(X.XResourceManagerString(_look)) ?? "";
        var dpi = resources.Split('\n').FirstOrDefault(l => l.StartsWith("Xft.dpi:", StringComparison.Ordinal));
        return dpi is not null && double.TryParse(dpi["Xft.dpi:".Length..], System.Globalization.CultureInfo.InvariantCulture, out var dots) && dots >= 48 ? dots / 96 : 1;
    }

    public WindowInfo? Focused()
    {
        lock (_eyes)
            return _properties.Numbers(_root, "_NET_ACTIVE_WINDOW") is [var window and not 0, ..] ? Describe((nint)window) : null;
    }

    // The front one first. One on another workspace is listed as minimized is elsewhere: open, and out of sight.
    public IReadOnlyList<WindowInfo> Windows()
    {
        lock (_eyes)
            return [.. Stacked().Select(Describe).OfType<WindowInfo>().Where(w => !w.Shell)];
    }

    private IEnumerable<nint> Stacked()
    {
        var stacked = _properties.Numbers(_root, "_NET_CLIENT_LIST_STACKING");
        return (stacked.Length > 0 ? stacked : _properties.Numbers(_root, "_NET_CLIENT_LIST")).Reverse().Select(w => (nint)w);
    }

    private WindowInfo? Describe(nint window)
    {
        if (_properties.Place(window) is not var (area, shown, _))
            return null;
        // The title bar is part of the window, and stands in the frame its manager put around it.
        if (_properties.Numbers(window, "_NET_FRAME_EXTENTS") is [var left, var right, var top, var bottom])
            area = new Area(area.X - (int)left, area.Y - (int)top, area.Width + (int)(left + right), area.Height + (int)(top + bottom));
        var title = _properties.Text(window, "_NET_WM_NAME") is { Length: > 0 } name ? name : _properties.Text(window, "WM_NAME");
        var type = _properties.Text(window, "WM_CLASS").Split('\0', StringSplitOptions.RemoveEmptyEntries);
        var kinds = _properties.Numbers(window, "_NET_WM_WINDOW_TYPE");
        var bar = kinds.Contains(_properties.Atom("_NET_WM_WINDOW_TYPE_DOCK")) || kinds.Contains(_properties.Atom("_NET_WM_WINDOW_TYPE_DESKTOP"));
        return new WindowInfo(window, title, ProgramOf(type.LastOrDefault() ?? ""), type.FirstOrDefault() ?? "", area, Minimized: !shown, Shell: bar);
    }

    // A program names its windows after itself, or after its address read backwards: org.xfce.mousepad is mousepad.
    internal static string ProgramOf(string type)
    {
        var name = type.ToLowerInvariant();
        return name.Length == 0 ? "unknown" : name.Split('.') is { Length: >= 3 } parts && parts[^1].Length > 0 ? parts[^1] : name;
    }

    public WindowInfo? At(int x, int y)
    {
        lock (_eyes)
            return Stacked().Select(Describe).FirstOrDefault(w => w is { Minimized: false } && w.Bounds.Contains(x, y));
    }

    // A menu is a window its manager does not manage, of the same program.
    public IReadOnlyList<Area> Popups(WindowInfo window)
    {
        lock (_eyes)
        {
            var process = _properties.Numbers(window.Id, "_NET_WM_PID").FirstOrDefault();
            var type = _properties.Text(window.Id, "WM_CLASS");
            var areas = new List<Area>();
            if (X.XQueryTree(_look, _root, out _, out _, out var children, out var count) == 0 || children is null)
                return areas;
            for (var i = 0; i < count; i++)
            {
                if (_properties.Place(children[i]) is (var area, true, true) && area is { Width: > 8, Height: > 8 }
                    && ((type.Length > 0 && _properties.Text(children[i], "WM_CLASS") == type)
                        || _properties.Numbers(children[i], "WM_TRANSIENT_FOR").Contains(window.Id)
                        || (process != 0 && _properties.Numbers(children[i], "_NET_WM_PID").Contains(process))))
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
        lock (_eyes)
        {
            var e = new X.Event { Type = clientMessage, Window = window.Id, MessageType = _properties.Atom(what), Format = 32 };
            e.Longs[0] = first;
            e.Longs[1] = second;
            X.XSendEvent(_look, _root, 0, toTheManager, ref e);
            X.XSync(_look, 0);
        }
    }

    // A program that runs in a terminal has no window of its own to work.
    private static List<AppEntry> Menu() => [.. DesktopEntries.All(Environment.GetEnvironmentVariable).Where(e => !e.Terminal)];

    public IReadOnlyList<string> Programs() => [.. Menu().Select(e => e.Kind.Length > 0 && e.Kind != e.Name ? $"{e.Name} ({e.Kind})" : e.Name)];

    public bool Open(string program)
    {
        if (DesktopEntries.Find(program, Menu()) is { } entry)
            return DesktopEntries.Start(entry.Command);
        var name = program.Trim();
        return name.Length > 0 && DesktopEntries.Start([name]);
    }

    public bool OpenPath(string path) => DesktopEntries.Start(["xdg-open", path]);

    public bool OpenAddress(Uri address) => DesktopEntries.Start(["xdg-open", address.AbsoluteUri]);

    // ---- the picture ---------------------------------------------------------------------------

    public Frame Capture(Area area) => _cover.Without(_look, area, () => Take(area));

    // The picture is taken without the bubble, which every glance after it has again.
    public (Frame Shown, Frame Seen) Look(Area area) => (Capture(area), Glance(area));

    public Frame Glance(Area area)
    {
        var covered = _cover.Area.Within(area);
        var frame = Take(area);
        return covered.IsEmpty ? frame : new Frame(area.Width, area.Height, frame.Pixels) { Covered = covered with { X = covered.X - area.X, Y = covered.Y - area.Y } };
    }

    private Frame Take(Area area)
    {
        const int zPixmap = 2;
        lock (_eyes)
        {
            var image = X.XGetImage(_look, _root, area.X, area.Y, (uint)area.Width, (uint)area.Height, nuint.MaxValue, zPixmap);
            if (image is null)
                throw new InvalidOperationException("The X server gave no picture of the screen.");
            try
            {
                if (image->BitsPerPixel != 32)
                    throw new NotSupportedException($"This screen has {image->BitsPerPixel} bits a pixel, and 32 are read.");
                var pixels = new byte[area.Width * area.Height * 4];
                for (var y = 0; y < area.Height; y++)
                    new ReadOnlySpan<byte>(image->Data + y * image->BytesPerLine, area.Width * 4).CopyTo(pixels.AsSpan(y * area.Width * 4));
                return new Frame(area.Width, area.Height, pixels);
            }
            finally
            {
                X.XFree((nint)image->Data);
                X.XFree((nint)image);
            }
        }
    }

    // ---- the pointer and the keyboard ----------------------------------------------------------

    private void Act(Action input)
    {
        lock (_hands)
        {
            input();
            X.XSync(_act, 0);
        }
    }

    public void MoveTo(int x, int y) => Act(() => X.XTestFakeMotionEvent(_act, -1, x, y, 0));

    private static uint Number(MouseButton button) => button == MouseButton.Left ? 1u : 3u;

    public void Click(MouseButton button, int count) => Act(() =>
    {
        for (var i = 0; i < count; i++)
        {
            X.XTestFakeButtonEvent(_act, Number(button), 1, 0);
            X.XTestFakeButtonEvent(_act, Number(button), 0, 0);
        }
    });

    public void Button(MouseButton button, bool down) => Act(() =>
    {
        if (down ? _held.Add(button) : _held.Remove(button))
            X.XTestFakeButtonEvent(_act, Number(button), down ? 1 : 0, 0);
    });

    // The wheel is two buttons, pressed once a notch.
    public void Wheel(int notches) => Act(() =>
    {
        for (var i = 0; i < Math.Abs(notches); i++)
        {
            X.XTestFakeButtonEvent(_act, notches > 0 ? 4u : 5u, 1, 0);
            X.XTestFakeButtonEvent(_act, notches > 0 ? 4u : 5u, 0, 0);
        }
    });

    public bool HasKey(string key)
    {
        lock (_hands)
            return _keyboard.Has(key);
    }

    public void Key(string key, bool down) => Act(() => _keyboard.Set(key, down));

    public unsafe IReadOnlyList<string> Held()
    {
        nint root, child;
        int rootX, rootY, x, y;
        uint mask;
        lock (_hands)
            X.XQueryPointer(_act, _root, &root, &child, &rootX, &rootY, &x, &y, &mask);
        var held = mask;
        // By X's masks: Mod1 is Alt and Mod4 the Windows key, on every keyboard map a desktop ships.
        return [.. new[] { (4u, "Ctrl"), (8u, "Alt"), (1u, "Shift"), (64u, "the Windows key") }.Where(k => (held & k.Item1) != 0).Select(k => k.Item2)];
    }

    public void Type(Rune character) => Act(() => _keyboard.Type(character));

    public void ReleaseAll() => Act(() =>
    {
        _keyboard.ReleaseAll();
        foreach (var button in _held)
            X.XTestFakeButtonEvent(_act, Number(button), 0, 0);
        _held.Clear();
    });

    public void Dispose() => Act(_keyboard.Restore);
}
