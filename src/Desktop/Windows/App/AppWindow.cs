using System.Collections.Concurrent;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

using TheKrystalShip.Desktop.App;

namespace TheKrystalShip.Desktop.Windows.App;

/// <summary>
/// The app's hidden window: its message loop, the icon beside the clock, and the menu that the icon and the bubble open. Beside it
/// stands the app's button on the taskbar, which opens the same menu.
/// </summary>
/// <remarks>
/// Task Manager takes for an app what has a button on the taskbar, and shows the programs it started within its row; without one they
/// are strewn over the background processes. The button is that of a window that is minimised from its first moment and refuses to be opened.
/// </remarks>
[SupportedOSPlatform("windows10.0.19041")]
internal sealed unsafe class AppWindow : IAppWindow
{
    /// <summary>The kind of the app's own windows, by which the agent, a process of its own, tells them from the person's.</summary>
    public const string Kind = "TksDesktopApp";

    private const uint Close = 0x0010, Opening = 0x0013, EndSession = 0x0016, Asked = 0x8001, Tray = 0x8002;

    private static AppWindow? s_one;
    // Told to every window when the taskbar starts again, which then has none of its icons.
    private static uint s_taskbarStarted;

    private readonly ConcurrentQueue<Action> _asked = new();
    private readonly string _title;
    private readonly nint _icon;
    private readonly nint _button;

    public nint Handle { get; }

    public Action? Menu { get; set; }

    public AppWindow(string title)
    {
        const uint toolWindow = 0x80, popup = 0x80000000;
        const uint onTaskbar = 0x40000, titled = 0x00C80000, minimisable = 0x20000, minimised = 0x20000000;
        const int showMinimisedBehind = 7;
        _title = title;
        s_one = this;
        var instance = AppNative.GetModuleHandleW(0);
        // The program's own icon, the first of its resources.
        _icon = AppNative.LoadIconW(instance, 32512);
        fixed (char* name = Kind)
        {
            var type = new AppNative.WindowClass
            {
                Bytes = (uint)sizeof(AppNative.WindowClass), Procedure = &Procedure, Instance = instance, Name = name, Icon = _icon, SmallIcon = _icon,
            };
            AppNative.RegisterClassExW(type);
        }

        Handle = Native.CreateWindowExW(toolWindow, Kind, title, popup, 0, 0, 400, 300, 0, 0, instance, 0);
        if (Handle != 0)
            _button = Native.CreateWindowExW(onTaskbar, Kind, title, titled | minimisable | minimised, 0, 0, 400, 300, 0, 0, instance, 0);
        if (_button == 0)
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        Native.ShowWindow(_button, showMinimisedBehind);
        s_taskbarStarted = AppNative.RegisterWindowMessageW("TaskbarCreated");
        ShowIcon(add: true);
    }

    public void Do(Action what)
    {
        _asked.Enqueue(what);
        AppNative.PostMessageW(Handle, Asked, 0, 0);
    }

    public void Run()
    {
        while (Native.GetMessageW(out var message, 0, 0, 0) > 0)
            Native.DispatchMessageW(message);
    }

    public void Quit() => End();

    private static void End() => AppNative.PostQuitMessage(0);

    [UnmanagedCallersOnly]
    private static nint Procedure(nint window, uint message, nuint w, nint l)
    {
        const nint rightUp = 0x205, leftUp = 0x202;
        try
        {
            switch (message)
            {
                case Asked:
                    while (s_one!._asked.TryDequeue(out var what))
                        what();
                    return 0;
                case Tray when l is rightUp or leftUp:
                    s_one!.Menu?.Invoke();
                    return 0;
                case Opening:
                    // The button was pressed. The menu comes once this answer, that the window stays as it is, has been given.
                    if (s_one!.Menu is { } menu)
                        s_one.Do(menu);
                    return 0;
                case Close or EndSession:
                    End();
                    return 0;
            }

            if (message == s_taskbarStarted && message != 0)
                s_one!.ShowIcon(add: true);
        }
        catch (Exception ex)
        {
            DesktopApp.Log("The app's window failed: " + ex);
        }

        return AppNative.DefWindowProcW(window, message, w, l);
    }

    private void ShowIcon(bool add)
    {
        const uint message = 1, icon = 2, tip = 4;
        var data = new AppNative.TrayIcon { Bytes = (uint)sizeof(AppNative.TrayIcon), Window = Handle, Id = 1, Flags = message | icon | tip, Message = Tray, Icon = _icon };
        _title.AsSpan().CopyTo(new Span<char>(data.Tip, 127));
        AppNative.Shell_NotifyIconW(add ? 0u : 2u, data);
    }

    public int Choose(params (string Text, bool Usable)[] items)
    {
        const uint answer = 0x100, rightButton = 0x2, line = 0x800, greyed = 0x1;
        var menu = AppNative.CreatePopupMenu();
        for (var i = 0; i < items.Length; i++)
            AppNative.AppendMenuW(menu, items[i].Text.Length == 0 ? line : items[i].Usable ? 0 : greyed, (nuint)(i + 1), items[i].Text);
        AppNative.GetCursorPos(out var at);
        // A menu whose window is not in front does not close when the person clicks elsewhere.
        OpenWindows.ToFront(Handle);
        var chosen = AppNative.TrackPopupMenu(menu, answer | rightButton, at.X, at.Y, 0, Handle, 0);
        AppNative.DestroyMenu(menu);
        return chosen - 1;
    }

    public void Tell(string problem) => Say(_title, problem);

    /// <summary>The same where there is no window yet.</summary>
    public static void Say(string title, string problem)
    {
        const uint warning = 0x30, inFront = 0x10000;
        AppNative.MessageBoxW(0, problem, title, warning | inFront);
    }

    public void Dispose()
    {
        ShowIcon(add: false);
        Native.DestroyWindow(_button);
        Native.DestroyWindow(Handle);
        s_one = null;
    }
}
