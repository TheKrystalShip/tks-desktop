namespace TheKrystalShip.Desktop.Stop;

/// <summary>The person pulled the emergency stop, or nothing may act now.</summary>
public sealed class StoppedException(string message) : OperationCanceledException(message);

/// <summary>
/// The gate every input to the computer passes, and what the person closes with two presses of Escape. Closing it cuts what
/// is being done at once and refuses everything asked before that moment. It is never opened again by a call: only what
/// the person asks afterwards passes, and nothing passes that no person asked for.
/// </summary>
/// <remarks>
/// It asks nothing of the model or the harness. A pass is checked and the input sent under one lock, so once
/// <see cref="Pull"/> has returned nothing more of an earlier task reaches the computer.
/// </remarks>
public sealed class EmergencyStop(TimeProvider clock, Action release)
{
    /// <summary>What the model reads when it was stopped.</summary>
    public const string StoppedText = "The person stopped you with the emergency stop. Nothing more is done. Do not go on: wait for what they ask next.";

    private readonly Lock _hands = new();
    private long _pulledAt = clock.GetUtcNow().UtcTicks;
    private volatile bool _heard;
    private CancellationTokenSource _running = new();

    /// <summary>Told after each pull, once nothing can act any more.</summary>
    public event Action? Pulled;

    /// <summary>
    /// Whether the person's Escape is being listened for. Nothing acts while it is not: a stop that cannot be heard is no stop.
    /// </summary>
    public bool Heard
    {
        get => _heard;
        set
        {
            _heard = value;
            if (!value)
                Cut();
        }
    }

    /// <summary>Stops everything asked until now, and lets go of every key and button held.</summary>
    public void Pull()
    {
        Cut();
        Pulled?.Invoke();
    }

    private void Cut()
    {
        // The mark is set before the lock is waited for, so an input that has yet to be sent already finds it.
        Interlocked.Exchange(ref _pulledAt, clock.GetUtcNow().UtcTicks);
        CancellationTokenSource running;
        lock (_hands)
        {
            release();
            running = _running;
            _running = new CancellationTokenSource();
        }

        running.Cancel();
    }

    /// <summary>
    /// The pass of a call whose turn began at <paramref name="began"/>, which holds until the next pull. A turn begun before
    /// the last pull, or before this program started, gets none; nor does one no person started.
    /// </summary>
    /// <exception cref="StoppedException">The call may not act.</exception>
    public Pass Enter(DateTimeOffset? began, bool attended)
    {
        lock (_hands)
        {
            if (!attended)
                throw new StoppedException("This computer is only used when a person asks for it, and nobody started this. Nothing was done.");
            if (began is not { } at)
                throw new StoppedException("The request does not say when it was asked, so it cannot be told from one that was stopped. Nothing was done.");
            var pass = new Pass(this, at.UtcTicks, _running.Token);
            Check(pass);
            return pass;
        }
    }

    private void Check(Pass pass)
    {
        if (!_heard)
            throw new StoppedException("The emergency stop is not working, so nothing may act on this computer. Tell the person to restart the assistant.");
        if (pass.Began <= Interlocked.Read(ref _pulledAt))
            throw new StoppedException(StoppedText);
    }

    /// <summary>What one call may act with.</summary>
    public sealed class Pass
    {
        private readonly EmergencyStop _stop;

        internal Pass(EmergencyStop stop, long began, CancellationToken stopped)
        {
            _stop = stop;
            Began = began;
            Stopped = stopped;
        }

        internal long Began { get; }

        /// <summary>Cancelled when the person pulls the stop.</summary>
        public CancellationToken Stopped { get; }

        /// <summary>Throws when the person has pulled the stop: before work that cannot be cut half way, such as starting a program.</summary>
        public void Check()
        {
            lock (_stop._hands)
                _stop.Check(this);
        }

        /// <summary>Sends one input, unless the person has pulled the stop.</summary>
        public void Do(Action input)
        {
            lock (_stop._hands)
            {
                _stop.Check(this);
                input();
            }
        }
    }
}
