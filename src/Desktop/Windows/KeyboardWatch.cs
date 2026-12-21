using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

using TheKrystalShip.Desktop.Stop;

namespace TheKrystalShip.Desktop.Windows;

/// <summary>
/// Listens for the person's double Escape, whatever window has the focus, on a thread that does nothing else. Every keyboard
/// counts, a remapped or an on-screen one too: only the keys this program sends itself, which it marks, do not.
/// </summary>
/// <remarks>
/// It reads raw input, which Windows delivers beside the focused window's own keys: nothing is held up or taken from any
/// program, and Windows does not drop a slow listener as it drops a hook. Of every other key it notes that one was pressed,
/// and never which.
/// </remarks>
[SupportedOSPlatform("windows10.0.19041")]
public sealed unsafe class KeyboardWatch : IDisposable
{
    private const uint InputMessage = 0x00FF;
    private const uint QuitMessage = 0x0012;

    private readonly EmergencyStop _stop;
    private readonly Thread _thread;
    private readonly ManualResetEventSlim _started = new();
    private uint _threadId;

    /// <summary>Starts listening. The stop is heard once this returns, or says itself that it is not.</summary>
    public KeyboardWatch(EmergencyStop stop)
    {
        _stop = stop;
        _thread = new Thread(Listen) { IsBackground = true, Priority = ThreadPriority.Highest, Name = "emergency stop" };
        _thread.Start();
        _started.Wait();
    }

    private void Listen()
    {
        const nint messageOnly = -3;
        const uint evenBehind = 0x100;
        nint window = 0;
        try
        {
            _threadId = Native.GetCurrentThreadId();
            window = Native.CreateWindowExW(0, "STATIC", null, 0, 0, 0, 0, 0, messageOnly, 0, 0, 0);
            var keyboards = new Native.RawDevice { Page = 1, Usage = 6, Flags = evenBehind, Window = window };
            if (window == 0 || Native.RegisterRawInputDevices(&keyboards, 1, (uint)sizeof(Native.RawDevice)) == 0)
                throw new Win32Exception(Marshal.GetLastPInvokeError());

            var escape = new DoubleEscape(_stop.Pull);
            _stop.Heard = true;
            _started.Set();
            while (Native.GetMessageW(out var message, 0, 0, 0) > 0)
            {
                if (message.Id == InputMessage)
                    Read(message, escape);
                Native.DispatchMessageW(message);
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
            if (window != 0)
                Native.DestroyWindow(window);
        }
    }

    private static void Read(in Native.Message message, DoubleEscape escape)
    {
        const uint input = 0x10000003;
        const ushort up = 1;
        const ushort escapeKey = 0x1B;
        // A mouse's or a pen's record is not asked for, so the largest that comes is a keyboard's.
        Native.RawKeyboard key;
        var size = (uint)sizeof(Native.RawKeyboard);
        if (Native.GetRawInputData(message.L, input, &key, ref size, (uint)sizeof(Native.RawHeader)) == uint.MaxValue || key.Header.Type != 1)
            return;
        if (key.Extra != Native.Marker)
            escape.Key(key.Key == escapeKey, (key.Flags & up) == 0, TimeSpan.FromMilliseconds(message.Time));
    }

    public void Dispose()
    {
        Native.PostThreadMessageW(_threadId, QuitMessage, 0, 0);
        _thread.Join(TimeSpan.FromSeconds(2));
        _started.Dispose();
    }
}
