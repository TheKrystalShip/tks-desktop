namespace TheKrystalShip.Desktop.Screen;

/// <summary>What the system tells of a window as it happens.</summary>
public enum WindowMoment
{
    /// <summary>It was given the keyboard.</summary>
    Front,

    /// <summary>It is on show now, or is no longer.</summary>
    Opened,

    Closed,

    /// <summary>It went to the taskbar, or came back from it.</summary>
    Minimized,

    Titled,

    /// <summary>A menu opened or closed in it, one that a web page draws itself too, where its browser says so.</summary>
    MenuOpened,

    MenuClosed,
}

/// <summary>
/// Where the system tells of windows and menus, and whoever waits for one is woken. A signal says that something is to be read anew, and never what is
/// there now: that is asked of the system, so a signal that is missed or comes twice makes nothing untrue.
/// </summary>
public sealed class WindowSignals
{
    private TaskCompletionSource _next = New();
    private int _menus;

    private static TaskCompletionSource New() => new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Raised for each, on the thread the system tells it on, which has to have it back at once.</summary>
    public event Action<nint, WindowMoment>? Told;

    /// <summary>Is done with the next signal. Taken before the look that finds nothing yet, so that none falls between.</summary>
    public Task Next => Volatile.Read(ref _next).Task;

    /// <summary>How many times a menu opened or closed.</summary>
    public int Menus => Volatile.Read(ref _menus);

    public void Tell(nint window, WindowMoment moment)
    {
        if (moment is WindowMoment.MenuOpened or WindowMoment.MenuClosed)
            Interlocked.Increment(ref _menus);
        Told?.Invoke(window, moment);
        Interlocked.Exchange(ref _next, New()).TrySetResult();
    }
}
