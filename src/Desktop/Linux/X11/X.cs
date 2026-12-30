using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace TheKrystalShip.Desktop.Linux.X11;

/// <summary>The functions of the X libraries the desktop is worked with, with their structures as a 64-bit Linux lays them out.</summary>
[SupportedOSPlatform("linux")]
internal static unsafe partial class X
{
    private const string X11 = "libX11.so.6", Test = "libXtst.so.6", Input = "libXi.so.6", Randr = "libXrandr.so.2", Fixes = "libXfixes.so.3", Shape = "libXext.so.6", Composite = "libXcomposite.so.1";

    [StructLayout(LayoutKind.Explicit, Size = 136)]
    public struct Attributes
    {
        [FieldOffset(0)] public int X; [FieldOffset(4)] public int Y; [FieldOffset(8)] public int Width; [FieldOffset(12)] public int Height; [FieldOffset(16)] public int Border; [FieldOffset(20)] public int Depth;
        [FieldOffset(32)] public nint Visual; [FieldOffset(44)] public int Kind;
        [FieldOffset(92)] public int MapState; [FieldOffset(120)] public int OverrideRedirect;
    }

    [StructLayout(LayoutKind.Explicit, Size = 136)]
    public struct Image
    {
        [FieldOffset(0)] public int Width; [FieldOffset(4)] public int Height; [FieldOffset(16)] public byte* Data;
        [FieldOffset(44)] public int BytesPerLine; [FieldOffset(48)] public int BitsPerPixel;
    }

    [StructLayout(LayoutKind.Explicit, Size = 56)]
    public struct Monitor
    {
        [FieldOffset(8)] public int Primary;
        [FieldOffset(20)] public int X; [FieldOffset(24)] public int Y; [FieldOffset(28)] public int Width; [FieldOffset(32)] public int Height;
    }

    [StructLayout(LayoutKind.Explicit, Size = 192)]
    public struct Event
    {
        [FieldOffset(0)] public int Type;
        // A generic event's cookie.
        [FieldOffset(32)] public int Extension; [FieldOffset(36)] public int Kind; [FieldOffset(48)] public void* Data;
        // A button of the mouse.
        [FieldOffset(72)] public int RootX; [FieldOffset(76)] public int RootY; [FieldOffset(84)] public uint Button;
        // A property that changed.
        [FieldOffset(32)] public nint EventWindow; [FieldOffset(40)] public nint PropertyName; [FieldOffset(56)] public int PropertyState;
        // A program asks for what is on the clipboard.
        [FieldOffset(40)] public nint Requestor; [FieldOffset(56)] public nint Target; [FieldOffset(64)] public nint Into; [FieldOffset(72)] public nint At;
        // The answer to that.
        [FieldOffset(32)] public nint Answered; [FieldOffset(40)] public nint Selection; [FieldOffset(48)] public nint Form; [FieldOffset(56)] public nint Put; [FieldOffset(64)] public nint When;
        // A client message.
        [FieldOffset(32)] public nint Window; [FieldOffset(40)] public nint MessageType; [FieldOffset(48)] public int Format;
        [FieldOffset(56)] public fixed long Longs[5];
    }

    [StructLayout(LayoutKind.Explicit)]
    public struct RawInput
    {
        [FieldOffset(36)] public int Kind; [FieldOffset(40)] public nuint Time; [FieldOffset(52)] public int Source; [FieldOffset(56)] public int Detail;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct EventMask { public int Device, Length; public byte* Mask; }

    [StructLayout(LayoutKind.Explicit, Size = 40)]
    public struct Device { [FieldOffset(0)] public int Id; [FieldOffset(8)] public nint Name; }

    [StructLayout(LayoutKind.Explicit, Size = 64)]
    public struct VisualInfo { [FieldOffset(0)] public nint Visual; }

    [StructLayout(LayoutKind.Explicit, Size = 112)]
    public struct WindowSettings
    {
        [FieldOffset(8)] public nuint Background; [FieldOffset(24)] public nuint Border; [FieldOffset(72)] public nint Events; [FieldOffset(88)] public int OverrideRedirect; [FieldOffset(96)] public nint Colours;
    }

    [LibraryImport(X11)] public static partial int XInitThreads();
    [LibraryImport(X11)] public static partial nint XOpenDisplay(nint name);
    [LibraryImport(X11)] public static partial int XCloseDisplay(nint display);
    [LibraryImport(X11)] public static partial nint XSetErrorHandler(delegate* unmanaged<nint, nint, int> handler);
    [LibraryImport(X11)] public static partial nint XDefaultRootWindow(nint display);
    [LibraryImport(X11)] public static partial int XConnectionNumber(nint display);
    [LibraryImport(X11)] public static partial int XSync(nint display, int discard);
    [LibraryImport(X11)] public static partial int XFlush(nint display);
    [LibraryImport(X11)] public static partial int XPending(nint display);
    [LibraryImport(X11)] public static partial int XNextEvent(nint display, out Event e);
    [LibraryImport(X11)] public static partial int XGetEventData(nint display, ref Event e);
    [LibraryImport(X11)] public static partial void XFreeEventData(nint display, ref Event e);
    [LibraryImport(X11)] public static partial int XRefreshKeyboardMapping(ref Event e);
    [LibraryImport(X11)] public static partial int XFree(nint data);
    [LibraryImport(X11, StringMarshalling = StringMarshalling.Utf8)] public static partial nint XInternAtom(nint display, string name, int onlyIfExists);
    [LibraryImport(X11)]
    public static partial int XGetWindowProperty(nint display, nint window, nint property, nint offset, nint length, int delete, nint wanted,
        out nint type, out int format, out nuint items, out nuint after, out nint value);
    [LibraryImport(X11)] public static partial int XGetWindowAttributes(nint display, nint window, out Attributes attributes);
    [LibraryImport(X11)] public static partial int XTranslateCoordinates(nint display, nint from, nint to, int x, int y, out int toX, out int toY, out nint child);
    [LibraryImport(X11)] public static partial int XQueryTree(nint display, nint window, out nint root, out nint parent, out nint* children, out uint count);
    [LibraryImport(X11)] public static partial int XSendEvent(nint display, nint window, int propagate, nint mask, ref Event e);
    [LibraryImport(X11)] public static partial int XQueryPointer(nint display, nint window, nint* root, nint* child, int* rootX, int* rootY, int* x, int* y, uint* mask);
    [LibraryImport(X11)] public static partial Image* XGetImage(nint display, nint drawable, int x, int y, uint width, uint height, nuint planes, int format);
    [LibraryImport(X11)] public static partial Image* XCreateImage(nint display, nint visual, uint depth, int format, int offset, byte* data, uint width, uint height, int pad, int bytesPerLine);
    [LibraryImport(X11)] public static partial int XPutImage(nint display, nint drawable, nint gc, Image* image, int fromX, int fromY, int x, int y, uint width, uint height);
    [LibraryImport(X11)] public static partial nint XResourceManagerString(nint display);
    [LibraryImport(X11, StringMarshalling = StringMarshalling.Utf8)] public static partial nint XGetSelectionOwner(nint display, nint selection);

    [LibraryImport(X11)] public static partial int XSetSelectionOwner(nint display, nint selection, nint owner, nint time);
    [LibraryImport(X11)] public static partial int XConvertSelection(nint display, nint selection, nint target, nint property, nint requestor, nint time);
    [LibraryImport(X11)] public static partial int XDeleteProperty(nint display, nint window, nint property);
    [LibraryImport(X11)] public static partial int XSelectInput(nint display, nint window, nint events);
    [LibraryImport(X11)] private static partial nint XGetAtomName(nint display, nint atom);

    /// <summary>The name an atom stands for; empty for none.</summary>
    public static string NameOf(nint display, nint atom)
    {
        var name = XGetAtomName(display, atom);
        var text = Marshal.PtrToStringUTF8(name) ?? "";
        if (name != 0)
            XFree(name);
        return text;
    }

    [LibraryImport(X11)] public static partial int XDisplayKeycodes(nint display, out int least, out int most);
    [LibraryImport(X11)] public static partial nuint* XGetKeyboardMapping(nint display, byte first, int count, out int each);
    [LibraryImport(X11)] public static partial int XChangeKeyboardMapping(nint display, int first, int each, nuint* symbols, int count);
    [LibraryImport(X11)] public static partial nuint XkbKeycodeToKeysym(nint display, byte code, int group, int level);

    [LibraryImport(X11)] public static partial int XMatchVisualInfo(nint display, int screen, int depth, int kind, out VisualInfo info);
    [LibraryImport(X11)] public static partial nint XCreateColormap(nint display, nint window, nint visual, int allocate);
    [LibraryImport(X11)]
    public static partial nint XCreateWindow(nint display, nint parent, int x, int y, uint width, uint height, uint border, int depth, uint kind, nint visual, nuint mask, in WindowSettings settings);
    [LibraryImport(X11)] public static partial int XDestroyWindow(nint display, nint window);
    [LibraryImport(X11)] public static partial int XMapRaised(nint display, nint window);
    [LibraryImport(X11)] public static partial int XClearWindow(nint display, nint window);
    [LibraryImport(X11)] public static partial int XSetWindowBackground(nint display, nint window, nuint pixel);
    [LibraryImport(X11)]
    public static partial int XChangeProperty(nint display, nint window, nint property, nint type, int format, int mode, long* values, int count);
    [LibraryImport(X11)] public static partial int XUnmapWindow(nint display, nint window);
    [LibraryImport(X11)] public static partial int XMoveResizeWindow(nint display, nint window, int x, int y, uint width, uint height);
    [LibraryImport(X11)] public static partial nint XCreateGC(nint display, nint drawable, nuint mask, nint values);
    [LibraryImport(X11)] public static partial nint XCreateBitmapFromData(nint display, nint drawable, byte* data, uint width, uint height);
    [LibraryImport(X11)] public static partial int XFreePixmap(nint display, nint pixmap);

    [LibraryImport(Test)] public static partial int XTestFakeMotionEvent(nint display, int screen, int x, int y, nuint delay);
    [LibraryImport(Test)] public static partial int XTestFakeButtonEvent(nint display, uint button, int down, nuint delay);
    [LibraryImport(Test)] public static partial int XTestFakeKeyEvent(nint display, uint code, int down, nuint delay);

    [LibraryImport(Input)] public static partial int XIQueryVersion(nint display, ref int major, ref int minor);
    [LibraryImport(Input)] public static partial int XISelectEvents(nint display, nint window, EventMask* masks, int count);
    [LibraryImport(Input)] public static partial Device* XIQueryDevice(nint display, int which, out int count);
    [LibraryImport(Input)] public static partial void XIFreeDeviceInfo(Device* devices);

    [LibraryImport(Randr)] public static partial Monitor* XRRGetMonitors(nint display, nint window, int active, out int count);
    [LibraryImport(Randr)] public static partial void XRRFreeMonitors(Monitor* monitors);

    [LibraryImport(Fixes)] public static partial int XFixesQueryExtension(nint display, out int events, out int errors);
    [LibraryImport(Fixes)] public static partial void XFixesSelectSelectionInput(nint display, nint window, nint selection, nuint events);
    [LibraryImport(Fixes)] public static partial nint XFixesCreateRegion(nint display, nint rectangles, int count);
    [LibraryImport(Fixes)] public static partial void XFixesSetWindowShapeRegion(nint display, nint window, int kind, int x, int y, nint region);
    [LibraryImport(Fixes)] public static partial void XFixesDestroyRegion(nint display, nint region);
    /// <summary>A number of the server's: its low half stands after its high one.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct SyncValue { public int High; public uint Low; }

    [StructLayout(LayoutKind.Sequential)]
    public struct SystemCounter { public nint Name; public nint Counter; public SyncValue Step; }

    [LibraryImport(Shape)] public static partial int XSyncQueryExtension(nint display, out int events, out int errors);
    [LibraryImport(Shape)] public static partial int XSyncInitialize(nint display, out int major, out int minor);
    [LibraryImport(Shape)] public static partial SystemCounter* XSyncListSystemCounters(nint display, out int count);
    [LibraryImport(Shape)] public static partial void XSyncFreeSystemCounterList(SystemCounter* counters);
    [LibraryImport(Shape)] public static partial int XSyncQueryCounter(nint display, nint counter, out SyncValue value);
    [LibraryImport(Shape)] public static partial void XShapeCombineMask(nint display, nint window, int kind, int x, int y, nint mask, int operation);

    [LibraryImport(X11)] public static partial int XRestackWindows(nint display, nint* windows, int count);
    [LibraryImport(Composite)] public static partial nint XCompositeNameWindowPixmap(nint display, nint window);

    [StructLayout(LayoutKind.Sequential)]
    public struct Waited { public int File; public short Wanted, Got; }

    [LibraryImport("libc")] public static partial int pipe(int[] ends);
    [LibraryImport("libc")] public static partial nint read(int file, byte* into, nuint count);
    [LibraryImport("libc")] public static partial nint write(int file, byte* from, nuint count);
    [LibraryImport("libc")] public static partial int poll(ref Waited waited, nuint count, int milliseconds);

    static X()
    {
        XInitThreads();
        XSetErrorHandler(&Ignore);
    }

    // A window may close between being listed and being asked about. Xlib ends the whole program over that unless it is told not to.
    [UnmanagedCallersOnly]
    private static int Ignore(nint display, nint error) => 0;

    /// <summary>A connection to the X server of this session.</summary>
    public static nint Connect() => XOpenDisplay(0) is var display and not 0
        ? display
        : throw new InvalidOperationException($"There is no X server at DISPLAY '{Environment.GetEnvironmentVariable("DISPLAY")}'.");
}
