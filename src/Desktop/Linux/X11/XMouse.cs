using System.Runtime.InteropServices;
using System.Runtime.Versioning;

using TheKrystalShip.Desktop.App;

namespace TheKrystalShip.Desktop.Linux.X11;

/// <summary>
/// Hears the person's mouse at the bubble and the words beside it, whose windows let every click through. While the person points at something there to press, a window that nothing
/// is seen of stands under their pointer and takes the press; the agent's own pointer, the X server's test device, takes it away again and clicks what lies below.
/// </summary>
[SupportedOSPlatform("linux")]
internal sealed unsafe class XMouse : IDisposable
{
    private const int GenericEvent = 35, ButtonPress = 4, ButtonRelease = 5, RawMotion = 17, AllMasters = 1;
    // It is moved along with the pointer, and is large enough for a hand that shakes between the press and the release.
    private const int Side = 48;

    private readonly Func<PointerPlaces> _places;
    private readonly Action<PointerOver, int> _pointed;
    private readonly Action<PointerOver, bool, int, int> _pressed;
    private readonly Thread _thread;
    private volatile bool _ended;

    public XMouse(Func<PointerPlaces> places, Action<PointerOver, int> pointed, Action<PointerOver, bool, int, int> pressed)
    {
        (_places, _pointed, _pressed) = (places, pointed, pressed);
        _thread = new Thread(Listen) { IsBackground = true, Priority = ThreadPriority.Highest, Name = "bubble mouse" };
        _thread.Start();
    }

    private void Listen()
    {
        try
        {
            var display = X.Connect();
            int major = 2, minor = 2;
            X.XIQueryVersion(display, ref major, ref minor);
            var root = X.XDefaultRootWindow(display);
            var mask = stackalloc byte[4];
            mask[RawMotion / 8] |= 1 << (RawMotion % 8);
            var masks = new X.EventMask { Device = AllMasters, Length = 4, Mask = mask };
            X.XISelectEvents(display, root, &masks, 1);

            const nuint overrideRedirect = 0x200, events = 0x800;
            const int inputOnly = 2, pressAndRelease = 0x4 | 0x8;
            var catcher = X.XCreateWindow(display, root, 0, 0, Side, Side, 0, 0, inputOnly, 0, overrideRedirect | events, new X.WindowSettings { OverrideRedirect = 1, Events = pressAndRelease });
            X.XSync(display, 0);
            Follow(display, root, catcher);
            X.XCloseDisplay(display);
        }
        catch (InvalidOperationException ex)
        {
            DesktopApp.Log("The bubble cannot be clicked: " + ex.Message);
        }
    }

    private void Follow(nint display, nint root, nint catcher)
    {
        var (over, cross, takes) = (PointerOver.Nothing, -1, false);
        PointerOver? down = null;
        var sends = new Dictionary<int, bool>();
        var waited = new X.Waited { File = X.XConnectionNumber(display), Wanted = 1 };
        while (!_ended)
        {
            if (X.XPending(display) == 0)
            {
                _ = X.poll(ref waited, 1, 300);
                // What stands there changes without the mouse too.
                if (X.XPending(display) == 0 && !takes)
                    continue;
                if (X.XPending(display) == 0)
                {
                    Look(byPerson: true);
                    continue;
                }
            }

            X.XNextEvent(display, out var e);
            if (e.Type == ButtonPress && e.Button is 1 or 3)
            {
                down = _places().At(e.RootX, e.RootY);
            }
            else if (e.Type == ButtonRelease && e.Button is 1 or 3 && down is { } on)
            {
                down = null;
                if (on is not (PointerOver.Nothing or PointerOver.Side))
                    _pressed(on, e.Button == 3, e.RootX, e.RootY);
            }
            else if (e.Type == GenericEvent && X.XGetEventData(display, ref e) != 0)
            {
                var moved = e.Kind == RawMotion;
                var source = moved ? ((X.RawInput*)e.Data)->Source : 0;
                X.XFreeEventData(display, ref e);
                // Moves come by the hundred, and only where the pointer is now counts.
                if (moved)
                    Look(byPerson: !Sends(source));
            }
        }

        void Look(bool byPerson)
        {
            int x, y, ignored;
            nint window;
            uint buttons;
            X.XQueryPointer(display, root, &window, &window, &x, &y, &ignored, &ignored, &buttons);
            var places = _places();
            var now = byPerson ? places.At(x, y) : PointerOver.Nothing;
            if (byPerson && (now, places.CrossAt(x, y)) is var on && on != (over, cross))
            {
                (over, cross) = on;
                _pointed(over, cross);
            }

            if (down is not null)
                return;
            if (now is PointerOver.Nothing or PointerOver.Side)
            {
                if (takes)
                    X.XUnmapWindow(display, catcher);
                takes = false;
            }
            else
            {
                X.XMoveResizeWindow(display, catcher, x - Side / 2, y - Side / 2, Side, Side);
                X.XMapRaised(display, catcher);
                takes = true;
            }

            X.XFlush(display);
        }

        // Whether the device is the test pointer. One that cannot be told is taken for the person's.
        bool Sends(int device)
        {
            if (sends.TryGetValue(device, out var known))
                return known;
            var info = X.XIQueryDevice(display, device, out var count);
            var test = info is not null && count > 0 && Marshal.PtrToStringUTF8(info->Name)?.EndsWith("XTEST pointer", StringComparison.Ordinal) == true;
            if (info is not null)
                X.XIFreeDeviceInfo(info);
            return sends[device] = test;
        }
    }

    public void Dispose()
    {
        _ended = true;
        _thread.Join(TimeSpan.FromSeconds(2));
    }
}
