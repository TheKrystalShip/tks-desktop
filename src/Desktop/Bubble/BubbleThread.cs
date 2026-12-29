using System.Diagnostics;

using TheKrystalShip.Desktop.Screen;

namespace TheKrystalShip.Desktop.Bubble;

/// <summary>Where a system shows the bubble: a window over every other that takes no focus and no click. Used from one thread.</summary>
public interface IBubbleSurface : IDisposable
{
    /// <summary>Makes the window, not yet shown. Throws when the system has no way to show it.</summary>
    void Open();

    /// <summary>Shows a square picture (premultiplied; blue, green, red, alpha) at a place of the desktop.</summary>
    void Draw(int x, int y, int size, ReadOnlySpan<byte> pixels);

    void Hide();

    /// <summary>Whether the person's system moves things.</summary>
    bool Animates { get; }

    /// <summary>The part of a monitor that windows use, without its bars.</summary>
    Area WorkArea(MonitorInfo monitor);
}

/// <summary>Where on the monitor the bubble stands.</summary>
public enum BubblePlace
{
    /// <summary>At the lower right: an agent at work, out of the way.</summary>
    LowerRight,

    /// <summary>At the top, in the middle: the app itself, there all the time.</summary>
    TopCentre,
}

/// <summary>The core of the bubble as it stands on the desktop, in its pixels.</summary>
public sealed record BubbleSpot(int X, int Y, int Radius)
{
    public bool Holds(int x, int y) => (long)(x - X) * (x - X) + (long)(y - Y) * (y - Y) <= (long)Radius * Radius;
}

/// <summary>
/// The speaking bubble on a monitor, the size of Pocket's floating one. It has a thread of its own, which sleeps while the
/// bubble is not shown, so nothing waits for its drawing.
/// </summary>
public sealed class BubbleThread : IBubble, IDisposable
{
    // Pocket's floating bubble: the box of 164 with its core, 72 across, at 48.
    private const double Box = SpeakingPresence.Box * 48 / 72;
    private const double Margin = 12;

    private readonly IBubbleSurface _surface;
    private (byte R, byte G, byte B) _accent;
    private readonly BubblePlace _place;
    private readonly Lock _gate = new();
    private readonly AutoResetEvent _asked = new(false);
    private readonly Thread _thread;
    private MonitorInfo? _on;
    private bool _shown;
    private bool _ended;
    private (bool Faded, bool Mark, bool Talking, AvatarPose Avatar) _pose;
    private Avatar? _avatar;
    private double _level;
    private bool _records;
    private volatile BubbleSpot? _spot;

    public BubbleThread(IBubbleSurface surface, (byte R, byte G, byte B) accent, BubblePlace place = BubblePlace.LowerRight)
    {
        (_surface, _accent, _place) = (surface, accent, place);
        _thread = new Thread(Run) { IsBackground = true, Name = "bubble" };
        _thread.Start();
    }

    public void Show(MonitorInfo monitor)
    {
        lock (_gate)
            (_on, _shown) = (monitor, true);
        _asked.Set();
    }

    public void Hide()
    {
        lock (_gate)
            _shown = false;
        _asked.Set();
    }

    /// <summary>Where the bubble's core is, or null while it is not shown.</summary>
    public BubbleSpot? Spot => _spot;

    /// <summary>The pose of the voice: faded while it hears nothing, with the crossed microphone or without, drawn back while the person talks, and what its avatar does.</summary>
    public void Pose(bool faded, bool mark, bool talking, AvatarPose avatar = AvatarPose.Rests)
    {
        lock (_gate)
            _pose = (faded, mark, talking, avatar);
        _asked.Set();
    }

    /// <summary>The colour it is drawn in from now on, and who sits in it; null for nobody.</summary>
    public void Look((byte R, byte G, byte B) accent, Avatar? avatar)
    {
        lock (_gate)
            (_accent, _avatar) = (accent, avatar);
        _asked.Set();
    }

    public void Records(bool on)
    {
        lock (_gate)
            _records = on;
        _asked.Set();
    }

    /// <summary>The loudness of the voice now, 0 to 1.</summary>
    public void Level(double level)
    {
        lock (_gate)
            _level = level;
        _asked.Set();
    }

    private void Run()
    {
        try
        {
            _surface.Open();
            Draw();
        }
        catch (Exception ex)
        {
            // The agent works without its bubble; the stop does not depend on it.
            Console.Error.WriteLine($"The bubble is not shown: {ex.Message}");
        }
        finally
        {
            _surface.Dispose();
        }
    }

    private void Draw()
    {
        var model = new SpeakingPresence();
        var painter = new BubblePainter();
        var pixels = Array.Empty<byte>();
        var visible = false;
        var clock = Stopwatch.StartNew();
        var last = clock.Elapsed;
        var (posed, since) = (AvatarPose.Rests, last);
        const double dotComesIn = 0.15;
        var dot = 0.0;
        while (true)
        {
            var state = model.State;
            _asked.WaitOne(!visible ? Timeout.Infinite : state.Calm && dot == 0 ? 50 : 16);
            MonitorInfo? on;
            bool shown;
            double level;
            (byte R, byte G, byte B) accent;
            (bool Faded, bool Mark, bool Talking, AvatarPose Avatar) pose;
            Avatar? avatar;
            bool records;
            lock (_gate)
            {
                if (_ended)
                    return;
                (on, shown, level, pose, accent, avatar, records) = (_on, _shown, _level, _pose, _accent, _avatar, _records);
            }

            var now = clock.Elapsed;
            if (pose.Avatar != posed)
                (posed, since) = (pose.Avatar, now);
            var step = visible ? Math.Min(0.05, (now - last).TotalSeconds) : 0;
            last = now;
            if (shown)
                model.Start(reduced: !_surface.Animates);
            else
                model.Stop();
            model.Mute(pose.Faded);
            model.DrawBack(pose.Talking);
            model.Step(step, level);
            dot = Math.Clamp(dot + (records ? step : -step) / dotComesIn, 0, 1);

            // Out of sight once it has risen out: what the reference still settles then is the shadow, which is not drawn here.
            if (on is not null && state.Phase != PresencePhase.Idle)
            {
                var size = (int)Math.Round(Box * on.Scale);
                var margin = (int)(Margin * on.Scale);
                if (pixels.Length != size * size * 4)
                    pixels = new byte[size * size * 4];
                painter.Paint(state, size, accent, pixels, pose.Mark, avatar?.At(posed, (now - since).TotalSeconds, still: !_surface.Animates), new RecordingDot(dot, _surface.Animates ? now.TotalSeconds % 1 : 1));
                var room = _surface.WorkArea(on);
                var (x, y) = _place == BubblePlace.TopCentre
                    ? (room.X + (room.Width - size) / 2, room.Y)
                    : (room.Right - size - margin, room.Bottom - size - margin);
                _surface.Draw(x, y, size, pixels);
                _spot = new BubbleSpot(x + size / 2, y + size / 2, (int)Math.Round(size * SpeakingPresence.Core / SpeakingPresence.Box));
                visible = true;
            }
            else if (visible)
            {
                _surface.Hide();
                _spot = null;
                visible = false;
            }
        }
    }

    public void Dispose()
    {
        lock (_gate)
            _ended = true;
        _asked.Set();
        _thread.Join(TimeSpan.FromSeconds(2));
        _asked.Dispose();
    }
}
