namespace TheKrystalShip.Desktop.Screen;

/// <summary>
/// What is open on the computer, followed as it changes: each word of the system's that a window came or went has it read anew. Whoever asks is always
/// given what the system says at that moment. What is kept is only what nobody could ask for afterwards: a window that came and went in between.
/// </summary>
public sealed class LiveComputer : IDisposable
{
    private readonly Platform _desktop;
    private readonly WindowSignals? _signals;
    private readonly Lock _gate = new();
    private readonly SemaphoreSlim _changed = new(0, 1);
    private readonly CancellationTokenSource _ended = new();

    // The windows that came since the last time somebody asked, and of those the ones that are gone.
    private readonly Dictionary<nint, WindowInfo> _open = [];
    private readonly HashSet<nint> _came = [];
    private readonly List<WindowInfo> _passed = [];

    public LiveComputer(Platform desktop)
    {
        (_desktop, _signals) = (desktop, desktop.Windows.Signals);
        if (_signals is null)
            return;
        _signals.Told += Heard;
        Read();
        _ = Task.Run(FollowAsync);
    }

    /// <summary>What is open now.</summary>
    public ComputerState Now() => ComputerState.Of(_desktop);

    /// <summary>The windows that opened and are closed again since this was last asked, unless their program has another one open: a program that starts shows one for a moment.</summary>
    public IReadOnlyList<WindowInfo> Passed()
    {
        if (_signals is null)
            return [];
        Read();
        lock (_gate)
        {
            WindowInfo[] passed = [.. _passed.Where(p => _open.Values.All(w => w.Program != p.Program))];
            _passed.Clear();
            _came.Clear();
            return passed;
        }
    }

    /// <summary>Whether a window has been seen since it opened.</summary>
    internal bool Follows(nint window)
    {
        lock (_gate)
            return _open.ContainsKey(window);
    }

    private void Heard(nint window, WindowMoment moment)
    {
        if (moment is WindowMoment.Opened or WindowMoment.Closed or WindowMoment.Front or WindowMoment.Titled && _changed.CurrentCount == 0)
        {
            try
            {
                _changed.Release();
            }
            catch (SemaphoreFullException)
            {
                // Another thread has said so.
            }
        }
    }

    private async Task FollowAsync()
    {
        try
        {
            while (true)
            {
                await _changed.WaitAsync(_ended.Token).ConfigureAwait(false);
                Read();
            }
        }
        catch (OperationCanceledException)
        {
            // The program ends.
        }
    }

    private void Read()
    {
        lock (_gate)
        {
            var now = _desktop.Windows.All().ToDictionary(w => w.Id);
            foreach (var gone in _open.Values.Where(w => !now.ContainsKey(w.Id)).ToList())
            {
                _open.Remove(gone.Id);
                if (_came.Remove(gone.Id))
                    _passed.Add(gone);
            }

            foreach (var window in now.Values)
            {
                if (_open.TryAdd(window.Id, window))
                    _came.Add(window.Id);
                else
                    _open[window.Id] = window;
            }
        }
    }

    public void Dispose()
    {
        if (_signals is not null)
            _signals.Told -= Heard;
        _ended.Cancel();
    }
}
