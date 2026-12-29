using System.Runtime.InteropServices;
using System.Runtime.Versioning;

using TheKrystalShip.Desktop.Captures;
using TheKrystalShip.Desktop.Screen;

namespace TheKrystalShip.Desktop.Linux.X11;

/// <summary>The monitors of an X11 session and what they show.</summary>
/// <param name="cover">Where the bubble stands.</param>
[SupportedOSPlatform("linux")]
internal sealed unsafe class XScreen(XEyes eyes, Cover cover) : IScreen
{
    public IReadOnlyList<MonitorInfo> Monitors()
    {
        lock (eyes.Gate)
        {
            var scale = Scale();
            var found = new List<(Area Bounds, bool Primary)>();
            var monitors = X.XRRGetMonitors(eyes.Display, eyes.Root, 1, out var count);
            for (var i = 0; i < count; i++)
                found.Add((new Area(monitors[i].X, monitors[i].Y, monitors[i].Width, monitors[i].Height), monitors[i].Primary != 0));
            if (monitors is not null)
                X.XRRFreeMonitors(monitors);
            if (found.Count == 0)
                found.Add((eyes.Properties.Place(eyes.Root)?.Area ?? throw new InvalidOperationException("This session has no monitor."), true));
            return [.. found.OrderByDescending(m => m.Primary).ThenBy(m => m.Bounds.X).ThenBy(m => m.Bounds.Y).Select((m, i) => new MonitorInfo(i + 1, m.Bounds, i == 0, scale))];
        }
    }

    // X has one scale for every monitor, the dots an inch the programs are told: 96 is a scale of 1.
    private double Scale()
    {
        var resources = Marshal.PtrToStringUTF8(X.XResourceManagerString(eyes.Display)) ?? "";
        var dpi = resources.Split('\n').FirstOrDefault(l => l.StartsWith("Xft.dpi:", StringComparison.Ordinal));
        return dpi is not null && double.TryParse(dpi["Xft.dpi:".Length..], System.Globalization.CultureInfo.InvariantCulture, out var dots) && dots >= 48 ? dots / 96 : 1;
    }

    public Frame Capture(Area area) => cover.Without(eyes.Display, area, () => Take(area));

    // The picture is taken without the bubble, which every glance after it has again.
    public (Frame Shown, Frame Seen) Look(Area area) => (Capture(area), Glance(area));

    public Frame Glance(Area area)
    {
        var covered = cover.Area.Within(area);
        var frame = Take(area);
        return covered.IsEmpty ? frame : new Frame(area.Width, area.Height, frame.Pixels) { Covered = covered with { X = covered.X - area.X, Y = covered.Y - area.Y } };
    }

    private Frame Take(Area area)
    {
        const int zPixmap = 2;
        lock (eyes.Gate)
        {
            var image = X.XGetImage(eyes.Display, eyes.Root, area.X, area.Y, (uint)area.Width, (uint)area.Height, nuint.MaxValue, zPixmap);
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

    public IFilm Film(Area area, int width, int height) => new PlainFilm(this, width, height);
}
