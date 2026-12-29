using System.Runtime.InteropServices;
using System.Runtime.Versioning;

using TheKrystalShip.Desktop.App;
using TheKrystalShip.Desktop.Screen;

namespace TheKrystalShip.Desktop.Windows.App;

/// <summary>
/// The window the voice page fills, at the top of the screen in the middle, under the bubble: see-through but for the words the page draws. Like the
/// bubble it is in no screenshot, and every click goes through it.
/// </summary>
[SupportedOSPlatform("windows10.0.19041")]
internal sealed unsafe class PageWindow(string profile) : IPageWindow
{
    // Room for a side at its widest and the shadow around it, twice, and for the card below the bubble with an answer and what was captured.
    private const int Width = 800, Height = 600;

    private const string Kind = "TksDesktopPage";

    private WebView? _view;

    public nint Handle { get; } = Open();

    public Area Area { get; private set; }

    public double Scale { get; private set; } = 1;

    private static nint Open()
    {
        const int black = 4;
        fixed (char* name = Kind)
        {
            // Black is the one brush of Windows that leaves a window empty where nothing else is drawn: its colour is nothing, and it sets no opacity.
            var type = new AppNative.WindowClass
            {
                Bytes = (uint)sizeof(AppNative.WindowClass), Procedure = &Procedure, Instance = AppNative.GetModuleHandleW(0), Name = name, Background = AppNative.GetStockObject(black),
            };
            AppNative.RegisterClassExW(type);
        }

        return BubbleWindow.OpenOverlay(Kind);
    }

    [UnmanagedCallersOnly]
    private static nint Procedure(nint window, uint message, nuint w, nint l) => AppNative.DefWindowProcW(window, message, w, l);

    public bool Stand(MonitorInfo monitor)
    {
        const nint topMost = -1;
        const uint noActivate = 0x10, show = 0x40;
        var room = BubbleWindow.WorkAreaOf(monitor);
        var (width, height) = ((int)(Width * monitor.Scale), (int)(Height * monitor.Scale));
        var area = new Area(room.X + (room.Width - width) / 2, room.Y, width, height);
        if (area == Area)
            return false;
        (Area, Scale) = (area, monitor.Scale);
        Native.SetWindowPos(Handle, topMost, area.X, area.Y, area.Width, area.Height, noActivate | show);
        _view?.Fill((area.Width, area.Height));
        return true;
    }

    public IPageView Open(Uri page, Action<string> heard, Action<string> failed) => _view = new WebView(Handle, (Area.Width, Area.Height), background: 0, profile, page, heard, failed);

    public void Copy(string text)
    {
        const uint unicode = 13, movable = 2;
        if (AppNative.OpenClipboard(Handle) == 0)
            return;
        AppNative.EmptyClipboard();
        var memory = AppNative.GlobalAlloc(movable, (nuint)((text.Length + 1) * sizeof(char)));
        if (memory != 0)
        {
            var to = new Span<char>(AppNative.GlobalLock(memory), text.Length + 1);
            text.CopyTo(to);
            to[^1] = '\0';
            AppNative.GlobalUnlock(memory);
            // From here on the memory is the clipboard's.
            if (AppNative.SetClipboardData(unicode, memory) == 0)
                AppNative.GlobalFree(memory);
        }

        AppNative.CloseClipboard();
    }

    public void Dispose() => Native.DestroyWindow(Handle);
}
