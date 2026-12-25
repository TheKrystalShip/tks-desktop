using System.Runtime.InteropServices;
using System.Runtime.Versioning;

using TheKrystalShip.Desktop.Bubble;

namespace TheKrystalShip.Desktop.Windows.App;

/// <summary>
/// Hears the person press the bubble. Its window lets every click through, so the agent works what lies under it; the
/// person's own press on the core is taken here before any window has it.
/// </summary>
/// <remarks>Windows waits for this at every move of the mouse, so its thread does nothing else.</remarks>
[SupportedOSPlatform("windows10.0.19041")]
internal sealed unsafe class BubbleMouse : IDisposable
{
    // A hook is given no state of its own, and the app has one bubble.
    private static BubbleMouse? s_one;

    private readonly Func<BubbleSpot?> _spot;
    private readonly Action<bool> _pressed;
    private readonly Thread _thread;
    private readonly ManualResetEventSlim _started = new();
    private uint _threadId;
    private uint _taken;

    /// <param name="spot">Where the bubble is now.</param>
    /// <param name="pressed">Told of a press, and whether it was the right button's.</param>
    public BubbleMouse(Func<BubbleSpot?> spot, Action<bool> pressed)
    {
        (_spot, _pressed) = (spot, pressed);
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
        const uint leftDown = 0x201, leftUp = 0x202, rightDown = 0x204, rightUp = 0x205;
        if (message is not (leftDown or leftUp or rightDown or rightUp) || mouse.Extra == Native.Marker)
            return false;
        if (message is leftDown or rightDown)
        {
            if (_spot()?.Holds(mouse.At.X, mouse.At.Y) != true)
                return false;
            _taken = message + 1;
            return true;
        }

        // The release of a press taken here belongs to it, wherever the pointer went.
        if (_taken != message)
            return false;
        _taken = 0;
        _pressed(message == rightUp);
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
