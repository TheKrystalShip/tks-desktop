using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

using TheKrystalShip.Desktop.Screen;
using TheKrystalShip.Desktop.Tools;

namespace TheKrystalShip.Desktop.Windows.App;

/// <summary>The app's one ordinary window: its settings, and on the first start what it has to get, a page of the front's in a web view. It is made when it is asked for and gone when it is closed.</summary>
[SupportedOSPlatform("windows10.0.19041")]
internal sealed unsafe class SettingsWindow : IDisposable
{
    private const int Width = 780, Height = 680;
    // Krystal Blue Dark's canvas, until the page draws its own palette's.
    private const uint Ground = 0x140F0BFF;

    private static SettingsWindow? s_one;
    private static bool s_registered;

    private readonly Action _front;
    private readonly Action _closed;
    private readonly WebView _view;
    private nint _window;

    /// <param name="title">What its title bar says.</param>
    /// <param name="monitor">The one it opens on.</param>
    /// <param name="heard">Told each message of the page.</param>
    /// <param name="front">Told when the person comes back to it.</param>
    /// <param name="closed">Told when the person has closed it; it is to be disposed of then.</param>
    public SettingsWindow(string title, MonitorInfo monitor, string profile, Uri page, Action<string> heard, Action front, Action closed)
    {
        const uint overlapped = 0x00CF0000;
        const int show = 5;
        (_front, _closed) = (front, closed);
        Register();
        s_one = this;
        var room = BubbleWindow.WorkAreaOf(monitor);
        var (width, height) = (Math.Min(room.Width, (int)(Width * monitor.Scale)), Math.Min(room.Height, (int)(Height * monitor.Scale)));
        _window = Native.CreateWindowExW(
            0, OffLimits.SettingsWindow, title, overlapped, room.X + (room.Width - width) / 2, room.Y + (room.Height - height) / 2, width, height, 0, 0, AppNative.GetModuleHandleW(0), 0);
        if (_window == 0)
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        Dark(true);
        _view = new WebView(_window, Inside(), Ground, profile, page, heard, why => DesktopApp.Log("Settings: " + why));
        Native.ShowWindow(_window, show);
        Front();
    }

    /// <summary>Brings it before the person, also when it was minimised.</summary>
    public void Front()
    {
        const int restore = 9;
        if (Native.IsIconic(_window) != 0)
            Native.ShowWindow(_window, restore);
        WindowsDesktop.ToFront(_window);
    }

    public void Tell(string json) => _view.Tell(json);

    public nint Handle => _window;

    /// <summary>Its title bar is dark or light, as the page is.</summary>
    public void Dark(bool dark)
    {
        const uint immersiveDark = 20;
        var on = dark ? 1 : 0;
        AppNative.DwmSetWindowAttribute(_window, immersiveDark, &on, sizeof(int));
    }

    private (int Width, int Height) Inside()
    {
        AppNative.GetClientRect(_window, out var inside);
        return (inside.Right, inside.Bottom);
    }

    private static void Register()
    {
        const int black = 4, arrow = 32512;
        if (s_registered)
            return;
        var instance = AppNative.GetModuleHandleW(0);
        var icon = AppNative.LoadIconW(instance, 32512);
        fixed (char* name = OffLimits.SettingsWindow)
        {
            var type = new AppNative.WindowClass
            {
                Bytes = (uint)sizeof(AppNative.WindowClass), Procedure = &Procedure, Instance = instance, Name = name, Icon = icon, SmallIcon = icon,
                Cursor = AppNative.LoadCursorW(0, arrow), Background = AppNative.GetStockObject(black),
            };
            s_registered = AppNative.RegisterClassExW(type) != 0;
        }
    }

    [UnmanagedCallersOnly]
    private static nint Procedure(nint window, uint message, nuint w, nint l)
    {
        const uint moved = 0x3, sized = 0x5, focused = 0x7, close = 0x10, scaled = 0x2E0;
        const uint noOrder = 0x4, noActivate = 0x10;
        try
        {
            // The first messages come while the window is still being made.
            if (s_one is { _view: { } view } one && one._window == window)
            {
                switch (message)
                {
                    case sized:
                        view.Fill(one.Inside());
                        return 0;
                    case moved:
                        view.Moved();
                        return 0;
                    case focused:
                        view.Focus();
                        one._front();
                        return 0;
                    case scaled:
                        var to = *(Native.Rect*)l;
                        Native.SetWindowPos(window, 0, to.Left, to.Top, to.Right - to.Left, to.Bottom - to.Top, noOrder | noActivate);
                        return 0;
                    case close:
                        one._closed();
                        return 0;
                }
            }
        }
        catch (Exception ex)
        {
            DesktopApp.Log("The settings window failed: " + ex);
        }

        return AppNative.DefWindowProcW(window, message, w, l);
    }

    public void Dispose()
    {
        _view.Dispose();
        s_one = null;
        Native.DestroyWindow(_window);
        _window = 0;
    }
}
