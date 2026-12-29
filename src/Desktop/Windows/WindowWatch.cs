using System.Runtime.InteropServices;
using System.Runtime.Versioning;

using TheKrystalShip.Desktop.Screen;

namespace TheKrystalShip.Desktop.Windows;

/// <summary>Hears from Windows of every window that opens, closes, comes to the front or changes its title, and of menus, on a thread that does nothing else.</summary>
/// <remarks>
/// Nothing is put into any program for it: Windows queues each event for this thread. That a window moved is not asked for: the same event comes for the
/// pointer, a thousand times a second under a fast mouse.
/// </remarks>
[SupportedOSPlatform("windows10.0.19041")]
internal sealed unsafe class WindowWatch : IDisposable
{
    private const uint QuitMessage = 0x0012;
    private const uint Front = 0x3, MenuOpens = 0x6, MenuCloses = 0x7, MinimizeStarts = 0x16, MinimizeEnds = 0x17;
    private const uint Destroyed = 0x8001, Shown = 0x8002, Hidden = 0x8003, Named = 0x800C, Cloaked = 0x8017, Uncloaked = 0x8018;

    // The callback is a plain function of the process, so whom it tells stands beside it.
    private static WindowSignals? s_told;

    private readonly Thread _thread;
    private readonly ManualResetEventSlim _started = new();
    private uint _threadId;

    public WindowWatch(WindowSignals signals)
    {
        s_told = signals;
        _thread = new Thread(Listen) { IsBackground = true, Name = "windows' events" };
        _thread.Start();
        _started.Wait();
    }

    private void Listen()
    {
        const uint notOurs = 0x2;
        _threadId = Native.GetCurrentThreadId();
        // The thread has a queue once it has looked into one: before that a message to end it would be lost.
        Native.PeekMessageW(out _, 0, 0, 0, 0);
        var hooks = new List<nint>();
        foreach (var (from, to) in ((uint, uint)[])[(Front, Front), (MenuOpens, MenuCloses), (MinimizeStarts, MinimizeEnds), (Destroyed, Hidden), (Named, Named), (Cloaked, Uncloaked)])
            hooks.Add(Native.SetWinEventHook(from, to, 0, &Heard, 0, 0, notOurs));
        if (hooks.Contains(0))
            Console.Error.WriteLine("Windows does not tell of every window as it opens and closes, so they are looked for ten times a second.");
        _started.Set();
        while (Native.GetMessageW(out var message, 0, 0, 0) > 0)
            Native.DispatchMessageW(message);
        foreach (var hook in hooks.Where(h => h != 0))
            Native.UnhookWinEvent(hook);
    }

    [UnmanagedCallersOnly]
    private static void Heard(nint hook, uint what, nint window, int thing, int part, uint thread, uint time)
    {
        const uint root = 2;
        // What stands in a window tells of itself by the same events.
        if (what > Destroyed - 1 && (thing != 0 || part != 0 || (what != Destroyed && Native.GetAncestor(window, root) != window)))
            return;
        s_told?.Tell(window, what switch
        {
            Front => WindowMoment.Front,
            MenuOpens => WindowMoment.MenuOpened,
            MenuCloses => WindowMoment.MenuClosed,
            MinimizeStarts or MinimizeEnds => WindowMoment.Minimized,
            Shown or Uncloaked => WindowMoment.Opened,
            Named => WindowMoment.Titled,
            _ => WindowMoment.Closed,
        });
    }

    public void Dispose()
    {
        Native.PostThreadMessageW(_threadId, QuitMessage, 0, 0);
        _thread.Join(TimeSpan.FromSeconds(2));
        _started.Dispose();
    }
}
