using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

using TheKrystalShip.Desktop.Bubble;
using TheKrystalShip.Desktop.Screen;

namespace TheKrystalShip.Desktop.Windows;

/// <summary>The bubble's window on Windows, which is in no screenshot.</summary>
[SupportedOSPlatform("windows10.0.19041")]
public sealed class BubbleWindow : IBubbleSurface
{
    private nint _window;
    private Bitmap? _bitmap;
    private bool _shown;

    // How often the window over this one is raised, in milliseconds: this one raises itself with every picture, and stands under it.
    private const long RaisedEvery = 1000;

    private long _raised;

    /// <summary>A window that stands right over the bubble, with what is to be pressed at its edge; none by itself.</summary>
    public nint Under { get; init; }

    /// <summary>The bubble's window by its class and its title, for another of this program's processes to stand under it.</summary>
    internal const string Kind = "STATIC", Name = "TKS Assistant bubble";

    public void Open() => _window = OpenOverlay(Kind, Name);

    /// <summary>
    /// Makes a window over every other, not yet shown, that is see-through where nothing is drawn, takes no focus and no click, and is in no
    /// screenshot. It belongs to the thread that asks for it.
    /// </summary>
    /// <param name="kind">The window's class.</param>
    /// <param name="title">Its title, which nobody sees.</param>
    /// <param name="seeThrough">Whether each pixel says how much it lets through. Without it the whole window does alike.</param>
    internal static nint OpenOverlay(string kind = Kind, string? title = null, bool seeThrough = true)
    {
        const uint popup = 0x80000000;
        const uint topMost = 0x8, transparent = 0x20, toolWindow = 0x80, layered = 0x80000, noActivate = 0x08000000;
        const uint excludeFromCapture = 0x11;
        var window = Native.CreateWindowExW(topMost | transparent | toolWindow | layered | noActivate, kind, title, popup, 0, 0, 1, 1, 0, 0, 0, 0);
        // Windows keeps a layered window out of captures only when its transparency is set for the whole of it. What each pixel
        // lets through then comes from the compositor, which reads the alpha of a window whose blur has an empty region.
        const uint wholeAlpha = 2, enabled = 1, region = 2;
        if (seeThrough)
        {
            var nothing = Native.CreateRectRgn(0, 0, -1, -1);
            Native.DwmEnableBlurBehindWindow(window, new Native.BlurBehind { Flags = enabled | region, Enable = 1, Region = nothing });
            Native.DeleteObject(nothing);
        }

        if (window == 0 || Native.SetLayeredWindowAttributes(window, 0, 255, wholeAlpha) == 0
            || Native.SetWindowDisplayAffinity(window, excludeFromCapture) == 0)
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        return window;
    }

    public bool Animates => Native.SystemParametersInfoW(0x1042, 0, out var on, 0) == 0 || on != 0;

    public Area WorkArea(MonitorInfo monitor) => WorkAreaOf(monitor);

    internal static Area WorkAreaOf(MonitorInfo monitor)
    {
        var info = new Native.MonitorData { Bytes = (uint)Marshal.SizeOf<Native.MonitorData>() };
        var bounds = monitor.Bounds;
        var centre = new Native.Point { X = bounds.X + bounds.Width / 2, Y = bounds.Y + bounds.Height / 2 };
        return Native.GetMonitorInfoW(Native.MonitorFromPoint(centre, 2), ref info) != 0
            ? new Area(info.Work.Left, info.Work.Top, info.Work.Right - info.Work.Left, info.Work.Bottom - info.Work.Top)
            : bounds;
    }

    public void Draw(int x, int y, int size, ReadOnlySpan<byte> pixels)
    {
        const nint topMost = -1;
        const uint noActivate = 0x10;
        const uint sourceCopy = 0x00CC0020;
        const int showNoActivate = 8;
        while (Native.PeekMessageW(out var message, _window, 0, 0, 1) != 0)
            Native.DispatchMessageW(message);
        if (_bitmap is null || _bitmap.Width != size)
        {
            _bitmap?.Dispose();
            _bitmap = new Bitmap(size, size);
        }

        pixels.CopyTo(_bitmap.Pixels);
        // A hidden window keeps no picture, so it is shown before it is drawn.
        if (!_shown)
            Native.ShowWindow(_window, showNoActivate);
        _shown = true;
        if (Under != 0 && Environment.TickCount64 - _raised > RaisedEvery)
        {
            // Another thread's window: it is asked, and not waited for.
            const uint noSize = 0x1, noMove = 0x2, notWaited = 0x4000;
            Native.SetWindowPos(Under, topMost, 0, 0, 0, 0, noActivate | noSize | noMove | notWaited);
            _raised = Environment.TickCount64;
        }

        Native.SetWindowPos(_window, Under != 0 ? Under : topMost, x, y, size, size, noActivate);
        var dc = Native.GetDC(_window);
        Native.BitBlt(dc, 0, 0, size, size, _bitmap.Dc, 0, 0, sourceCopy);
        Native.ReleaseDC(_window, dc);
    }

    public void Hide()
    {
        Native.ShowWindow(_window, 0);
        _shown = false;
    }

    public void Dispose()
    {
        _bitmap?.Dispose();
        if (_window != 0)
            Native.DestroyWindow(_window);
    }
}
