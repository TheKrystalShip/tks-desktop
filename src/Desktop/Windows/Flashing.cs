using System.Runtime.InteropServices;
using System.Runtime.Versioning;

using TheKrystalShip.Desktop.Waiting;
using TheKrystalShip.Desktop.Windows.App;

namespace TheKrystalShip.Desktop.Windows;

/// <summary>The windows that flash on the taskbar, as Windows tells its shell of them (<c>RegisterShellHookWindow</c>). It says so for each flash, and there is no asking which one does.</summary>
[SupportedOSPlatform("windows10.0.19041")]
internal sealed unsafe partial class Flashing : IAttention
{
    private const uint Quit = 0x12;
    private const int Activated = 4, Destroyed = 2, Forced = 0x8004, Flash = 0x8006;

    private readonly Lock _gate = new();
    private readonly Dictionary<nint, DateTimeOffset> _wanting = [];
    private Thread? _thread;
    private uint _threadId;

    // The one that listens: Windows calls a plain function, and this program needs no second.
    private static Flashing? s_listens;
    private static uint s_message;

    public event Action? Stirred;

    public IReadOnlyDictionary<nint, DateTimeOffset> Now()
    {
        lock (_gate)
        {
            if (_thread is null)
            {
                s_listens = this;
                _thread = new Thread(Listen) { IsBackground = true, Name = "windows that flash" };
                _thread.Start();
            }

            return new Dictionary<nint, DateTimeOffset>(_wanting);
        }
    }

    private void Listen()
    {
        const string name = "tks-desktop shell";
        _threadId = Native.GetCurrentThreadId();
        Native.PeekMessageW(out _, 0, 0, 0, 0);
        s_message = RegisterWindowMessageW("SHELLHOOK");
        fixed (char* called = name)
        {
            var type = new AppNative.WindowClass { Bytes = (uint)sizeof(AppNative.WindowClass), Procedure = &Handle, Instance = AppNative.GetModuleHandleW(0), Name = called };
            AppNative.RegisterClassExW(type);
        }

        // One that is for messages alone is told nothing of the shell.
        var window = Native.CreateWindowExW(0, name, null, 0, 0, 0, 0, 0, 0, 0, AppNative.GetModuleHandleW(0), 0);
        if (window == 0 || RegisterShellHookWindow(window) == 0)
            Console.Error.WriteLine("Windows does not tell which windows ask for attention.");
        while (Native.GetMessageW(out var message, 0, 0, 0) > 0)
            Native.DispatchMessageW(message);
        if (window != 0)
            Native.DestroyWindow(window);
    }

    [UnmanagedCallersOnly]
    private static nint Handle(nint window, uint message, nuint w, nint l)
    {
        if (message == s_message && s_message != 0)
            s_listens?.Told((int)w, l);
        return AppNative.DefWindowProcW(window, message, w, l);
    }

    private void Told(int what, nint window)
    {
        lock (_gate)
        {
            if (what is Activated or Forced or Destroyed)
            {
                _wanting.Remove(window);
                return;
            }

            // The first flash is when it began.
            if (what != Flash || !_wanting.TryAdd(window, DateTimeOffset.UtcNow))
                return;
        }

        Stirred?.Invoke();
    }

    public void Dispose()
    {
        if (_thread is not null)
            Native.PostThreadMessageW(_threadId, Quit, 0, 0);
    }

    [LibraryImport("user32")] private static partial int RegisterShellHookWindow(nint window);
    [LibraryImport("user32", StringMarshalling = StringMarshalling.Utf16)] private static partial uint RegisterWindowMessageW(string name);
}
