namespace TheKrystalShip.Desktop.Stop;

/// <summary>The person pulled the emergency stop, or nothing may act now.</summary>
public sealed class StoppedException(string message) : OperationCanceledException(message);

/// <summary>
/// The gate every input to the computer passes, and what the person closes with two presses of Escape. Closing it cuts what
/// is being done at once and refuses everything asked before that moment. It is never opened again by a call: only what
/// the person asks afterwards passes, and nothing passes that no person asked for. What they asked to be done once something is over
/// passes then, unless they pulled the stop since and have asked for nothing new.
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
    /// <summary>What the model reads when what it waited for has come, and the person has stopped it meanwhile.</summary>
    public const string StoppedSince = "The person pressed the emergency stop after they asked for this, so it was not done. Tell them what is over, and that you did not do the rest because they had stopped you.";

    private long _pulledAt = clock.GetUtcNow().UtcTicks;
    // When the person pulled it last, and when they last asked for something: a wait they set before this program began still stands.
    private long _stoppedAt, _askedAt;
    private volatile bool _heard;
    private long _actedAt;
    private CancellationTokenSource _running = new();

    /// <summary>When the last input was sent to the computer; long ago when none was.</summary>
    public DateTimeOffset Acted => new(Interlocked.Read(ref _actedAt), TimeSpan.Zero);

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
                Cut(byPerson: false);
        }
    }

    /// <summary>Stops everything asked until now, and lets go of every key and button held.</summary>
    public void Pull()
    {
        Cut(byPerson: true);
        Pulled?.Invoke();
    }

    private void Cut(bool byPerson)
    {
        // The mark is set before the lock is waited for, so an input that has yet to be sent already finds it.
        var now = clock.GetUtcNow().UtcTicks;
        Interlocked.Exchange(ref _pulledAt, now);
        if (byPerson)
            Interlocked.Exchange(ref _stoppedAt, now);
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
    /// the last pull, or before this program started, gets none; nor does one no person started, but for one that does what they asked for at
    /// <paramref name="asked"/> to be done now.
    /// </summary>
    /// <exception cref="StoppedException">The call may not act.</exception>
    public Pass Enter(DateTimeOffset? began, bool attended, DateTimeOffset? asked = null)
    {
        lock (_hands)
        {
            if (!attended && asked is { } then)
            {
                if (Interlocked.Read(ref _stoppedAt) is > 0 and var stopped && Math.Max(then.UtcTicks, _askedAt) <= stopped)
                    throw new StoppedException(StoppedSince);
            }
            else if (!attended)
                throw new StoppedException("This computer is only used when a person asks for it, and nobody started this. Nothing was done.");
            if (began is not { } at)
                throw new StoppedException("The request does not say when it was asked, so it cannot be told from one that was stopped. Nothing was done.");
            var pass = new Pass(this, at.UtcTicks, _running.Token);
            Check(pass);
            if (attended)
                _askedAt = Math.Max(_askedAt, pass.Began);
            return pass;
        }
    }

    private long Time => clock.GetUtcNow().UtcTicks;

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
                Interlocked.Exchange(ref _stop._actedAt, _stop.Time);
            }
        }
    }
}
