using System.Text;

using TheKrystalShip.Agent.Mcp;
using TheKrystalShip.Desktop;
using TheKrystalShip.Desktop.Bubble;
using TheKrystalShip.Desktop.Captures;
using TheKrystalShip.Desktop.Clipboards;
using TheKrystalShip.Desktop.Harness;
using TheKrystalShip.Desktop.Pages;
using TheKrystalShip.Desktop.Screen;
using TheKrystalShip.Desktop.Stop;
using TheKrystalShip.Desktop.Tools;
using TheKrystalShip.Desktop.Windows;

namespace Desktop.Tests;

/// <summary>A clock that jumps to whatever is waited for, so nothing under test waits and every wait is counted.</summary>
internal sealed class JumpingClock : TimeProvider
{
    public static readonly DateTimeOffset Start = new(2026, 12, 21, 12, 0, 0, TimeSpan.Zero);
    private long _ticks = Start.UtcTicks;

    public override DateTimeOffset GetUtcNow() => new(Interlocked.Read(ref _ticks), TimeSpan.Zero);

    public void Advance(TimeSpan by) => Interlocked.Add(ref _ticks, by.Ticks);

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var timer = new Timer();
        if (dueTime != Timeout.InfiniteTimeSpan)
        {
            Advance(dueTime);
            ThreadPool.QueueUserWorkItem(_ =>
            {
                if (!timer.Disposed) callback(state);
            });
        }

        return timer;
    }

    private sealed class Timer : ITimer
    {
        public volatile bool Disposed;
        public bool Change(TimeSpan dueTime, TimeSpan period) => !Disposed;
        public void Dispose() => Disposed = true;
        public ValueTask DisposeAsync() { Disposed = true; return default; }
    }
}

/// <summary>A part of the fake desktop that scrolls.</summary>
internal sealed class Scroller(string name, Area area, int total, int notch)
{
    public string Name { get; } = name;
    public Area Area => In is null ? area : area with { Y = area.Y - In.Top };
    public int Total { get; set; } = total;
    public int Notch { get; } = notch;
    public int Top { get; set; }

    /// <summary>The page it stands in and moves with.</summary>
    public Scroller? In { get; init; }

    /// <summary>Whether its program tells of it.</summary>
    public bool Told { get; init; } = true;

    /// <summary>Whether it says that it scrolls and does not, as a page behind a dialog.</summary>
    public bool Stuck { get; init; }

    /// <summary>How much more is in it after each notch.</summary>
    public int Loads { get; init; }
}

/// <summary>The computer's one clipboard. A program reads what is offered when Ctrl+V is pressed, or a menu clicked, and copies when the test says.</summary>
internal sealed class FakeClipboard : IClipboard
{
    private Offered? _offer;

    /// <summary>What stands there now.</summary>
    public ClipboardContent Holds { get; private set; } = new();

    public uint Changes { get; private set; } = 1;

    /// <summary>Whether the program in front takes what is pasted.</summary>
    public bool Takes { get; set; } = true;

    /// <summary>What was pasted, whoever put it there.</summary>
    public List<ClipboardContent> Pasted { get; } = [];

    public string? Sort => Holds.Text is not null ? "a text" : Holds.Files.Count > 0 ? "files" : null;

    public ClipboardContent? Read() => Holds;

    /// <summary>A program or the person copies something.</summary>
    public void Copy(ClipboardContent content) => (Holds, Changes, _offer) = (content, Changes + 1, null);

    public void Paste()
    {
        if (!Takes) return;
        Pasted.Add(Holds);
        _offer?.Read();
    }

    public IClipboardOffer? Offer(ClipboardContent content, WindowInfo to)
    {
        (Holds, Changes) = (content, Changes + 1);
        return _offer = new Offered(Changes);
    }

    public bool Restore(ClipboardContent content, uint ifStill)
    {
        if (Changes != ifStill) return false;
        (Holds, Changes, _offer) = (content, Changes + 1, null);
        return true;
    }

    private sealed class Offered(uint changes) : IClipboardOffer
    {
        private readonly TaskCompletionSource _taken = new();
        public uint Changes => changes;
        public Task Taken => _taken.Task;
        public int Reads { get; private set; }
        public void Read() { Reads++; _taken.TrySetResult(); }
    }
}

/// <summary>A desktop of scripted windows that writes down every input, in words.</summary>
internal sealed class FakeDesktop : IScreen, IWindows, IHands, IPrograms, INames, IArranger, IMedia, IVideo, IBin
{
    /// <summary>The desktop with every part there is.</summary>
    public Platform Whole => new()
    {
        Name = "fake", System = "Fake 1", Screen = this, Windows = this, Hands = this, Programs = this, Watch = _ => throw new NotSupportedException(),
        Names = this, Arranger = this, Clipboard = Board, Media = this, Video = this, Bin = this,
    };

    private readonly Lock _gate = new();
    private readonly List<string> _log = [];
    private readonly HashSet<string> _held = [];
    private WindowInfo? _focused;

    public List<MonitorInfo> Screens { get; } = [new(1, new Area(0, 0, 1000, 800), true, 1), new(2, new Area(-1000, 0, 1000, 800), false, 1)];

    public List<WindowInfo> Open { get; } = [];

    public Dictionary<nint, Area[]> Menus { get; } = [];

    /// <summary>Where this system tells of its windows; null on one that does not.</summary>
    public WindowSignals? Signals { get; set; }

    public FakeClipboard Board { get; } = new();

    /// <summary>The text that is selected; null when the program does not say.</summary>
    public string? Marked { get; set; }

    public string? Selected(WindowInfo window) => Marked;

    /// <summary>Whether the cursor stands before the first word.</summary>
    public bool AtStart { get; set; }

    public bool CursorAtStart(WindowInfo window) => AtStart;

    /// <summary>What plays, asked for each time.</summary>
    public List<Playing> Plays { get; } = [];

    /// <summary>What a program does when it is asked; null for one that says no.</summary>
    public Func<Playing, MediaActs, Playing>? Obeys { get; set; }

    public IReadOnlyList<Playing> Now() => [.. Plays];

    public bool Ask(Playing playing, MediaActs act)
    {
        Did($"{act} {playing.Program}".ToLowerInvariant());
        if (Obeys is null) return false;
        Plays[Plays.IndexOf(playing)] = Obeys(playing, act);
        return true;
    }

    /// <summary>The shade of the whole desktop: another one is another screen.</summary>
    public byte Shade { get; set; } = 10;

    /// <summary>Parts of the desktop with a shade of their own.</summary>
    public Dictionary<Area, byte> Patches { get; } = [];

    /// <summary>Called each time the screen is looked at, before it is.</summary>
    public Action? OnSight { get; set; }

    /// <summary>Called each time a window is asked what stands in it, before it answers.</summary>
    public Action? OnAsked { get; set; }

    /// <summary>Called with each input's words, before it is written down.</summary>
    public Action<string>? OnInput { get; set; }

    /// <summary>Whether Windows brings the window asked for to the front.</summary>
    public bool Brings { get; set; } = true;

    /// <summary>The programs that can be started and the window each opens.</summary>
    public Dictionary<string, WindowInfo> Installed { get; } = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyList<string> Log { get { lock (_gate) return [.. _log]; } }

    public IReadOnlyCollection<string> Held { get { lock (_gate) return [.. _held]; } }

    public WindowInfo Put(string title, string program, Area? bounds = null, bool elevated = false, string type = "Window", bool shell = false)
    {
        var window = new WindowInfo(Open.Count + 1, title, program, type, bounds ?? new Area(100, 100, 400, 200), Elevated: elevated, Shell: shell) { Sort = FileExplorer.SortOf(program, type) };
        Open.Insert(0, window);
        _focused = window;
        return window;
    }

    public void Focus(WindowInfo? window) => _focused = window;

    /// <summary>What each window says stands in it.</summary>
    public Dictionary<nint, List<ControlInfo>> Says { get; } = [];

    /// <summary>The pictures and tables that stand in each window.</summary>
    public Dictionary<nint, List<ShapeInfo>> Shown { get; } = [];

    /// <summary>The words of a page that are no names.</summary>
    public List<ControlInfo> Unnamed { get; } = [];

    public IReadOnlyList<ControlInfo> Written(WindowInfo window) => [.. Unnamed];

    public IReadOnlyList<ShapeInfo> Shapes(WindowInfo window) => Shown.TryGetValue(window.Id, out var shapes) ? [.. shapes] : [];

    /// <summary>When each picture of the last video was taken, and how long the video is.</summary>
    public List<TimeSpan> Pictures { get; } = [];

    public TimeSpan? Filmed { get; private set; }

    public (int Width, int Height)? FilmSize { get; private set; }

    public IClipWriter Begin(string path, int width, int height, int perSecond)
    {
        FilmSize = (width, height);
        File.WriteAllText(path, "video");
        return new FakeVideo(this);
    }

    private sealed class FakeVideo(FakeDesktop of) : IClipWriter
    {
        public void Add(Frame frame, TimeSpan at) => of.Pictures.Add(at);
        public void Finish(TimeSpan length) => of.Filmed = length;
        public void Dispose() { }
    }

    public IReadOnlyList<ControlInfo> Controls(WindowInfo window)
    {
        OnAsked?.Invoke();
        return Says.TryGetValue(window.Id, out var said) ? [.. said] : [];
    }

    /// <summary>The windows that ask whether to delete for good, and what deletes without a question.</summary>
    public HashSet<nint> AskForGood { get; } = [];

    public HashSet<string> Unasked { get; } = [];

    public bool AsksToDeleteForGood(WindowInfo window) => AskForGood.Contains(window.Id);
    public bool DeletesUnasked(WindowInfo window, string what) => Unasked.Contains(what);

    private void Did(string what)
    {
        OnInput?.Invoke(what);
        lock (_gate) _log.Add(what);
    }

    public IReadOnlyList<MonitorInfo> Monitors() => Screens;
    public WindowInfo? Focused() => _focused;
    public IReadOnlyList<WindowInfo> All() => [.. Open.Where(w => !w.Shell)];
    public WindowInfo? At(int x, int y) => Open.FirstOrDefault(w => w.Bounds.Contains(x, y));
    public IReadOnlyList<Area> Popups(WindowInfo window) => Menus.GetValueOrDefault(window.Id) ?? [];

    public Frame Glance(Area area) => Capture(area);

    public (Frame Shown, Frame Seen) Look(Area area) => Capture(area) is var one ? (one, one) : default;

    public IFilm Film(Area area, int width, int height) => new PlainFilm(this, width, height);

    public Frame Capture(Area area)
    {
        OnSight?.Invoke();
        var pixels = new byte[area.Width * area.Height * 4];
        Array.Fill(pixels, Shade);
        foreach (var (patch, shade) in Patches)
        {
            var part = patch.Within(area);
            for (var y = part.Y; y < part.Bottom; y++)
                pixels.AsSpan(((y - area.Y) * area.Width + part.X - area.X) * 4, part.Width * 4).Fill(shade);
        }

        // Lines of a shade and a length of their own, two pixels of every twelve, as text has.
        foreach (var scroller in Scrollers)
        {
            var part = scroller.Area.Within(area);
            for (var y = part.Y; y < part.Bottom; y++)
            {
                var at = y - scroller.Area.Y + scroller.Top;
                if (at % 12 < 2 && at < scroller.Total)
                    pixels.AsSpan(((y - area.Y) * area.Width + part.X - area.X) * 4, part.Width * (30 + at / 12 * 37 % 60) / 100 * 4).Fill((byte)(60 + at / 12 * 53 % 190));
            }
        }

        return new Frame(area.Width, area.Height, pixels);
    }

    public void Bring(WindowInfo window)
    {
        Did($"bring {window.Title}");
        if (Brings) _focused = window;
    }

    /// <summary>Whether a window that is asked to close does.</summary>
    public bool Closes { get; set; } = true;

    public void Close(WindowInfo window)
    {
        Did($"close {window.Title}");
        if (!Closes) return;
        Open.RemoveAll(w => w.Id == window.Id);
        if (_focused?.Id == window.Id) _focused = LeavesEmpty ? null : Open.FirstOrDefault(w => !w.Minimized);
        Shade++;
    }

    /// <summary>Whether nothing comes to the front as the window there goes.</summary>
    public bool LeavesEmpty { get; set; }

    /// <summary>What a program makes of the area its window is given: a least size, or another size on another monitor.</summary>
    public Func<Area, Area> Takes { get; set; } = area => area;

    /// <summary>How a window that is minimized or maximized stood before.</summary>
    private readonly Dictionary<nint, WindowInfo> _before = [];

    public void Stand(WindowInfo window, Standing how)
    {
        Did($"{how} {window.Title}".ToLowerInvariant());
        var now = Open.First(w => w.Id == window.Id);
        if (how == Standing.Restored)
        {
            Change(_before.Remove(window.Id, out var was) ? was : now);
            if (Open.First(w => w.Id == window.Id) is { Maximized: true } still) _before[window.Id] = still with { Maximized = false, Bounds = Own(still) };
            return;
        }

        if (how == Standing.Minimized && now.KeepsSize)
        {
            // A dialog, which goes with the window it belongs to.
            Open.RemoveAll(w => w.Id == window.Id);
            _focused = null;
            Shade++;
            return;
        }

        _before[window.Id] = now;
        var on = Screens.First(m => m.Bounds.Contains(now.Bounds.X + now.Bounds.Width / 2, now.Bounds.Y + now.Bounds.Height / 2));
        Change(how == Standing.Minimized ? now with { Minimized = true } : now with { Maximized = true, Bounds = on.Room });
        if (how == Standing.Minimized && _focused?.Id == window.Id) _focused = LeavesEmpty ? null : Open.FirstOrDefault(w => !w.Minimized);
    }

    private static Area Own(WindowInfo window) => window.Bounds with { Width = 400, Height = 200 };

    public void Put(WindowInfo window, Area area)
    {
        Did($"put {window.Title} {area.X},{area.Y} {area.Width}x{area.Height}");
        Change(Open.First(w => w.Id == window.Id) with { Bounds = Takes(area) });
    }

    private void Change(WindowInfo to)
    {
        Open[Open.FindIndex(w => w.Id == to.Id)] = to;
        if (_focused?.Id == to.Id) _focused = to;
        Shade++;
    }

    IReadOnlyList<string> IPrograms.Names() => [.. Installed.Keys];

    bool IPrograms.Open(string program)
    {
        Did($"open {program}");
        if (!Installed.TryGetValue(program, out var window)) return false;
        if (Slow) return true;
        Open.Insert(0, window);
        if (!Behind) _focused = window;
        Shade++;
        return true;
    }

    /// <summary>Whether a program that starts has yet to show its window.</summary>
    public bool Slow { get; set; }

    /// <summary>Whether a program that starts leaves the keyboard where it is.</summary>
    public bool Behind { get; set; }

    public bool OpenPath(string path)
    {
        Did($"path {path}");
        return true;
    }

    /// <summary>Whether something opens web addresses.</summary>
    public bool Browses { get; set; } = true;

    public bool OpenAddress(Uri address)
    {
        Did($"address {address}");
        return Browses;
    }

    private (int X, int Y) _pointer;
    private (Scroller Of, DateTimeOffset At)? _turned;

    public TimeProvider? Clock { get; init; }

    /// <summary>What scrolls on this desktop, and is drawn; the wheel turns the innermost one under the pointer.</summary>
    public List<Scroller> Scrollers { get; } = [];

    public IReadOnlyList<ScrollPart> Scrolling(WindowInfo window) =>
        [.. Scrollers.Where(s => s.Told).Select(s => new ScrollPart(s.Name, s.Area, s.Total <= s.Area.Height ? 0 : 100.0 * s.Top / (s.Total - s.Area.Height), Math.Min(100, 100.0 * s.Area.Height / s.Total)))];

    public void MoveTo(int x, int y)
    {
        Did($"move {x},{y}");
        _pointer = (x, y);
        _turned = null;
    }

    public void Click(MouseButton button, int count) => Did($"click {button} x{count}");

    public void Button(MouseButton button, bool down)
    {
        Did($"{button} {(down ? "down" : "up")}");
        lock (_gate) _ = down ? _held.Add(button.ToString()) : _held.Remove(button.ToString());
    }

    public void Wheel(int notches)
    {
        Did($"wheel {notches}");
        // As a browser does: turns that follow at once are of what the first was of, whatever has come under the pointer.
        var now = Clock?.GetUtcNow() ?? default;
        var turns = _turned is { } last && now - last.At < TimeSpan.FromMilliseconds(100) ? last.Of
            : Scrollers.Where(s => s.Area.Contains(_pointer.X, _pointer.Y)).MinBy(s => (long)s.Area.Width * s.Area.Height);
        _turned = turns is null ? null : (turns, now);
        if (turns is { Stuck: false } under)
        {
            under.Top = Math.Clamp(under.Top - notches * under.Notch, 0, Math.Max(0, under.Total - under.Area.Height));
            under.Total += under.Loads;
        }
    }

    public bool HasKey(string key) => key.Length == 1 || key is "left" or "right" or "ctrl" or "shift" or "alt" or "enter" or "tab" or "escape" or "end" or "f4" or "delete" or "del";

    public void Key(string key, bool down)
    {
        lock (_gate)
            if (down ? !_held.Add(key) : !_held.Remove(key)) return;
        Did($"{key} {(down ? "down" : "up")}");
        if (key == "v" && down && Held.Contains("ctrl")) Board.Paste();
    }

    public void Type(Rune character) => Did($"type {character}");

    /// <summary>The keys the person holds, asked for each time.</summary>
    public Func<IReadOnlyList<string>> Holds { get; set; } = () => [];

    IReadOnlyList<string> IHands.Held() => Holds();

    /// <summary>How long nobody has touched the mouse or the keyboard, asked for each time.</summary>
    public Func<TimeSpan> Untouched { get; set; } = () => TimeSpan.FromHours(1);

    TimeSpan IHands.Still() => Untouched();

    public void ReleaseAll()
    {
        lock (_gate)
        {
            foreach (var held in _held.Order(StringComparer.Ordinal)) _log.Add($"release {held}");
            _held.Clear();
        }
    }
}

internal sealed class FakeBubble : IBubble
{
    public void Records(bool on)
    {
    }

    private readonly Lock _gate = new();
    private MonitorInfo? _on;
    public MonitorInfo? On { get { lock (_gate) return _on; } }
    public void Show(MonitorInfo monitor) { lock (_gate) _on = monitor; }
    public void Hide() { lock (_gate) _on = null; }
}

/// <summary>Writes down, in words, what the person is shown of a capture.</summary>
internal sealed class FakeOutline : IOutline, ICaptureTalk
{
    private readonly Lock _gate = new();
    private readonly List<string> _log = [];

    public IReadOnlyList<string> Log { get { lock (_gate) return [.. _log]; } }

    public List<CaptureTold> Told { get; } = [];

    /// <summary>Called as the recording begins.</summary>
    public Action? OnRecords { get; set; }

    public (byte R, byte G, byte B)? Accent => (1, 2, 3);

    private void Did(string what) { lock (_gate) _log.Add(what); }

    public Task OpenAsync(Area area, MonitorInfo on, (byte R, byte G, byte B) accent, CancellationToken cancellationToken)
    {
        Did($"open {area.X},{area.Y} {area.Width}x{area.Height} on {on.Number}");
        return Task.CompletedTask;
    }

    public void Records() { Did("red"); OnRecords?.Invoke(); }
    public void Follow(Area area) => Did($"follow {area.X},{area.Y}");
    public void Close(bool atOnce = false) => Did(atOnce ? "gone" : "fade");
    public void Tell(CaptureTold told) { lock (_gate) Told.Add(told); Did(told.Kind); }
    public void Dispose() { }
}

/// <summary>A harness that hears a halt when the test says.</summary>
internal sealed class FakeHarness : IHarnessLink
{
    private int _halts;
    public Func<int, bool> Hears { get; set; } = _ => true;
    public int Halts => Volatile.Read(ref _halts);
    public Task<bool> HaltAsync(CancellationToken cancellationToken) => Task.FromResult(Hears(Interlocked.Increment(ref _halts)));
}

/// <summary>The agent's hands on a fake desktop, with the stop heard.</summary>
internal sealed class Bench : IDisposable
{
    /// <param name="without">Takes parts away that a desktop may lack.</param>
    public Bench(OffLimits? offLimits = null, Func<Platform, Platform>? without = null)
    {
        Desktop = new FakeDesktop { Clock = Clock };
        Stop = new EmergencyStop(Clock, Desktop.ReleaseAll) { Heard = true };
        Work = new Work(Harness, Bubble, Clock);
        Stop.Pulled += Work.Stopped;
        Hands = new Operator((without ?? (all => all))(Desktop.Whole), Stop, Work, offLimits ?? OffLimits.Read(AppContext.BaseDirectory, "none"), new DesktopSettings(), Pages, Clock,
            new CaptureParts(Seen, _ => Task.FromResult<ICaptureTalk>(Seen), Path.Combine(Saved, "Pictures"), Path.Combine(Saved, "Videos")), Clipboard = new ClipboardHistory(Path.Combine(Saved, "clipboard"), Clock));
    }

    /// <summary>What the person sees of a capture, and where its files go.</summary>
    public FakeOutline Seen { get; } = new();

    /// <summary>The assistant's own clipboard.</summary>
    public ClipboardHistory Clipboard { get; }

    public string Saved { get; } = Path.Combine(Path.GetTempPath(), "captures-" + Guid.NewGuid().ToString("N"));

    public JumpingClock Clock { get; } = new();
    public FakeDesktop Desktop { get; }
    public PageSignals Pages { get; } = new();
    public FakeHarness Harness { get; } = new();
    public FakeBubble Bubble { get; } = new();
    public EmergencyStop Stop { get; }
    public Work Work { get; }
    public Operator Hands { get; }

    /// <summary>A call of a turn the person starts now.</summary>
    public CallMeta Ask(string turn = "t1", bool attended = true)
    {
        Clock.Advance(TimeSpan.FromSeconds(1));
        return new CallMeta { ConversationId = "c1", TurnId = turn, CallId = "k", Attended = attended, TurnStartedAt = Clock.GetUtcNow() };
    }

    /// <summary>The model reads what it was given before it goes on.</summary>
    public void Reads() => Clock.Advance(TimeSpan.FromSeconds(1));

    /// <summary>A turn that has looked at the screen, and so may point at it.</summary>
    public async Task<CallMeta> LookedAsync()
    {
        var call = Ask();
        (await Hands.LookAsync(call, default)).Pictures.Should().ContainSingle();
        Reads();
        return call;
    }

    public void Dispose()
    {
        Hands.Dispose();
        if (Directory.Exists(Saved))
            Directory.Delete(Saved, recursive: true);
    }
}
