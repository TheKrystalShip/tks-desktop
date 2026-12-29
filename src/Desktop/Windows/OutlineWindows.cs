using System.Runtime.InteropServices;
using System.Runtime.Versioning;

using TheKrystalShip.Desktop.Captures;
using TheKrystalShip.Desktop.Screen;
using TheKrystalShip.Desktop.Windows.App;

namespace TheKrystalShip.Desktop.Windows;

/// <summary>
/// The outline of a capture on Windows: a window for each side of the line and one for each part of the monitor around it, which darkens it. So nothing of a whole
/// monitor's size is drawn anew while it opens. All of them are in no capture, and stand under the bubble.
/// </summary>
[SupportedOSPlatform("windows10.0.19041")]
public sealed unsafe class OutlineWindows : IOutlineSurface
{
    private const string DarkKind = "TksDesktopDark";
    private const uint NoActivate = 0x10, WholeAlpha = 2;

    private readonly nint[] _sides = new nint[4], _dark = new nint[4];
    private readonly Bitmap?[] _drawn = new Bitmap?[4];
    private bool _shown;
    private (double Dark, double Opacity) _alpha = (-1, -1);

    public bool Animates => Native.SystemParametersInfoW(0x1042, 0, out var on, 0) == 0 || on != 0;

    public void Open()
    {
        const int black = 4;
        fixed (char* name = DarkKind)
        {
            var type = new AppNative.WindowClass
            {
                Bytes = (uint)sizeof(AppNative.WindowClass), Procedure = &Procedure, Instance = AppNative.GetModuleHandleW(0), Name = name, Background = AppNative.GetStockObject(black),
            };
            AppNative.RegisterClassExW(type);
        }

        for (var i = 0; i < 4; i++)
        {
            // Under the line, or it would darken that too.
            _dark[i] = BubbleWindow.OpenOverlay(DarkKind, seeThrough: false);
            _sides[i] = BubbleWindow.OpenOverlay();
        }
    }

    [UnmanagedCallersOnly]
    private static nint Procedure(nint window, uint message, nuint w, nint l) => AppNative.DefWindowProcW(window, message, w, l);

    public void Draw(in OutlineLook look)
    {
        Rest();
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

        var alpha = (look.Dark * look.Opacity, look.Opacity);
        if (alpha != _alpha)
        {
            for (var i = 0; i < 4; i++)
            {
                Native.SetLayeredWindowAttributes(_dark[i], 0, (byte)(alpha.Item1 * 255), WholeAlpha);
                Native.SetLayeredWindowAttributes(_sides[i], 0, (byte)(alpha.Opacity * 255), WholeAlpha);
            }

            _alpha = alpha;
        }

        Place(sides, dark);
        for (var i = 0; i < 4; i++)
            Paint(i, sides[i], thick, look);
        _shown = true;
    }

    // Right under the bubble, which raises itself with every picture of its own, and with nobody there over everything.
    private void Place(Area[] sides, Area[] dark)
    {
        const nint topMost = -1;
        var after = Native.FindWindowW(BubbleWindow.Kind, BubbleWindow.Name) is var bubble and not 0 ? bubble : topMost;
        var all = Native.BeginDeferWindowPos(8);
        for (var i = 0; i < 4; i++)
            Put(_sides[i], sides[i]);
        for (var i = 0; i < 4; i++)
            Put(_dark[i], dark[i]);
        if (all != 0)
            Native.EndDeferWindowPos(all);

        void Put(nint window, Area at)
        {
            const uint show = 0x40, hide = 0x80, noCopy = 0x100;
            var there = !at.IsEmpty;
            if (all != 0)
                all = Native.DeferWindowPos(all, window, after, at.X, at.Y, Math.Max(1, at.Width), Math.Max(1, at.Height), NoActivate | noCopy | (there ? show : hide));
            after = window;
        }
    }

    private void Paint(int side, Area at, int thick, in OutlineLook look)
    {
        const uint sourceCopy = 0x00CC0020;
        if (at.IsEmpty)
            return;
        var bitmap = _drawn[side];
        // Kept as long as it is large enough, since every moment of the opening has another size.
        if (bitmap is null || bitmap.Width < at.Width || bitmap.Height < at.Height)
        {
            bitmap?.Dispose();
            bitmap = _drawn[side] = new Bitmap(Math.Max(at.Width, side < 2 ? look.Room.Width + 2 : 1), Math.Max(at.Height, side < 2 ? 1 : look.Room.Height + 2));
        }

        var across = side < 2;
        var pixels = bitmap.Pixels;
        for (var y = 0; y < at.Height; y++)
            pixels.Slice(y * bitmap.Width * 4, at.Width * 4).Clear();
        foreach (var (from, to) in OutlineShape.Along(across ? look.Line.Width : look.Line.Height, look.Scale))
        {
            const byte hair = 90;
            Fill(from, to + 2, 0, thick + 2, (0, 0, 0), hair);
            Fill(from + 1, to + 1, 1, thick + 1, look.Colour, 255);
        }

        var dc = Native.GetDC(_sides[side]);
        Native.BitBlt(dc, 0, 0, at.Width, at.Height, bitmap.Dc, 0, 0, sourceCopy);
        Native.ReleaseDC(_sides[side], dc);

        void Fill(int from, int to, int first, int last, (byte R, byte G, byte B) ink, byte alpha)
        {
            for (var y = across ? first : from; y < (across ? last : to); y++)
                for (var x = across ? from : first; x < (across ? to : last); x++)
                {
                    if (x < 0 || y < 0 || x >= at.Width || y >= at.Height)
                        continue;
                    var into = (y * bitmap.Width + x) * 4;
                    (bitmap.Pixels[into], bitmap.Pixels[into + 1], bitmap.Pixels[into + 2], bitmap.Pixels[into + 3]) =
                        ((byte)(ink.B * alpha / 255), (byte)(ink.G * alpha / 255), (byte)(ink.R * alpha / 255), alpha);
                }
        }
    }

    // Windows fills the dark ones by a message to this thread.
    public void Rest()
    {
        while (Native.PeekMessageW(out var message, 0, 0, 0, 1) != 0)
            Native.DispatchMessageW(message);
    }

    public void Hide()
    {
        if (_shown)
            foreach (var window in (nint[])[.. _sides, .. _dark])
                Native.ShowWindow(window, 0);
        _shown = false;
        Rest();
    }

    public void Dispose()
    {
        foreach (var window in (nint[])[.. _sides, .. _dark])
            if (window != 0)
                Native.DestroyWindow(window);
        foreach (var bitmap in _drawn)
            bitmap?.Dispose();
    }
}
