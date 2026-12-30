using System.Diagnostics;

using TheKrystalShip.Desktop.Screen;

namespace TheKrystalShip.Desktop.Captures;

/// <summary>What the person sees of a capture: a dashed line round what is captured, and everything else darker (canvas DfwrjsMNSAd93KZHtWGyrE, sheet 64). It is in no capture.</summary>
public interface IOutline : IDisposable
{
    /// <summary>Opens it round an area, from the upper left corner; done once it has rested long enough to be seen, or when it cannot be shown.</summary>
    Task OpenAsync(Area area, MonitorInfo on, (byte R, byte G, byte B) accent, CancellationToken cancellationToken);

    /// <summary>The recording begins: the line is red from now on.</summary>
    void Records();

    /// <summary>What is recorded has moved.</summary>
    void Follow(Area area);

    /// <summary>Fades it out, or takes it away at once.</summary>
    void Close(bool atOnce = false);
}

/// <summary>What a system draws of the outline at one moment.</summary>
/// <param name="Line">What the line runs round, on its outer side.</param>
/// <param name="Room">The monitor it stands on.</param>
/// <param name="Opacity">Of all of it, 0 to 1.</param>
/// <param name="Dark">How dark the rest of the monitor is, 0 to 1, before <paramref name="Opacity"/>.</param>
/// <param name="Scale">The monitor's.</param>
public readonly record struct OutlineLook(Area Line, Area Room, (byte R, byte G, byte B) Colour, double Opacity, double Dark, double Scale);

/// <summary>Where a system shows the outline: windows over the others that take no focus and no click. Used from one thread.</summary>
public interface IOutlineSurface : IDisposable
{
    void Open();

    void Draw(in OutlineLook look);

    /// <summary>Has the system draw what it owes, while nothing moves.</summary>
    void Rest();

    void Hide();

    /// <summary>Whether the person's system moves things.</summary>
    bool Animates { get; }
}

/// <summary>The outline's measures and its times.</summary>
public static class OutlineShape
{
    public static readonly TimeSpan Opens = TimeSpan.FromMilliseconds(400), Rests = TimeSpan.FromMilliseconds(300), Fades = TimeSpan.FromMilliseconds(450);
    public static readonly (byte R, byte G, byte B) Red = (0xEF, 0x44, 0x44);

    /// <summary>In the pixels of a monitor at 100 %: the line, an elbow's arm, and a dash with its gap.</summary>
    public const double Line = 2, Elbow = 16, Dash = 8, Gap = 6;

    private const double Beside = 1, Darkest = 0.38;

    /// <summary>What the line runs round: the area and a little more, so that it is never on it; within the monitor where there is no room.</summary>
    public static Area Round(Area area, Area room, double scale)
    {
        var by = (int)Math.Round((Line + Beside) * scale);
        return new Area(area.X - by, area.Y - by, area.Width + 2 * by, area.Height + 2 * by).Within(room);
    }

    /// <summary>The outline while it opens, <paramref name="done"/> of the way: quick at first and slower at the end, with room for its elbows from the start.</summary>
    public static Area Opening(Area round, double done, double scale)
    {
        var part = 1 - Math.Pow(1 - Math.Clamp(done, 0, 1), 3);
        var least = (int)Math.Round(2 * (Elbow + 2) * scale);
        return round with { Width = Of(round.Width), Height = Of(round.Height) };

        int Of(int whole) => Math.Min(whole, Math.Max(least, (int)Math.Round(whole * part)));
    }

    /// <summary>How dark the rest is, <paramref name="done"/> of the way through the opening.</summary>
    public static double DarkAt(double done) => Darkest * Math.Clamp(done / 0.6, 0, 1);

    /// <summary>The parts of a side that are drawn: an elbow's arm at each end, which keeps its size, and dashes between them that are alike from both ends.</summary>
    public static IReadOnlyList<(int From, int To)> Along(int length, double scale)
    {
        var arm = (int)Math.Round(Elbow * scale);
        if (length <= 2 * arm)
            return [(0, length)];
        var between = length - 2 * arm;
        var count = (int)Math.Round(between / ((Dash + Gap) * scale));
        List<(int, int)> parts = [(0, arm)];
        for (var i = 0; i < count; i++)
        {
            var (each, gap) = ((double)between / count, Gap / (Dash + Gap) / 2);
            parts.Add((arm + (int)Math.Round((i + gap) * each), arm + (int)Math.Round((i + 1 - gap) * each)));
        }

        parts.Add((length - arm, length));
        return parts;
    }
}

/// <summary>The outline, with a thread of its own that sleeps while there is none.</summary>
public sealed class OutlineThread : IOutline
{
    private static readonly TimeSpan TurnsRed = TimeSpan.FromMilliseconds(100);

    private readonly IOutlineSurface _surface;
    private readonly Lock _gate = new();
    private readonly AutoResetEvent _asked = new(false);
    private Thread? _thread;
    private bool _broken, _ended;
    private Shown? _now;

    // One capture's outline, with the moments of its clock at which it went on to the next thing.
    private sealed class Shown(Area area, MonitorInfo on, (byte R, byte G, byte B) accent)
    {
        public readonly Stopwatch Clock = Stopwatch.StartNew();
        public readonly TaskCompletionSource Rested = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public readonly MonitorInfo On = on;
        public readonly (byte R, byte G, byte B) Accent = accent;
        public Area Area = area;
        public TimeSpan? Red, Fading;
        public bool Gone;
    }

    public OutlineThread(IOutlineSurface surface) => _surface = surface;

    public Task OpenAsync(Area area, MonitorInfo on, (byte R, byte G, byte B) accent, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            if (_broken || _ended)
                return Task.CompletedTask;
            _now = new Shown(area, on, accent);
            if (_thread is null)
            {
                _thread = new Thread(Run) { IsBackground = true, Name = "outline" };
                _thread.Start();
            }

            _asked.Set();
            return _now.Rested.Task.WaitAsync(cancellationToken);
        }
    }

    public void Records() => Change(s => s.Red ??= s.Clock.Elapsed);

    public void Follow(Area area) => Change(s => s.Area = area);

    public void Close(bool atOnce = false) => Change(s =>
    {
        s.Fading ??= s.Clock.Elapsed;
        s.Gone |= atOnce;
    });

    private void Change(Action<Shown> how)
    {
        lock (_gate)
        {
            if (_now is { } now)
                how(now);
        }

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
            // What was asked for is captured without its outline.
            Console.Error.WriteLine($"The outline is not shown: {ex.Message}");
        }
        finally
        {
            lock (_gate)
            {
                _broken = true;
                _now?.Rested.TrySetResult();
            }

            _surface.Dispose();
        }
    }

    private void Draw()
    {
        OutlineLook? drawn = null;
        while (true)
        {
            Shown? it;
            OutlineLook look = default;
            var over = false;
            lock (_gate)
            {
                if (_ended)
                    return;
                it = _now;
                if (it is not null)
                {
                    (look, over) = LookOf(it, _surface.Animates);
                    if (over)
                        _now = null;
                }
            }

            if (it is null || over)
            {
                if (drawn is not null)
                    _surface.Hide();
                drawn = null;
                it?.Rested.TrySetResult();
                if (it is null)
                    _asked.WaitOne();
                continue;
            }

            if (look != drawn)
                _surface.Draw(look);
            else
                _surface.Rest();
            var moves = drawn is null || look != drawn;
            drawn = look;
            if (it.Clock.Elapsed >= (_surface.Animates ? OutlineShape.Opens : TimeSpan.Zero) + OutlineShape.Rests)
                it.Rested.TrySetResult();
            _asked.WaitOne(moves ? 8 : 33);
        }
    }

    // What it looks like now, and whether it is over.
    private static (OutlineLook Look, bool Over) LookOf(Shown it, bool animates)
    {
        var at = it.Clock.Elapsed;
        var opened = animates ? at / OutlineShape.Opens : 1;
        var faded = it.Fading is { } since ? it.Gone || !animates ? 1 : (at - since) / OutlineShape.Fades : 0;
        var red = it.Red is { } from ? Math.Clamp((at - from) / TurnsRed, 0, 1) : 0;
        var round = OutlineShape.Round(it.Area, it.On.Bounds, it.On.Scale);
        // Slow at both ends.
        var gone = Math.Clamp(faded, 0, 1);
        gone = gone * gone * (3 - 2 * gone);
        byte Mix(byte a, byte b) => (byte)Math.Round(a + (b - a) * red);
        return (new OutlineLook(
            OutlineShape.Opening(round, opened, it.On.Scale), it.On.Bounds,
            (Mix(it.Accent.R, OutlineShape.Red.R), Mix(it.Accent.G, OutlineShape.Red.G), Mix(it.Accent.B, OutlineShape.Red.B)),
            1 - gone, OutlineShape.DarkAt(opened), it.On.Scale), faded >= 1);
    }

    public void Dispose()
    {
        lock (_gate)
            _ended = true;
        _asked.Set();
        _thread?.Join(TimeSpan.FromSeconds(2));
        _asked.Dispose();
    }
}
