using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;

using TheKrystalShip.Desktop.Screen;

namespace TheKrystalShip.Desktop.Linux.X11;

/// <summary>What windows say of themselves, read over one connection by whoever holds it.</summary>
[SupportedOSPlatform("linux")]
internal sealed unsafe class XProperties(nint display)
{
    private readonly Dictionary<string, nint> _atoms = new(StringComparer.Ordinal);

    public nint Atom(string name)
    {
        if (!_atoms.TryGetValue(name, out var atom))
            _atoms[name] = atom = X.XInternAtom(display, name, 0);
        return atom;
    }

    /// <summary>A property's numbers (windows, sizes, a process), empty when the window has none.</summary>
    public long[] Numbers(nint window, string name)
    {
        if (X.XGetWindowProperty(display, window, Atom(name), 0, 4096, 0, 0, out _, out var format, out var count, out _, out var value) != 0 || value == 0)
            return [];
        try
        {
            return format == 32 ? new ReadOnlySpan<long>((void*)value, (int)count).ToArray() : [];
        }
        finally
        {
            X.XFree(value);
        }
    }

    public string Text(nint window, string name)
    {
        if (X.XGetWindowProperty(display, window, Atom(name), 0, 1024, 0, 0, out _, out var format, out var count, out _, out var value) != 0 || value == 0)
            return "";
        try
        {
            return format == 8 ? Encoding.UTF8.GetString(new ReadOnlySpan<byte>((void*)value, (int)count)) : "";
        }
        finally
        {
            X.XFree(value);
        }
    }

    /// <summary>A property of any size as its bytes, with what it is of; null when the window has none, or one that is larger.</summary>
    public byte[]? Whole(nint window, nint property, int most, out nint kind)
    {
        if (X.XGetWindowProperty(display, window, property, 0, most / 4, 0, 0, out kind, out var format, out var count, out var after, out var value) != 0 || value == 0)
            return null;
        try
        {
            // One of 32 bits comes as numbers of 64.
            return after != 0 || format == 0 ? null : new ReadOnlySpan<byte>((void*)value, (int)count * (format == 32 ? sizeof(long) : format / 8)).ToArray();
        }
        finally
        {
            X.XFree(value);
        }
    }

    /// <summary>Where a window stands on the whole desktop, and whether it is on show.</summary>
    public (Area Area, bool Shown, bool Unmanaged)? Place(nint window)
    {
        const int viewable = 2;
        var root = X.XDefaultRootWindow(display);
        return X.XGetWindowAttributes(display, window, out var a) != 0 && X.XTranslateCoordinates(display, window, root, 0, 0, out var x, out var y, out _) != 0
            ? (new Area(x, y, a.Width, a.Height), a.MapState == viewable, a.OverrideRedirect != 0)
            : null;
    }

    /// <summary>The monitor less what bars keep for themselves, as they say it in their struts.</summary>
    public Area Room(MonitorInfo monitor)
    {
        var root = X.XDefaultRootWindow(display);
        var all = Place(root)?.Area ?? monitor.Bounds;
        var room = monitor.Bounds;
        foreach (var strut in Struts(root))
        {
            // left, right, top, bottom, then where along each edge the bar runs.
            if (strut[3] > 0 && strut[10] < monitor.Bounds.Right && strut[11] >= monitor.Bounds.X)
                room = room with { Height = Math.Min(room.Height, (int)(all.Height - strut[3]) - room.Y) };
            if (strut[1] > 0 && strut[6] < monitor.Bounds.Bottom && strut[7] >= monitor.Bounds.Y)
                room = room with { Width = Math.Min(room.Width, (int)(all.Width - strut[1]) - room.X) };
            if (strut[2] > 0 && strut[8] < monitor.Bounds.Right && strut[9] >= monitor.Bounds.X && strut[2] > room.Y && strut[2] < room.Bottom)
                room = room with { Y = (int)strut[2], Height = room.Bottom - (int)strut[2] };
        }

        return room.IsEmpty ? monitor.Bounds : room;
    }

    // A bar need not be among the windows its manager lists: i3 lists none. It stands on the desktop itself, or in the frame its manager put around it.
    private List<long[]> Struts(nint root)
    {
        var found = new List<long[]>();
        foreach (var window in Children(root))
            foreach (var bar in (nint[])[window, .. Children(window)])
                if (Numbers(bar, "_NET_WM_STRUT_PARTIAL") is { Length: 12 } strut)
                    found.Add(strut);
        return found;
    }

    /// <summary>The windows right within one, the lowest first.</summary>
    public nint[] Children(nint window)
    {
        if (X.XQueryTree(display, window, out _, out _, out var children, out var count) == 0 || children is null)
            return [];
        var all = new ReadOnlySpan<nint>(children, (int)count).ToArray();
        X.XFree((nint)children);
        return all;
    }

    /// <summary>Whether a compositor blends the windows.</summary>
    public bool Composited => X.XGetSelectionOwner(display, Atom("_NET_WM_CM_S0")) != 0;

    private const int Cardinal = 6;

    /// <summary>Compositors give no shadow to a window that says it draws its own, by the width of its border.</summary>
    public void DrawsItsOwnShadow(nint window)
    {
        var border = stackalloc long[4];
        X.XChangeProperty(display, window, Atom("_GTK_FRAME_EXTENTS"), Cardinal, 32, 0, border, 4);
    }

    private const string Assistants = "_TKS_ASSISTANT";

    /// <summary>Marks a window of the app's over all others, which the agent, a program of its own, leaves out of every picture.</summary>
    public void IsTheAssistants(nint window)
    {
        var one = 1L;
        X.XChangeProperty(display, window, Atom(Assistants), Cardinal, 32, 0, &one, 1);
    }

    public bool IsAssistants(nint window) => Numbers(window, Assistants).Length > 0;
}
