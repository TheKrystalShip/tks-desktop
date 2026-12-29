using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using System.Runtime.Versioning;

using TheKrystalShip.Desktop.App;

namespace TheKrystalShip.Desktop.Windows.App;

/// <summary>
/// An Edge WebView2 for a page that hears and speaks, and is see-through where it draws nothing: Chromium's microphone, echo cancellation and
/// playback, as a site has them. Made and used on one thread, which has a message loop.
/// </summary>
/// <remarks>Its interfaces are called by their place in the table, which WebView2's header fixes for good (<c>WebView2.h</c>).</remarks>
[SupportedOSPlatform("windows10.0.19041")]
internal sealed unsafe class WebView : IPageView
{
    // The page plays with no press and goes on whatever stands over it; both are what an app may do and a site may not.
    private const string Switches =
        "--autoplay-policy=no-user-gesture-required --disable-background-timer-throttling --disable-backgrounding-occluded-windows --disable-renderer-backgrounding";
    private const string SwitchesVariable = "WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS";

    private static readonly StrategyBasedComWrappers Wrappers = new();

    private readonly nint _parent;
    private (int Width, int Height) _size;
    private readonly uint _background;
    private readonly Uri _page;
    private readonly Action<string> _heard;
    private readonly Action<string> _failed;
    private readonly List<object> _handlers = [];
    private nint _controller;
    private nint _view;
    private bool _gone;

    /// <param name="parent">The window it fills.</param>
    /// <param name="size">That window's size.</param>
    /// <param name="background">What shows where the page draws nothing: opacity, red, green and blue, from the lowest byte. 0 is see-through.</param>
    /// <param name="userData">The folder of its browser profile.</param>
    /// <param name="page">The page it opens; its origin alone may use the microphone.</param>
    /// <param name="heard">Told each message of the page, as JSON.</param>
    /// <param name="failed">Told why, when it cannot be made or its browser has gone.</param>
    public WebView(nint parent, (int Width, int Height) size, uint background, string userData, Uri page, Action<string> heard, Action<string> failed)
    {
        (_parent, _size, _background, _page, _heard, _failed) = (parent, size, background, page, heard, failed);
        if (Environment.GetEnvironmentVariable(SwitchesVariable) is not { } given || !given.Contains(Switches, StringComparison.Ordinal))
            Environment.SetEnvironmentVariable(SwitchesVariable, (Switches + " " + Environment.GetEnvironmentVariable(SwitchesVariable)).Trim());
        Try(AppNative.CreateCoreWebView2EnvironmentWithOptions(null, userData, 0, Handler<IEnvironmentCreated>(new EnvironmentCreated(OnEnvironment))), "WebView2 is not on this computer");
    }

    private void OnEnvironment(int result, nint environment)
    {
        if (_gone || !Try(result, "The web view did not start"))
            return;
        Try(((delegate* unmanaged<nint, nint, nint, int>)Slot(environment, 3))(environment, _parent, Handler<IControllerCreated>(new ControllerCreated(OnController))), "The web view did not open");
    }

    private void OnController(int result, nint controller)
    {
        if (_gone || !Try(result, "The web view did not open"))
            return;
        Marshal.AddRef(controller);
        _controller = controller;
        ((delegate* unmanaged<nint, int, int>)Slot(controller, 4))(controller, 1);
        Fill(_size);
        Ground();
        nint view;
        if (!Try(((delegate* unmanaged<nint, nint*, int>)Slot(controller, 25))(controller, &view), "The web view is empty"))
            return;
        _view = view;

        Listen(23, Handler<IPermissionRequested>(new PermissionRequested(OnPermission)));
        Listen(25, Handler<IProcessFailed>(new ProcessFailed(() => _failed("The web view's browser ended"))));
        Listen(34, Handler<IMessageReceived>(new MessageReceived(OnMessage)));
        fixed (char* address = _page.AbsoluteUri)
            Try(((delegate* unmanaged<nint, char*, int>)Slot(view, 5))(view, address), "The voice page did not open");
    }

    /// <summary>Its window has another size.</summary>
    public void Fill((int Width, int Height) size)
    {
        _size = size;
        if (_controller != 0)
            ((delegate* unmanaged<nint, Native.Rect, int>)Slot(_controller, 6))(_controller, new Native.Rect { Right = size.Width, Bottom = size.Height });
    }

    /// <summary>Its window has the keyboard, which is the page's.</summary>
    public void Focus()
    {
        if (_controller != 0)
            ((delegate* unmanaged<nint, int, int>)Slot(_controller, 12))(_controller, 0);
    }

    /// <summary>Its window was moved: what the page opens over itself, such as a list of choices, has to know.</summary>
    public void Moved()
    {
        if (_controller != 0)
            ((delegate* unmanaged<nint, int>)Slot(_controller, 23))(_controller);
    }

    private void Ground()
    {
        var second = new Guid("c979903e-d4ca-4228-92eb-47ee3fa96eab");
        if (!Try(Marshal.QueryInterface(_controller, in second, out var controller), "The web view's ground cannot be set"))
            return;
        ((delegate* unmanaged<nint, uint, int>)Slot(controller, 27))(controller, _background);
        Marshal.Release(controller);
    }

    private void Listen(int slot, nint handler)
    {
        long token;
        ((delegate* unmanaged<nint, nint, long*, int>)Slot(_view, slot))(_view, handler, &token);
    }

    // The microphone is this page's, and nothing else is anybody's.
    private void OnPermission(nint asked)
    {
        const int microphone = 1, allow = 1, deny = 2;
        int kind;
        nint text;
        ((delegate* unmanaged<nint, int*, int>)Slot(asked, 4))(asked, &kind);
        ((delegate* unmanaged<nint, nint*, int>)Slot(asked, 3))(asked, &text);
        var ours = Uri.TryCreate(Taken(text), UriKind.Absolute, out var from) && from.GetLeftPart(UriPartial.Authority) == _page.GetLeftPart(UriPartial.Authority);
        ((delegate* unmanaged<nint, int, int>)Slot(asked, 7))(asked, kind == microphone && ours ? allow : deny);
    }

    private void OnMessage(nint message)
    {
        nint text;
        if (((delegate* unmanaged<nint, nint*, int>)Slot(message, 4))(message, &text) >= 0)
            _heard(Taken(text));
    }

    private static string Taken(nint text)
    {
        var taken = Marshal.PtrToStringUni(text) ?? "";
        Marshal.FreeCoTaskMem(text);
        return taken;
    }

    /// <summary>Tells the page something, as JSON. A page not there yet is told nothing.</summary>
    public void Tell(string json)
    {
        if (_view == 0)
            return;
        fixed (char* text = json)
            ((delegate* unmanaged<nint, char*, int>)Slot(_view, 32))(_view, text);
    }

    private bool Try(int result, string otherwise)
    {
        if (result >= 0)
            return true;
        _failed($"{otherwise} (0x{result:X8})");
        return false;
    }

    private static nint Slot(nint instance, int slot) => (*(nint**)instance)[slot];

    // The handler's own interface, held for as long as the view is.
    private nint Handler<T>(object handler)
    {
        _handlers.Add(handler);
        var unknown = Wrappers.GetOrCreateComInterfaceForObject(handler, CreateComInterfaceFlags.None);
        var type = typeof(T).GUID;
        Marshal.ThrowExceptionForHR(Marshal.QueryInterface(unknown, in type, out var pointer));
        Marshal.Release(unknown);
        return pointer;
    }

    public void Dispose()
    {
        _gone = true;
        if (_view != 0)
            Marshal.Release(_view);
        if (_controller != 0)
        {
            ((delegate* unmanaged<nint, int>)Slot(_controller, 24))(_controller);
            Marshal.Release(_controller);
        }

        (_view, _controller) = (0, 0);
    }
}

[GeneratedComInterface]
[Guid("4e8a3389-c9d8-4bd2-b6b5-124fee6cc14d")]
internal partial interface IEnvironmentCreated
{
    [PreserveSig] int Invoke(int result, nint environment);
}

[GeneratedComInterface]
[Guid("6c4819f3-c9b7-4260-8127-c9f5bde7f68c")]
internal partial interface IControllerCreated
{
    [PreserveSig] int Invoke(int result, nint controller);
}

[GeneratedComInterface]
[Guid("15e1c6a3-c72a-4df3-91d7-d097fbec6bfd")]
internal partial interface IPermissionRequested
{
    [PreserveSig] int Invoke(nint view, nint asked);
}

[GeneratedComInterface]
[Guid("57213f19-00e6-49fa-8e07-898ea01ecbd2")]
internal partial interface IMessageReceived
{
    [PreserveSig] int Invoke(nint view, nint message);
}

[GeneratedComInterface]
[Guid("79e0aea4-990b-42d9-aa1d-0fcc2e5bc7f1")]
internal partial interface IProcessFailed
{
    [PreserveSig] int Invoke(nint view, nint failure);
}

[GeneratedComClass]
[SupportedOSPlatform("windows10.0.19041")]
internal sealed partial class EnvironmentCreated(Action<int, nint> then) : IEnvironmentCreated
{
    public int Invoke(int result, nint environment) => Called.By(() => then(result, environment));
}

[GeneratedComClass]
[SupportedOSPlatform("windows10.0.19041")]
internal sealed partial class ControllerCreated(Action<int, nint> then) : IControllerCreated
{
    public int Invoke(int result, nint controller) => Called.By(() => then(result, controller));
}

[GeneratedComClass]
[SupportedOSPlatform("windows10.0.19041")]
internal sealed partial class PermissionRequested(Action<nint> then) : IPermissionRequested
{
    public int Invoke(nint view, nint asked) => Called.By(() => then(asked));
}

[GeneratedComClass]
[SupportedOSPlatform("windows10.0.19041")]
internal sealed partial class MessageReceived(Action<nint> then) : IMessageReceived
{
    public int Invoke(nint view, nint message) => Called.By(() => then(message));
}

[GeneratedComClass]
[SupportedOSPlatform("windows10.0.19041")]
internal sealed partial class ProcessFailed(Action then) : IProcessFailed
{
    public int Invoke(nint view, nint failure) => Called.By(then);
}

/// <summary>What WebView2 calls: nothing thrown may pass into it.</summary>
[SupportedOSPlatform("windows10.0.19041")]
internal static class Called
{
    public static int By(Action then)
    {
        try
        {
            then();
            return 0;
        }
        catch (Exception ex)
        {
            DesktopApp.Log("The web view's call failed: " + ex.Message);
            return ex.HResult;
        }
    }
}
