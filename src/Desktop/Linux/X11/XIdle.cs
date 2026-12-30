using System.Runtime.Versioning;

namespace TheKrystalShip.Desktop.Linux.X11;

/// <summary>How long nobody has used the mouse or the keyboard, which the X server counts for whoever locks the screen.</summary>
[SupportedOSPlatform("linux")]
internal static unsafe class XIdle
{
    /// <summary>The time since the last input of any device; no time at all where the server does not count it.</summary>
    public static TimeSpan Of(nint display)
    {
        if (X.XSyncQueryExtension(display, out _, out _) == 0 || X.XSyncInitialize(display, out _, out _) == 0)
            return TimeSpan.Zero;
        var counters = X.XSyncListSystemCounters(display, out var count);
        try
        {
            for (var i = 0; i < count; i++)
                if (System.Runtime.InteropServices.Marshal.PtrToStringUTF8(counters[i].Name) == "IDLETIME" && X.XSyncQueryCounter(display, counters[i].Counter, out var at) != 0)
                    return TimeSpan.FromMilliseconds(((long)at.High << 32) + at.Low);
        }
        finally
        {
            if (counters is not null)
                X.XSyncFreeSystemCounterList(counters);
        }

        return TimeSpan.Zero;
    }
}
