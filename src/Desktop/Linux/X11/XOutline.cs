using System.Runtime.Versioning;

using TheKrystalShip.Desktop.Captures;
using TheKrystalShip.Desktop.Linux.Common;
using TheKrystalShip.Desktop.Screen;

namespace TheKrystalShip.Desktop.Linux.X11;

/// <summary>
/// The outline of a capture on X11: a window for each side of the line and one for each part of the monitor around it, which darkens it. All of them stand right under the app's
/// bubble, let every click through, and are the assistant's own, which no picture of the agent's has. They need a compositor to be seen through.
/// </summary>
[SupportedOSPlatform("linux")]
internal sealed unsafe class XOutline(Motion motion) : IOutlineSurface
{
    private readonly nint[] _sides = new nint[4], _dark = new nint[4], _pens = new nint[4];
    private readonly Area[] _at = new Area[8];
    private nint _display, _visual;
    private XProperties _properties = null!;
    private double _darkness = -1;
    private bool _shown;

    public bool Animates => motion.Wanted;

    public void Open()
    {
        const int trueColour = 4, shapeInput = 2;
        const nuint colours = 0x2000, overrideRedirect = 0x200, border = 0x8, background = 0x2;
        _display = X.Connect();
        _properties = new XProperties(_display);
        if (!_properties.Composited || X.XMatchVisualInfo(_display, 0, 32, trueColour, out var info) == 0)
            throw new InvalidOperationException("this desktop draws no window that is seen through");
        _visual = info.Visual;
        var root = X.XDefaultRootWindow(_display);
        var settings = new X.WindowSettings { OverrideRedirect = 1, Colours = X.XCreateColormap(_display, root, _visual, 0) };
        var nowhere = X.XFixesCreateRegion(_display, 0, 0);
        for (var i = 0; i < 4; i++)
        {
            (_dark[i], _sides[i]) = (Window(), Window());
            _pens[i] = X.XCreateGC(_display, _sides[i], 0, 0);
        }

        X.XFixesDestroyRegion(_display, nowhere);

        nint Window()
        {
            var window = X.XCreateWindow(_display, root, 0, 0, 1, 1, 0, 32, 1, _visual, colours | overrideRedirect | border | background, settings);
            X.XFixesSetWindowShapeRegion(_display, window, shapeInput, 0, 0, nowhere);
            _properties.DrawsItsOwnShadow(window);
            _properties.IsTheAssistants(window);
            return window;
        }
    }

    public void Draw(in OutlineLook look)
    {
        var (line, room) = (look.Line, look.Room);
        // With a hair of dark on either side, so that it is seen on anything.
        var thick = Math.Max(1, (int)Math.Round(OutlineShape.Line * look.Scale));
        var strip = thick + 2;
        Area[] sides =
        [
            new(line.X - 1, line.Y - 1, line.Width + 2, strip), new(line.X - 1, line.Bottom - thick - 1, line.Width + 2, strip),
            new(line.X - 1, line.Y - 1, strip, line.Height + 2), new(line.Right - thick - 1, line.Y - 1, strip, line.Height + 2),
        ];
        Area[] dark =
        [
            new(room.X, room.Y, room.Width, line.Y - room.Y), new(room.X, line.Bottom, room.Width, room.Bottom - line.Bottom),
            new(room.X, line.Y, line.X - room.X, line.Height), new(line.Right, line.Y, room.Right - line.Right, line.Height),
        ];
        var darkness = look.Dark * look.Opacity;
        for (var i = 0; i < 4; i++)
        {
            if (darkness != _darkness)
            {
                // Black, as much of it as it is dark.
                X.XSetWindowBackground(_display, _dark[i], (nuint)(darkness * 255) << 24);
                X.XClearWindow(_display, _dark[i]);
            }

            Put(_dark[i], i, dark[i]);
            Put(_sides[i], 4 + i, sides[i]);
        }

        _darkness = darkness;
        if (!_shown)
            Order();
        _shown = true;
        for (var i = 0; i < 4; i++)
            Paint(i, sides[i], thick, look);
        X.XSync(_display, 0);
    }

    private void Put(nint window, int which, Area at)
    {
        if (at == _at[which])
            return;
        if (at.IsEmpty)
        {
            X.XUnmapWindow(_display, window);
        }
        else
        {
            X.XMoveResizeWindow(_display, window, at.X, at.Y, (uint)at.Width, (uint)at.Height);
            if (_at[which].IsEmpty)
            {
                X.XMapRaised(_display, window);
                _shown = false;
            }
        }

        _at[which] = at;
    }

    // Under the lowest of the app's windows, the line before the dark; with nobody there over everything.
    private void Order()
    {
        nint[] own = [.. _sides, .. _dark];
        var lowest = _properties.Children(X.XDefaultRootWindow(_display)).FirstOrDefault(w => !own.Contains(w) && _properties.IsAssistants(w));
        nint[] order = lowest == 0 ? own : [lowest, .. own];
        fixed (nint* all = order)
            X.XRestackWindows(_display, all, order.Length);
    }

    private void Paint(int side, Area at, int thick, in OutlineLook look)
    {
        const int zPixmap = 2;
        const byte hair = 90;
        if (at.IsEmpty)
            return;
        var across = side < 2;
        var pixels = new byte[at.Width * at.Height * 4];
        var opacity = look.Opacity;
        foreach (var (from, to) in OutlineShape.Along(across ? look.Line.Width : look.Line.Height, look.Scale))
        {
            Fill(from, to + 2, 0, thick + 2, (0, 0, 0), hair);
            Fill(from + 1, to + 1, 1, thick + 1, look.Colour, 255);
        }

        fixed (byte* data = pixels)
        {
            var image = X.XCreateImage(_display, _visual, 32, zPixmap, 0, data, (uint)at.Width, (uint)at.Height, 32, at.Width * 4);
            X.XPutImage(_display, _sides[side], _pens[side], image, 0, 0, 0, 0, (uint)at.Width, (uint)at.Height);
            X.XFree((nint)image); // The pixels are this method's, so the image is freed without them.
        }

        void Fill(int from, int to, int first, int last, (byte R, byte G, byte B) ink, byte alpha)
        {
            var seen = alpha * opacity / 255;
            for (var y = across ? first : from; y < (across ? last : to); y++)
                for (var x = across ? from : first; x < (across ? to : last); x++)
                {
                    if (x < 0 || y < 0 || x >= at.Width || y >= at.Height)
                        continue;
                    var into = (y * at.Width + x) * 4;
                    (pixels[into], pixels[into + 1], pixels[into + 2], pixels[into + 3]) = ((byte)(ink.B * seen), (byte)(ink.G * seen), (byte)(ink.R * seen), (byte)(255 * seen));
                }
        }
    }

    // The server draws what it owes by itself.
    public void Rest()
    {
        while (X.XPending(_display) > 0)
            X.XNextEvent(_display, out _);
    }

    public void Hide()
    {
        foreach (var window in (nint[])[.. _sides, .. _dark])
            X.XUnmapWindow(_display, window);
        Array.Clear(_at);
        _shown = false;
        X.XSync(_display, 0);
    }

    public void Dispose()
    {
        if (_display != 0)
            X.XCloseDisplay(_display);
        _display = 0;
    }
}
