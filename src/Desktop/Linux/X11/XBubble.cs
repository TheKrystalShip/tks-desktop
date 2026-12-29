using System.Runtime.Versioning;

using TheKrystalShip.Desktop.Bubble;
using TheKrystalShip.Desktop.Linux.Common;
using TheKrystalShip.Desktop.Screen;

namespace TheKrystalShip.Desktop.Linux.X11;

/// <summary>
/// The bubble's window on X11. Under a compositor it is as see-through as it is drawn. Without one X blends nothing, so the
/// window is cut to the bubble's own outline and stands without its glow.
/// </summary>
[SupportedOSPlatform("linux")]
internal sealed unsafe class XBubble(Cover cover, Motion motion) : IBubbleSurface
{
    private const int ShapeBounding = 0, ShapeInput = 2;

    /// <summary>The window of the words, which stands right above the bubble; 0 where there is none.</summary>
    public nint Under { get; init; }

    private nint _display;
    private nint _window;
    private nint _gc;
    private nint _visual;
    private XProperties? _properties;
    private Area _at;

    public bool Animates => motion.Wanted;

    public void Open()
    {
        const int trueColour = 4, colours = 0x2000, overrideRedirect = 0x200, border = 0x8, background = 0x2;
        _display = X.Connect();
        _properties = new XProperties(_display);
        var root = X.XDefaultRootWindow(_display);
        if (X.XMatchVisualInfo(_display, 0, 32, trueColour, out var info) == 0)
            throw new InvalidOperationException("this X server has no see-through windows");
        _visual = info.Visual;
        var settings = new X.WindowSettings { OverrideRedirect = 1, Colours = X.XCreateColormap(_display, root, _visual, 0) };
        _window = X.XCreateWindow(_display, root, 0, 0, 1, 1, 0, 32, 1, _visual, colours | overrideRedirect | border | background, settings);
        _gc = X.XCreateGC(_display, _window, 0, 0);

        // A window with no place that takes input: every click goes to what is under it.
        var nowhere = X.XFixesCreateRegion(_display, 0, 0);
        X.XFixesSetWindowShapeRegion(_display, _window, ShapeInput, 0, 0, nowhere);
        X.XFixesDestroyRegion(_display, nowhere);

        // Compositors give no shadow to a window that says it draws its own, by the width of its border.
        _properties.DrawsItsOwnShadow(_window);
        if (Under != 0)
            _properties.IsTheAssistants(_window);
        X.XSync(_display, 0);
    }

    public Area WorkArea(MonitorInfo monitor) => _properties!.Room(monitor);

    public void Draw(int x, int y, int size, ReadOnlySpan<byte> pixels)
    {
        const int zPixmap = 2;
        var at = new Area(x, y, size, size);
        var blended = _properties!.Composited;
        fixed (byte* data = pixels)
        {
            var image = X.XCreateImage(_display, _visual, 32, zPixmap, 0, data, (uint)size, (uint)size, 32, size * 4);
            var cut = blended ? null : Outline(size, pixels);
            cover.Put(_window, at, blended, () =>
            {
                if (at != _at)
                {
                    X.XMoveResizeWindow(_display, _window, x, y, (uint)size, (uint)size);
                    X.XMapRaised(_display, _window);
                    if (Under != 0)
                        KeepUnder();
                    if (blended)
                        X.XShapeCombineMask(_display, _window, ShapeBounding, 0, 0, 0, 0);
                }

                if (cut is not null)
                    Cut(size, cut);
                X.XPutImage(_display, _window, _gc, image, 0, 0, 0, 0, (uint)size, (uint)size);
                X.XSync(_display, 0);
            });
            _at = at;
            X.XFree((nint)image); // The pixels are the caller's, so the image is freed without them.
        }

        while (X.XPending(_display) > 0)
            X.XNextEvent(_display, out _);
    }

    private void KeepUnder()
    {
        var order = stackalloc nint[] { Under, _window };
        X.XRestackWindows(_display, order, 2);
    }

    // The pixels the bubble covers for the most part, one bit each.
    private static byte[] Outline(int size, ReadOnlySpan<byte> pixels)
    {
        var row = (size + 7) / 8;
        var bits = new byte[row * size];
        for (var i = 0; i < size * size; i++)
            if (pixels[i * 4 + 3] > 200)
                bits[i / size * row + i % size / 8] |= (byte)(1 << (i % size % 8));
        return bits;
    }

    private void Cut(int size, byte[] outline)
    {
        fixed (byte* data = outline)
        {
            var mask = X.XCreateBitmapFromData(_display, _window, data, (uint)size, (uint)size);
            X.XShapeCombineMask(_display, _window, ShapeBounding, 0, 0, mask, 0);
            X.XFreePixmap(_display, mask);
        }
    }

    public void Hide() => cover.Put(_window, _at = default, false, () =>
    {
        X.XUnmapWindow(_display, _window);
        X.XSync(_display, 0);
    });

    public void Dispose()
    {
        if (_display != 0)
            X.XCloseDisplay(_display);
        _display = 0;
    }
}
