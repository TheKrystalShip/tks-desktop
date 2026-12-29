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

    /// <summary>Where a window stands on the whole desktop, and whether it is on show.</summary>
    public (Area Area, bool Shown, bool Unmanaged)? Place(nint window)
    {
        const int viewable = 2;
        var root = X.XDefaultRootWindow(display);
        return X.XGetWindowAttributes(display, window, out var a) != 0 && X.XTranslateCoordinates(display, window, root, 0, 0, out var x, out var y, out _) != 0
            ? (new Area(x, y, a.Width, a.Height), a.MapState == viewable, a.OverrideRedirect != 0)
            : null;
    }
}
