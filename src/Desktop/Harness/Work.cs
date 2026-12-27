using TheKrystalShip.Desktop.Bubble;
using TheKrystalShip.Desktop.Screen;

namespace TheKrystalShip.Desktop.Harness;

/// <summary>
/// Whether the agent has a task, which the bubble shows: from a turn's first call until the harness says that the turn ended, or the
/// person stops it.
/// </summary>
public sealed class Work(IHarnessLink harness, IBubble bubble, TimeProvider clock)
{
    private readonly Lock _gate = new();
    private string? _turn;
    private string? _ended;

    /// <summary>A call of <paramref name="turnId"/> works on <paramref name="monitor"/>.</summary>
    public void On(string turnId, MonitorInfo monitor)
    {
        lock (_gate)
        {
            // A call that was cut off with its turn may only get here after the turn's end was told.
            if (turnId == _ended)
                return;
            _turn = turnId;
            bubble.Show(monitor);
        }
    }

    /// <summary>The harness says that a turn has ended, however it did.</summary>
    public void Ended(string turnId)
    {
        lock (_gate)
        {
            _ended = turnId;
            if (_turn == turnId)
                Leave();
        }
    }

    /// <summary>The person stopped the agent: the bubble goes, and the harness is told until it hears.</summary>
    public void Stopped()
    {
        lock (_gate)
        {
            Leave();
        }

        _ = Task.Run(HaltAsync);
    }

    private async Task HaltAsync()
    {
        // The harness may be starting again. What it still runs meanwhile finds the stop closed.
        for (var attempt = 0; attempt < 10; attempt++)
        {
            using var patience = new CancellationTokenSource(TimeSpan.FromSeconds(5), clock);
            try
            {
                if (await harness.HaltAsync(patience.Token).ConfigureAwait(false))
                    return;
            }
            catch (OperationCanceledException)
            {
            }

            await Task.Delay(TimeSpan.FromSeconds(1), clock).ConfigureAwait(false);
        }

        await Console.Error.WriteLineAsync("The harness could not be told of the emergency stop; what it runs is refused all the same.").ConfigureAwait(false);
    }

    private void Leave()
    {
        _turn = null;
        bubble.Hide();
    }
}
