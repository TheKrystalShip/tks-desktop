using System.Runtime.InteropServices;
using System.Runtime.Versioning;

using TheKrystalShip.Desktop.Captures;
using TheKrystalShip.Desktop.Screen;

namespace TheKrystalShip.Desktop.Windows;

/// <summary>The monitors of the signed-in session, in physical pixels.</summary>
[SupportedOSPlatform("windows10.0.19041")]
internal sealed unsafe class WindowsScreen : IScreen
{
    /// <summary>Has Windows give this process every size and place in the pixels of the screen, whatever a monitor's scale.</summary>
    static WindowsScreen() => Native.SetProcessDpiAwarenessContext(-4);

    public IReadOnlyList<MonitorInfo> Monitors()
    {
        var handles = new List<nint>();
        var pinned = GCHandle.Alloc(handles);
        try
        {
            Native.EnumDisplayMonitors(0, 0, &Collect, GCHandle.ToIntPtr(pinned));
        }
        finally
        {
            pinned.Free();
        }

        var found = new List<(Area Bounds, Area Room, bool Primary, double Scale)>();
        foreach (var handle in handles)
        {
            var info = new Native.MonitorData { Bytes = (uint)sizeof(Native.MonitorData) };
            if (Native.GetMonitorInfoW(handle, ref info) == 0)
                continue;
            var scale = Native.GetDpiForMonitor(handle, 0, out var dpi, out _) == 0 ? dpi / 96.0 : 1;
            found.Add((info.Monitor.Area, info.Work.Area, (info.Flags & 1) != 0, scale));
        }

        if (found.Count == 0)
            throw new InvalidOperationException("This session has no monitor.");
        return [.. found.OrderByDescending(m => m.Primary).ThenBy(m => m.Bounds.X).ThenBy(m => m.Bounds.Y)
            .Select((m, i) => new MonitorInfo(i + 1, m.Bounds, m.Primary, m.Scale) { Room = m.Room })];
    }

    [UnmanagedCallersOnly]
    private static int Collect(nint monitor, nint dc, Native.Rect* bounds, nint data)
    {
        ((List<nint>)GCHandle.FromIntPtr(data).Target!).Add(monitor);
        return 1;
    }

    public Frame Capture(Area area)
    {
        using var bitmap = new Bitmap(area.Width, area.Height);
        bitmap.TakeScreen(area.X, area.Y);
        return new Frame(area.Width, area.Height, bitmap.Pixels.ToArray());
    }

    public IFilm Film(Area area, int width, int height) => new ScreenFilm(area, width, height);

    // The bubble is in no picture, so every picture is good for both.
    public Frame Glance(Area area) => Capture(area);

    public (Frame Shown, Frame Seen) Look(Area area)
    {
        var one = Capture(area);
        return (one, one);
    }
}
