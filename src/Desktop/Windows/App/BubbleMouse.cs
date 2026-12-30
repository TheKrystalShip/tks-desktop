using System.Runtime.InteropServices;
using System.Runtime.Versioning;

using TheKrystalShip.Desktop.App;

namespace TheKrystalShip.Desktop.Windows.App;

/// <summary>
/// Hears the person's mouse at the bubble and the words beside it. Their windows let every click through, so the agent works what lies under them;
/// the person's own press on the core or on the card is taken here before any window has it.
/// </summary>
/// <remarks>Windows waits for this at every move of the mouse, so its thread does nothing else.</remarks>
[SupportedOSPlatform("windows10.0.19041")]
internal sealed unsafe class BubbleMouse : IDisposable
{
    // A hook is given no state of its own, and the app has one bubble.
    private static BubbleMouse? s_one;

    private readonly Func<PointerPlaces> _places;
    private readonly Action<PointerOver, int> _pointed;
    private readonly Action<PointerOver, bool, int, int> _pressed;
    private readonly Thread _thread;
    private readonly ManualResetEventSlim _started = new();
    private uint _threadId;
    private uint _taken;
    private PointerOver _pressedOn;
    private (PointerOver, int) _over = (PointerOver.Nothing, -1);

    /// <param name="places">Where the bubble and the words are now.</param>
    /// <param name="pointed">Told what the mouse is on, and on which cross of the card, each time it is on something else.</param>
    /// <param name="pressed">Told of a press on the bubble or the card, whether it was the right button's, and where.</param>
    public BubbleMouse(Func<PointerPlaces> places, Action<PointerOver, int> pointed, Action<PointerOver, bool, int, int> pressed)
    {
        (_places, _pointed, _pressed) = (places, pointed, pressed);
        s_one = this;
        _thread = new Thread(Listen) { IsBackground = true, Priority = ThreadPriority.Highest, Name = "bubble mouse" };
        _thread.Start();
        _started.Wait();
    }

    private void Listen()
    {
        const int lowLevelMouse = 14;
        _threadId = Native.GetCurrentThreadId();
        // Without this the hook is told places in scaled pixels.
        Native.SetThreadDpiAwarenessContext(-4);
        var hook = AppNative.SetWindowsHookExW(lowLevelMouse, &Hook, AppNative.GetModuleHandleW(0), 0);
        if (hook == 0)
            DesktopApp.Log($"The bubble cannot be clicked: error {Marshal.GetLastPInvokeError()}");
        // The thread has a queue from its first look at it, which the end is posted to.
        Native.PeekMessageW(out _, 0, 0, 0, 0);
        _started.Set();
        while (Native.GetMessageW(out var message, 0, 0, 0) > 0)
            Native.DispatchMessageW(message);
        AppNative.UnhookWindowsHookEx(hook);
    }

    [UnmanagedCallersOnly]
    private static nint Hook(int code, nuint message, nint data) =>
        code == 0 && s_one is { } one && one.Takes((uint)message, *(AppNative.MouseHook*)data) ? 1 : AppNative.CallNextHookEx(0, code, message, data);

    private bool Takes(uint message, in AppNative.MouseHook mouse)
    {
        const uint moved = 0x200, leftDown = 0x201, leftUp = 0x202, rightDown = 0x204, rightUp = 0x205;
        // The agent's own moves are nobody pointing.
        if (mouse.Extra == Native.Marker)
            return false;
        if (message == moved)
        {
            var places = _places();
            var (on, cross) = (places.At(mouse.At.X, mouse.At.Y), places.CrossAt(mouse.At.X, mouse.At.Y));
            if ((on, cross) != _over)
            {
                _over = (on, cross);
                _pointed(on, cross);
            }

            return false;
        }

        if (message is not (leftDown or leftUp or rightDown or rightUp))
            return false;
        if (message is leftDown or rightDown)
        {
            var pressed = _places().At(mouse.At.X, mouse.At.Y);
            if (pressed is PointerOver.Nothing or PointerOver.Side)
                return false;
            (_taken, _pressedOn) = (message + 1, pressed);
            return true;
        }

        // The release of a press taken here belongs to it, wherever the pointer went.
        if (_taken != message)
            return false;
        _taken = 0;
        _pressed(_pressedOn, message == rightUp, mouse.At.X, mouse.At.Y);
        return true;
    }

    public void Dispose()
    {
        Native.PostThreadMessageW(_threadId, 0x0012, 0, 0);
        _thread.Join(TimeSpan.FromSeconds(2));
        s_one = null;
        _started.Dispose();
    }
}
