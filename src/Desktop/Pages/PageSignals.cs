namespace TheKrystalShip.Desktop.Pages;

/// <summary>What a page goes through that the agent acts on.</summary>
public enum PageMoment
{
    /// <summary>It is on its way: what shows now is not all of it.</summary>
    Loading,

    /// <summary>It is there. What its scripts add later is told by the other moments.</summary>
    Loaded,

    /// <summary>Something opened over it that asks for an answer, such as a cookie notice.</summary>
    DialogOpened,

    DialogClosed,
}

/// <summary>Who says it, the one that knows it best last.</summary>
public enum PageSource
{
    /// <summary>What the browser's window says stands in it, as often as the agent asks.</summary>
    Names,

    /// <summary>The browser itself, from within, as it happens.</summary>
    Browser,
}

/// <summary>A moment of the page in a window.</summary>
/// <param name="Window">The system's handle of the browser's window. A source that knows a page by its tab finds the window first.</param>
/// <param name="Dialog">What the dialog is called, empty when it has no name.</param>
public sealed record PageSignal(nint Window, PageMoment Moment, PageSource Source, string Dialog = "");

/// <summary>
/// Where the moments of web pages are told and heard. Whoever knows of one tells it, from any thread, and whoever acts on them listens,
/// so that a new source is wired up here and nowhere else. What holds now can be asked for, too.
/// </summary>
public sealed class PageSignals
{
    private readonly Lock _gate = new();
    private readonly Dictionary<nint, State> _windows = [];

    private sealed class State
    {
        public PageSource Source;
        public bool? Loading;
        public readonly HashSet<string> Dialogs = [];
    }

    /// <summary>Raised for each signal that says something new, on the thread that told it.</summary>
    public event Action<PageSignal>? Told;

    public void Tell(PageSignal signal)
    {
        lock (_gate)
        {
            if (!_windows.TryGetValue(signal.Window, out var state))
                _windows[signal.Window] = state = new State();
            // Two that tell of one window would contradict each other: the better one is believed from its first word on.
            if (signal.Source < state.Source)
                return;
            state.Source = signal.Source;
            var isNew = signal.Moment switch
            {
                PageMoment.DialogOpened => state.Dialogs.Add(signal.Dialog),
                PageMoment.DialogClosed => state.Dialogs.Remove(signal.Dialog),
                _ => state.Loading != (signal.Moment == PageMoment.Loading),
            };
            if (!isNew)
                return;
            if (signal.Moment is PageMoment.Loading or PageMoment.Loaded)
                state.Loading = signal.Moment == PageMoment.Loading;
        }

        Told?.Invoke(signal);
    }

    /// <summary>Tells what a window's names say of its page, as the moments that lie between this reading and the last.</summary>
    /// <param name="loading">Null when the window names no page.</param>
    public void Read(nint window, bool? loading, IReadOnlyCollection<string> dialogs)
    {
        string[] closed;
        lock (_gate)
        {
            if (_windows.TryGetValue(window, out var state) ? state.Source > PageSource.Names : loading is null && dialogs.Count == 0)
                return;
            closed = [.. (state?.Dialogs ?? []).Except(dialogs)];
        }

        Tell(new(window, loading == true ? PageMoment.Loading : PageMoment.Loaded, PageSource.Names));
        foreach (var dialog in closed)
            Tell(new(window, PageMoment.DialogClosed, PageSource.Names, dialog));
        foreach (var dialog in dialogs)
            Tell(new(window, PageMoment.DialogOpened, PageSource.Names, dialog));
    }

    /// <summary>The dialogs open over the page in a window, by name.</summary>
    public IReadOnlyList<string> Dialogs(nint window)
    {
        lock (_gate)
            return _windows.TryGetValue(window, out var state) ? [.. state.Dialogs] : [];
    }

    public bool IsLoading(nint window)
    {
        lock (_gate)
            return _windows.TryGetValue(window, out var state) && state.Loading == true;
    }
}
