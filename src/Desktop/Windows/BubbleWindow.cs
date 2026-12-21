using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

using TheKrystalShip.Desktop.Bubble;
using TheKrystalShip.Desktop.Screen;

namespace TheKrystalShip.Desktop.Windows;

/// <summary>
/// The speaking bubble in a window of its own, at the lower right of the monitor the agent works on and the size of Pocket's
/// floating one. It stands over every window, takes no focus and no click, and is in no screenshot.
/// </summary>
/// <remarks>It has a thread of its own, which sleeps while the bubble is not shown, so nothing waits for its drawing.</remarks>
[SupportedOSPlatform("windows10.0.19041")]
public sealed class BubbleWindow : IBubble, IDisposable
{
    // Pocket's floating bubble: the box of 164 with its core, 72 across, at 48.
    private const double Box = SpeakingPresence.Box * 48 / 72;
    private const double Margin = 12;

    private readonly (byte R, byte G, byte B) _accent;
    private readonly Lock _gate = new();
    private readonly AutoResetEvent _asked = new(false);
    private readonly Thread _thread;
    private MonitorInfo? _on;
    private bool _shown;
    private bool _ended;

    public BubbleWindow((byte R, byte G, byte B) accent)
    {
        _accent = accent;
        _thread = new Thread(Run) { IsBackground = true, Name = "bubble" };
        _thread.Start();
    }

    public void Show(MonitorInfo monitor)
    {
        lock (_gate)
            (_on, _shown) = (monitor, true);
        _asked.Set();
    }

    public void Hide()
    {
        lock (_gate)
            _shown = false;
        _asked.Set();
    }

    private void Run()
    {
        try
        {
            Draw();
        }
        catch (Exception ex)
        {
            // The agent works without its bubble; the stop does not depend on it.
            Console.Error.WriteLine($"The bubble is not shown: {ex}");
        }
    }

    private void Draw()
    {
        const uint popup = 0x80000000;
        const uint topMost = 0x8, transparent = 0x20, toolWindow = 0x80, layered = 0x80000, noActivate = 0x08000000;
        const uint excludeFromCapture = 0x11;
        const int hide = 0, showNoActivate = 8;
        var window = Native.CreateWindowExW(topMost | transparent | toolWindow | layered | noActivate, "STATIC", null, popup, 0, 0, 1, 1, 0, 0, 0, 0);
        // Windows keeps a layered window out of captures only when its transparency is set for the whole of it. What each pixel
        // lets through then comes from the compositor, which reads the alpha of a window whose blur has an empty region.
        const uint wholeAlpha = 2, enabled = 1, region = 2;
        var nothing = Native.CreateRectRgn(0, 0, -1, -1);
        Native.DwmEnableBlurBehindWindow(window, new Native.BlurBehind { Flags = enabled | region, Enable = 1, Region = nothing });
        Native.DeleteObject(nothing);
        if (Native.SetLayeredWindowAttributes(window, 0, 255, wholeAlpha) == 0 || Native.SetWindowDisplayAffinity(window, excludeFromCapture) == 0)
            throw new Win32Exception(Marshal.GetLastPInvokeError());

        var model = new SpeakingPresence();
        var painter = new BubblePainter();
        Bitmap? bitmap = null;
        var visible = false;
        var clock = Stopwatch.StartNew();
        var last = clock.Elapsed;
        while (true)
        {
            var state = model.State;
            _asked.WaitOne(!visible ? Timeout.Infinite : state.Calm ? 50 : 16);
            while (Native.PeekMessageW(out var message, window, 0, 0, 1) != 0)
                Native.DispatchMessageW(message);

            MonitorInfo? on;
            bool shown;
            lock (_gate)
            {
                if (_ended)
                    break;
                (on, shown) = (_on, _shown);
            }

            var now = clock.Elapsed;
            var step = visible ? Math.Min(0.05, (now - last).TotalSeconds) : 0;
            last = now;
            if (shown)
                model.Start(reduced: !Animates());
            else
                model.Stop();
            model.Step(step, 0);

            // Out of sight once it has risen out: what the reference still settles then is the shadow, which is not drawn here.
            var drawn = on is not null && state.Phase != PresencePhase.Idle;
            if (drawn)
            {
                var size = (int)Math.Round(Box * on!.Scale);
                if (bitmap is null || bitmap.Width != size)
                {
                    bitmap?.Dispose();
                    bitmap = new Bitmap(size, size);
                }

                painter.Paint(state, size, _accent, bitmap.Pixels);
                if (!visible)
                    Native.ShowWindow(window, showNoActivate);
                Put(window, bitmap, Place(on, size));
            }
            else if (visible)
            {
                Native.ShowWindow(window, hide);
            }

            visible = drawn;
        }

        bitmap?.Dispose();
        Native.DestroyWindow(window);
    }

    private static bool Animates() => Native.SystemParametersInfoW(0x1042, 0, out var on, 0) == 0 || on != 0;

    // Over the taskbar's edge, in the corner the person's windows use least.
    private static Native.Point Place(MonitorInfo on, int size)
    {
        var info = new Native.MonitorData { Bytes = (uint)Marshal.SizeOf<Native.MonitorData>() };
        var centre = new Native.Point { X = on.Bounds.X + on.Bounds.Width / 2, Y = on.Bounds.Y + on.Bounds.Height / 2 };
        var (right, bottom) = Native.GetMonitorInfoW(Native.MonitorFromPoint(centre, 2), ref info) != 0
            ? (info.Work.Right, info.Work.Bottom)
            : (on.Bounds.Right, on.Bounds.Bottom);
        var margin = (int)(Margin * on.Scale);
        return new Native.Point { X = right - size - margin, Y = bottom - size - margin };
    }

    private static void Put(nint window, Bitmap bitmap, Native.Point at)
    {
        const nint topMost = -1;
        const uint noActivate = 0x10;
        const uint sourceCopy = 0x00CC0020;
        Native.SetWindowPos(window, topMost, at.X, at.Y, bitmap.Width, bitmap.Height, noActivate);
        var dc = Native.GetDC(window);
        Native.BitBlt(dc, 0, 0, bitmap.Width, bitmap.Height, bitmap.Dc, 0, 0, sourceCopy);
        Native.ReleaseDC(window, dc);
    }

    public void Dispose()
    {
        lock (_gate)
            _ended = true;
        _asked.Set();
        _thread.Join(TimeSpan.FromSeconds(2));
        _asked.Dispose();
    }
}
