namespace TheKrystalShip.Desktop.Bubble;

public enum PresencePhase
{
    Idle,
    In,
    Speaking,
    Out,
}

/// <summary>Everything a frame of the bubble is drawn from.</summary>
public sealed class PresenceState
{
    public PresencePhase Phase { get; internal set; } = PresencePhase.Idle;

    /// <summary>Whether anything is still drawn or moving; false when the frames can stop.</summary>
    public bool Alive { get; internal set; }

    /// <summary>Whether only the breath moves: shown, at rest, nothing heard.</summary>
    public bool Calm { get; internal set; }

    public double Y { get; internal set; } = SpeakingPresence.Top;

    public double Opacity { get; internal set; }

    public double Scale { get; internal set; } = SpeakingPresence.Small;

    public double Level { get; internal set; }

    public double Slow { get; internal set; }

    public double CoreR { get; internal set; } = SpeakingPresence.Core;

    /// <summary>The crown, relative to the core's centre.</summary>
    public (double X, double Y, double R)[] Points { get; } = new (double, double, double)[SpeakingPresence.PointCount];

    public (double Opacity, double Scale)[] Rings { get; } = [(0, 1), (0, 1), (0, 1)];

    public double GlowOpacity { get; internal set; } = 0.1;

    public double GlowScale { get; internal set; } = 1;

    public double Back { get; internal set; }

    public bool Muted { get; internal set; }

    public double Mute { get; internal set; }

    public double Mark { get; internal set; }

    public double Depth { get; internal set; }

    public double LevelDepth { get; internal set; }
}

/// <summary>
/// The motion of the assistant's speaking bubble: krystal-chat's <c>speakingPresence.js</c>, the reference for the bubble on
/// every surface, carried into C# with its constants and its arithmetic
/// (<c>kgsm-docs/decisions/0193-the-speaking-bubble-is-the-same-on-every-surface.md</c>). It owns no clock, no window and no
/// audio: <see cref="Step"/> advances it given the loudness heard (0 to 1) and fills <see cref="State"/>.
/// <c>SpeakingPresenceParityTests</c> holds it to the reference, frame by frame.
/// </summary>
public sealed class SpeakingPresence
{
    /// <summary>The bubble's box: the room the crown and the ripples take.</summary>
    public const double Box = 164;

    /// <summary>The core circle's radius at rest.</summary>
    public const double Core = 36;

    /// <summary>The bubble's centre at rest, below the edge it drops from.</summary>
    public const double Rest = 104;

    /// <summary>The bubble's centre before it drops in and after it rises out.</summary>
    public const double Top = -110;

    public const double MutedOpacity = 0.45;

    public const double PoseEase = 0.15;

    internal const int PointCount = 7;
    internal const double Small = 0.7;
    private const int Ripples = 3;
    private const double DropDelay = 0.08;
    private const double Drop = 0.48;
    private const double RestHold = 0.22;
    private const double Rise = 0.36;
    private const double BackScale = 0.14;
    private const double BackOpacity = 0.15;

    private readonly Spring[] _crown = [.. Enumerable.Range(0, PointCount).Select(_ => new Spring())];
    private readonly double[] _ages = [1, 1, 1];
    private readonly Spring _bell = new();
    private double _t;
    private bool _reduced;
    private (double Y, double Opacity, double Scale) _from = (Top, 0, Small);
    private double _since;
    private double _turn;
    private double _peak;
    private bool _armed = true;
    private double _backTo;
    private double _muteTo;
    private double _lastRipple = -1;
    private int _nextRipple;

    public PresenceState State { get; } = new();

    private sealed class Spring
    {
        public double X;
        public double V;

        public void To(double target, double stiffness, double damping, double dt)
        {
            const int n = 4;
            var h = dt / n;
            for (var i = 0; i < n; i++)
            {
                V += (stiffness * (target - X) - damping * V) * h;
                X += V * h;
            }
        }
    }

    private static double Clamp01(double x) => Math.Min(1, Math.Max(0, x));

    private static double Follow(double now, double target, double tau, double dt) => now + (target - now) * (1 - Math.Exp(-dt / tau));

    private static double Bezier(double x1, double y1, double x2, double y2, double x)
    {
        if (x <= 0) return 0;
        if (x >= 1) return 1;
        var u = x;
        for (var i = 0; i < 8; i++)
        {
            var cx = 3 * x1 * u * (1 - u) * (1 - u) + 3 * x2 * u * u * (1 - u) + u * u * u - x;
            var dx = 3 * x1 * (1 - u) * (1 - u) + 6 * (x2 - x1) * u * (1 - u) + 3 * (1 - x2) * u * u;
            if (Math.Abs(dx) < 1e-6) break;
            u = Clamp01(u - cx / dx);
        }

        return 3 * y1 * u * (1 - u) * (1 - u) + 3 * y2 * u * u * (1 - u) + u * u * u;
    }

    private (double Y, double Opacity, double Scale) Pose()
    {
        var age = _t - _since;
        if (State.Phase is PresencePhase.In or PresencePhase.Speaking)
        {
            if (_reduced) return (Rest, 1, 1);
            var p = Clamp01((age - DropDelay) / Drop);
            var e = Bezier(0.2, 0.8, 0.2, 1, p);
            return (_from.Y + (Rest - _from.Y) * e, _from.Opacity + (1 - _from.Opacity) * Clamp01(p * 2.5), _from.Scale + (1 - _from.Scale) * e);
        }

        if (State.Phase == PresencePhase.Out)
        {
            if (_reduced) return age < RestHold ? _from : (Top, 0, Small);
            var p = Clamp01((age - RestHold) / Rise);
            var q = Bezier(0.5, 0, 0.75, 0, p);
            return (_from.Y + (Top - _from.Y) * q, _from.Opacity * (1 - p), _from.Scale + (Small - _from.Scale) * q);
        }

        return (Top, 0, Small);
    }

    private void Ripple()
    {
        _ages[_nextRipple] = 0;
        _nextRipple = (_nextRipple + 1) % Ripples;
        _lastRipple = _t;
    }

    /// <summary>The bubble drops in. One still resting from before stays.</summary>
    public void Start(bool reduced = false)
    {
        _reduced = reduced;
        if (State.Phase == PresencePhase.Idle || (State.Phase == PresencePhase.Out && _t - _since >= RestHold))
        {
            _from = State.Phase == PresencePhase.Idle ? (Top, 0, Small) : (State.Y, State.Opacity, State.Scale);
            State.Phase = PresencePhase.In;
            _since = _t;
        }
        else if (State.Phase == PresencePhase.Out)
        {
            State.Phase = PresencePhase.Speaking;
        }

        State.Alive = true;
    }

    /// <summary>Whether the person is talking: the bubble draws back a little while they do.</summary>
    public void DrawBack(bool on) => _backTo = on ? 1 : 0;

    /// <summary>Whether the microphone is stopped.</summary>
    public void Mute(bool on)
    {
        _muteTo = on ? 1 : 0;
        State.Muted = on;
    }

    /// <summary>The bubble rests, then rises out.</summary>
    public void Stop()
    {
        if (State.Phase is PresencePhase.Idle or PresencePhase.Out) return;
        _from = (State.Y, State.Opacity, State.Scale);
        State.Phase = PresencePhase.Out;
        _since = _t;
    }

    public PresenceState Step(double dt, double heard)
    {
        var s = State;
        _t += dt;
        var raw = Clamp01(heard);
        if (s.Phase == PresencePhase.In && _t - _since >= DropDelay + Drop) s.Phase = PresencePhase.Speaking;
        if (s.Phase == PresencePhase.Out && _t - _since >= RestHold + (_reduced ? 0 : Rise)) s.Phase = PresencePhase.Idle;

        var level = Follow(s.Level, raw, raw > s.Level ? 0.03 : 0.12, dt);
        s.Level = level;
        s.Slow = Follow(s.Slow, level, 0.35, dt);

        var live = _reduced ? 0 : level;
        var breath = _reduced ? 0 : 0.035 * Math.Sin((Math.PI * 2 * _t) / 3.8) * Math.Max(0, 1 - 3 * level);
        s.CoreR = Core * (1 + breath + 0.2 * live);

        _turn = _reduced ? 0 : _turn + dt * (0.12 + 0.25 * s.Slow);
        for (var i = 0; i < PointCount; i++)
        {
            var wobble = 0.5 + 0.5 * Math.Sin(_t * (2.3 + i * 0.83) + i * 1.9) * Math.Sin(_t * (1.7 + i * 0.41) + i);
            _crown[i].To(live * (6 + 26 * wobble), 140, 12, dt);
            var rise = Math.Max(0, _crown[i].X);
            var angle = _turn + (i * Math.PI * 2) / PointCount;
            var dist = s.CoreR * 0.7 + rise;
            s.Points[i] = (Math.Cos(angle) * dist, Math.Sin(angle) * dist, 9 - 0.08 * rise);
        }

        _peak = Math.Max(level, _peak * Math.Exp(-dt / 1.5));
        var lift = level - s.Slow;
        var threshold = 0.2 * Math.Max(_peak, 0.3);
        if (!_reduced)
        {
            if (_armed && lift > threshold)
            {
                _armed = false;
                if (_t - _lastRipple > 0.35 || _lastRipple < 0) Ripple();
            }
            else if (!_armed && lift < threshold * 0.5)
            {
                _armed = true;
            }
        }

        for (var i = 0; i < Ripples; i++)
        {
            _ages[i] = Math.Min(1, _ages[i] + dt / 0.9);
            s.Rings[i] = (_reduced ? 0 : (1 - _ages[i]) * 0.6, 1 + _ages[i] * 0.9);
        }

        s.GlowOpacity = 0.1 + 0.4 * live;
        s.GlowScale = 1 + 0.5 * live;

        var p = Pose();
        var back = _muteTo != 0 ? 0 : _backTo;
        s.Back = _reduced ? back : Follow(s.Back, back, PoseEase, dt);
        s.Mute = _reduced ? _muteTo : Follow(s.Mute, _muteTo, PoseEase, dt);
        s.Y = p.Y;
        s.Opacity = p.Opacity * (1 - BackOpacity * s.Back) * (1 - (1 - MutedOpacity) * s.Mute);
        s.Scale = p.Scale * (1 - BackScale * s.Back);
        s.Mark = p.Opacity * s.Mute;

        // The header's shadow, which the desktop has no header to hang from; it decides when the reference is at rest.
        var target = s.Phase != PresencePhase.Idle ? Math.Max(0, 0.82 * (s.Y + 50 * s.Scale + 40)) : 0;
        if (_reduced) (_bell.X, _bell.V) = (target, 0);
        else _bell.To(target, 70, 11, dt);
        s.Depth = Math.Max(0, _bell.X);
        s.LevelDepth = _reduced ? 0 : 0.82 * 10 * level * Math.Min(1, s.Depth / 10);

        s.Calm = s.Phase == PresencePhase.Speaking && level < 0.02 && Math.Abs(_bell.V) < 0.5 && Math.Abs(s.Mute - _muteTo) < 0.01
                 && s.Rings.All(r => r.Opacity <= 0.001) && _crown.All(c => Math.Abs(c.X) < 0.5 && Math.Abs(c.V) < 0.5);
        s.Alive = s.Phase != PresencePhase.Idle || s.Depth > 0.5 || Math.Abs(_bell.V) > 0.5;
        if (!s.Alive)
        {
            (_bell.X, _bell.V) = (0, 0);
            (s.Depth, s.LevelDepth) = (0, 0);
        }

        return s;
    }
}
