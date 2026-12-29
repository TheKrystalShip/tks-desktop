using System.Runtime.InteropServices;
using System.Runtime.Versioning;

using TheKrystalShip.Desktop.Stop;

namespace TheKrystalShip.Desktop.Linux.X11;

/// <summary>
/// Listens for the person's double Escape on X11, whatever window has the focus or has taken the keyboard for itself, on a
/// thread that does nothing else. Every keyboard counts but the X server's test one, which is what this program presses.
/// </summary>
[SupportedOSPlatform("linux")]
internal sealed unsafe class XWatch : IDisposable
{
    private const int GenericEvent = 35, MappingNotify = 34, RawPress = 13, RawRelease = 14, AllMasters = 1, AllDevices = 0;
    private const nuint EscapeKey = 0xFF1B;

    private readonly EmergencyStop _stop;
    private readonly Thread _thread;
    private readonly ManualResetEventSlim _started = new();
    private volatile bool _ended;

    public XWatch(EmergencyStop stop)
    {
        _stop = stop;
        _thread = new Thread(Listen) { IsBackground = true, Priority = ThreadPriority.Highest, Name = "emergency stop" };
        _thread.Start();
        _started.Wait();
    }

    private void Listen()
    {
        nint display = 0;
        try
        {
            display = X.Connect();
            // From version 2.2 on, raw events come while another program holds the keyboard too.
            int major = 2, minor = 2;
            if (X.XIQueryVersion(display, ref major, ref minor) != 0 || (major, minor).CompareTo((2, 2)) < 0)
                throw new InvalidOperationException("this X server has no raw input");
            var mask = stackalloc byte[4];
            mask[RawPress / 8] |= 1 << (RawPress % 8);
            mask[RawRelease / 8] |= 1 << (RawRelease % 8);
            var masks = new X.EventMask { Device = AllMasters, Length = 4, Mask = mask };
            X.XISelectEvents(display, X.XDefaultRootWindow(display), &masks, 1);
            X.XSync(display, 0);

            var escape = new DoubleEscape(_stop.Pull);
            _stop.Heard = true;
            _started.Set();
            var waited = new X.Waited { File = X.XConnectionNumber(display), Wanted = 1 };
            while (!_ended)
            {
                if (X.XPending(display) == 0)
                {
                    if (X.poll(ref waited, 1, 500) > 0 && (waited.Got & ~1) != 0)
                        throw new InvalidOperationException("the X server went away");
                    continue;
                }

                X.XNextEvent(display, out var e);
                if (e.Type == MappingNotify)
                    X.XRefreshKeyboardMapping(ref e);
                if (e.Type != GenericEvent || X.XGetEventData(display, ref e) == 0)
                    continue;
                if (e.Kind is RawPress or RawRelease)
                    Read(display, (X.RawInput*)e.Data, e.Kind == RawPress, escape);
                X.XFreeEventData(display, ref e);
            }
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"The emergency stop cannot be heard, so nothing may act: {ex.Message}");
        }
        finally
        {
            _stop.Heard = false;
            _started.Set();
            if (display != 0)
                X.XCloseDisplay(display);
        }
    }

    private static void Read(nint display, X.RawInput* key, bool down, DoubleEscape escape)
    {
        if (!Sends(display, key->Source))
            escape.Key(X.XkbKeycodeToKeysym(display, (byte)key->Detail, 0, 0) == EscapeKey, down, TimeSpan.FromMilliseconds(key->Time));
    }

    // Whether the device is the test keyboard. One that cannot be told is taken for the person's.
    private static bool Sends(nint display, int device)
    {
        var info = X.XIQueryDevice(display, device, out var count);
        if (info is null)
            return false;
        try
        {
            return count > 0 && Marshal.PtrToStringUTF8(info->Name)?.EndsWith("XTEST keyboard", StringComparison.Ordinal) == true;
        }
        finally
        {
            X.XIFreeDeviceInfo(info);
        }
    }

    public void Dispose()
    {
        _ended = true;
        _thread.Join(TimeSpan.FromSeconds(2));
        _started.Dispose();
    }
}
