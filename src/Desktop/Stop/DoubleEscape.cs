namespace TheKrystalShip.Desktop.Stop;

/// <summary>Tells two quick presses of Escape from the rest of the keyboard. A key held down is one press, however often it repeats.</summary>
/// <param name="pull">Called at the second press.</param>
public sealed class DoubleEscape(Action pull)
{
    /// <summary>The most time between the two presses.</summary>
    public static readonly TimeSpan Window = TimeSpan.FromMilliseconds(400);

    private bool _down;
    private TimeSpan? _first;

    /// <summary>A key of the person's went down or up at <paramref name="at"/> on a clock that only moves on.</summary>
    public void Key(bool escape, bool down, TimeSpan at)
    {
        if (!escape)
        {
            // Another key between the two makes them two separate presses.
            if (down)
                _first = null;
            return;
        }

        var repeated = down && _down;
        _down = down;
        if (!down || repeated)
            return;

        if (_first is { } first && at - first <= Window)
        {
            _first = null;
            pull();
            return;
        }

        _first = at;
    }
}
