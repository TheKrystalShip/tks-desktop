using TheKrystalShip.Desktop.Bubble;
using TheKrystalShip.Desktop.Screen;

namespace TheKrystalShip.Desktop.Harness;

/// <summary>
/// Whether the agent has a task, which the bubble shows: from a turn's first call until the turn ends or the person stops
/// it. A harness that cannot say when a turn ends leaves it to a while with no call.
/// </summary>
public sealed class Work(IHarnessLink harness, IBubble bubble, TimeProvider clock) : IDisposable
{
    /// <summary>How long after its last call a turn is taken to be over when the harness cannot say.</summary>
    public static readonly TimeSpan Quiet = TimeSpan.FromSeconds(30);

    private readonly Lock _gate = new();
    private string? _turn;
    private CancellationTokenSource? _following;
    private ITimer? _quiet;

    /// <summary>A call of <paramref name="turnId"/> works on <paramref name="monitor"/>.</summary>
    public void On(string turnId, MonitorInfo monitor)
    {
        lock (_gate)
        {
            bubble.Show(monitor);
            _quiet?.Change(Quiet, Timeout.InfiniteTimeSpan);
            if (_turn == turnId)
                return;

            Leave();
            _turn = turnId;
            var following = _following = new CancellationTokenSource();
            _ = Task.Run(() => FollowAsync(turnId, following.Token));
        }
    }

    /// <summary>The person stopped the agent: the bubble goes, and the harness is told until it hears.</summary>
    public void Stopped()
    {
        lock (_gate)
        {
            Leave();
            bubble.Hide();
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

    private async Task FollowAsync(string turnId, CancellationToken cancellationToken)
    {
        try
        {
            var ended = await harness.TurnEndedAsync(turnId, cancellationToken).ConfigureAwait(false);
            lock (_gate)
            {
                if (_turn != turnId || cancellationToken.IsCancellationRequested)
                    return;
                if (ended)
                    Done(turnId);
                else
                    _quiet = clock.CreateTimer(_ => Done(turnId), null, Quiet, Timeout.InfiniteTimeSpan);
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    private void Done(string turnId)
    {
        lock (_gate)
        {
            if (_turn != turnId)
                return;
            Leave();
            bubble.Hide();
        }
    }

    private void Leave()
    {
        _turn = null;
        _following?.Cancel();
        _following = null;
        _quiet?.Dispose();
        _quiet = null;
    }

    public void Dispose()
    {
        lock (_gate)
            Leave();
    }
}
