using System.Globalization;

using TheKrystalShip.Agent.Contracts;
using TheKrystalShip.Agent.Mcp;
using TheKrystalShip.Desktop.Screen;

namespace TheKrystalShip.Desktop.Waiting;

/// <summary>
/// What happens on the computer by itself and is over in a moment: a program ends, a window opens or closes, one asks for attention, a video or a call ends, the person comes
/// back, a file or a device comes, the battery is full. The first call finds which thing is meant, and from then on it is known by an id that holds all that is needed to find it again.
/// </summary>
/// <remarks>It looks once a second while something is waited for, and at once where the system tells of it. With nothing to wait for it does nothing.</remarks>
/// <param name="still">How long nobody has used the mouse or the keyboard, the assistant among them.</param>
/// <param name="acted">When the assistant last did.</param>
public sealed partial class Happenings(IWindows windows, IMedia? media, Signs signs, Func<TimeSpan> still, Func<DateTimeOffset> acted, TimeProvider clock) : IDisposable
{
    public const string ProgramEnds = "program_ends", WindowOpens = "window_opens", WindowCloses = "window_closes", WantsAttention = "wants_attention", PlayingEnds = "playing_ends",
        CallBegins = "call_begins", CallEnds = "call_ends", PersonBack = "person_back",
        NewFile = "new_file", DriveConnected = "drive_connected", HeadsetConnected = "headset_connected", BatteryReaches = "battery_reaches", InternetBack = "internet_back", PrintingEnds = "printing_ends";

    /// <summary>Everything there is to wait for here, by the word the model has for it.</summary>
    public static readonly IReadOnlyList<string> Kinds = [ProgramEnds, WindowOpens, WindowCloses, WantsAttention, PlayingEnds, CallBegins, CallEnds, PersonBack, NewFile, DriveConnected, HeadsetConnected, BatteryReaches, InternetBack, PrintingEnds];

    private const char Between = '|';

    private static readonly TimeSpan Pace = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan Soon = TimeSpan.FromMilliseconds(60);

    /// <summary>One nobody asked for in so long is waited for no more: the harness asks every few seconds.</summary>
    internal static readonly TimeSpan Forgotten = TimeSpan.FromMinutes(3);

    /// <summary>Somebody who has touched nothing for so long is away.</summary>
    internal static readonly TimeSpan Away = TimeSpan.FromMinutes(1);

    /// <summary>A microphone that is free for so long is no longer in a call: programs let go of it for a moment as they change it.</summary>
    internal static readonly TimeSpan Free = TimeSpan.FromSeconds(10);

    /// <summary>One that is listened to for so long is.</summary>
    internal static readonly TimeSpan Speaks = TimeSpan.FromSeconds(3);

    /// <summary>What has gone or is called something else for so long has ended, and is not only being loaded.</summary>
    internal static readonly TimeSpan Settled = TimeSpan.FromSeconds(3);

    // A window that only just opened behind another one asks for attention by that alone.
    private static readonly TimeSpan JustOpened = TimeSpan.FromSeconds(3);

    // A program that ends so soon and leaves another one behind has only started it, as installers do.
    private static readonly TimeSpan HandsOver = TimeSpan.FromSeconds(15);

    // What a person says beside the name.
    private static readonly HashSet<string> Filler = new(StringComparer.OrdinalIgnoreCase)
    {
        "the", "a", "an", "my", "this", "that", "it", "its", "of", "in", "on", "to", "is", "window", "windows", "program", "app", "application", "terminal", "command", "process", "running", "current",
        "song", "video", "music", "track", "film", "movie", "playing", "call", "meeting", "microphone", "any", "something",
    };

    // What somebody has in a terminal, where they do not say its name.
    private static readonly HashSet<string> Work = new(StringComparer.OrdinalIgnoreCase)
        { "terminal", "command", "build", "building", "script", "test", "tests", "compile", "compiling", "compilation", "job", "process", "it", "this", "that" };

    // An installer is called so by people, and by its window or its file something else.
    private static readonly Dictionary<string, string[]> OtherWords = new(StringComparer.OrdinalIgnoreCase)
        { ["installer"] = ["setup", "install"], ["installation"] = ["setup", "install"], ["setup"] = ["install"], ["copying"] = ["copy", "complete"], ["copy"] = ["copying", "complete"] };

    private readonly Lock _gate = new();
    private readonly Dictionary<string, Wait> _waits = new(StringComparer.Ordinal);
    private readonly Dictionary<nint, DateTimeOffset> _opened = [];
    private ITimer? _timer;
    private bool _listens;

    /// <summary>Raised when something that is waited for has happened.</summary>
    public event Action? Stirred;

    /// <summary>One thing that is waited for.</summary>
    private sealed class Wait(string id, string what, string said, DateTimeOffset since, string target)
    {
        public string Id => id;
        public string What => what;
        public string Said => said;
        public DateTimeOffset Since => since;
        public string Target => target;
        public IReadOnlyList<string> Words { get; } = [.. Waiting.Said.Split(said).Where(w => !Filler.Contains(w))];
        public DateTimeOffset Asked { get; set; }

        // What it is of now, and what was so when it began.
        public WindowInfo? Window { get; set; }
        public Run? Run { get; set; }
        public IEnd? End { get; set; }
        public Run? Child { get; set; }
        public Playing? Item { get; set; }
        public DateTimeOffset? Odd { get; set; }
        public HashSet<nint>? Known { get; set; }
        public Dictionary<int, (Caller Who, DateTimeOffset At)> Callers { get; } = [];
        public Dictionary<int, DateTimeOffset> Quiet { get; } = [];
        public bool Begun { get; set; }
        public DateTimeOffset? Left { get; set; }
        public Coming? Files { get; set; }
        public Arrivals? Arrivals { get; set; }
        public Dictionary<string, Printout> Prints { get; } = [];

        public string Detail { get; set; } = "Nothing yet";
        public int? Percent { get; set; }

        /// <summary>It does not go on by itself, as a printer without paper.</summary>
        public bool Stuck { get; set; }

        /// <summary>Where what came is, and what only the assistant is told of it.</summary>
        public string? Place { get; set; }
        public string More { get; set; } = "";

        /// <summary>What came of it, once it has happened.</summary>
        public (string Name, string Detail, string State)? Came { get; set; }
    }

    /// <summary>The word for what the model wrote; null for none of these.</summary>
    public static string? KindOf(string? what)
    {
        var word = what?.Trim().ToLowerInvariant().Replace(' ', '_').Replace('-', '_') ?? "";
        return Kinds.FirstOrDefault(k => k == word) ?? Kinds.FirstOrDefault(k => word.Length > 3 && (word.StartsWith(k[..^1], StringComparison.Ordinal) || k.StartsWith(word, StringComparison.Ordinal)));
    }

    /// <summary>Whether a name is what one of these is kept by.</summary>
    public static bool Is(string? name) => name is not null && Kinds.Any(k => name.StartsWith(k + Between, StringComparison.Ordinal));

    /// <param name="what">One of <see cref="Kinds"/>.</param>
    /// <param name="name">As the person said it; null where they named nothing.</param>
    public ToolOutcome Look(string what, string? name)
    {
        var said = string.Join(' ', (name ?? "").Replace(Between, ' ').Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        said = Waiting.Said.WithoutWhatHappens(said) ?? said;
        // A folder's path is needed whole.
        if (said.Length > 80 && what != NewFile)
            said = said[..80];
        lock (_gate)
        {
            if (Cannot(what) is { } why)
                return ToolOutcome.Error(why);
            var now = clock.GetUtcNow();
            var wait = new Wait("", what, said, now, "");
            // Which one it is has to be known now, or it would be waited for in vain.
            var (target, missing) = what switch
            {
                ProgramEnds => FindRun(wait) is { } run ? (Of(run), null) : ("", NoRun(said)),
                WindowCloses => FindWindow(wait) is { } window ? (window.Id.ToString(CultureInfo.InvariantCulture), null) : ("", NoWindow(said)),
                PlayingEnds => FindItem(wait) is { } item ? (Of(item), null) : ("", $"Nothing{(wait.Words.Count > 0 ? " of that name" : "")} plays on this computer now, so there is no end to wait for. {Playing.Told(media!.Now())}"),
                CallEnds => Now(wait).Count > 0 ? ("now", null) : ("", "No program listens to the microphone now, so there is no call whose end could be waited for. For the beginning of the next call use call_begins."),
                NewFile => signs.Folders!.Find(said) is { } folder ? (folder, null) : ("", NoFolder(said)),
                BatteryReaches => signs.Power!() is { } power ? (Goal(said, power), null) : ("", "This computer has no battery."),
                InternetBack => (signs.Internet!() == Reach.Internet ? "" : Out, null),
                PrintingEnds => FindPrints(wait) is { Count: > 0 } prints ? (string.Join(',', prints.Select(p => p.Id)), null) : ("", NoPrint(said)),
                _ => ("", (string?)null),
            };
            if (missing is not null)
                return ToolOutcome.Error(missing.TrimEnd());
            // The same asked for again is the same.
            var same = _waits.Values.FirstOrDefault(w => w.What == what && w.Said == said && w.Target == target && w.Came is null);
            return Told(same ?? Begin(new Wait(Named(what, now, target, said), what, said, now, target)));
        }
    }

    /// <summary>How one stands that was told before.</summary>
    public ToolOutcome Since(string id)
    {
        lock (_gate)
        {
            if (_waits.TryGetValue(id, out var known))
                return Told(known);
            // This program began after it was made, and finds it again.
            return id.Split(Between, 4) is [var what, var at, var target, var said] && long.TryParse(at, CultureInfo.InvariantCulture, out var since) && Cannot(what) is null
                ? Told(Begin(new Wait(id, what, said, DateTimeOffset.FromUnixTimeMilliseconds(since), target)))
                : ToolOutcome.Error("There is no such wait.");
        }
    }

    private string? Cannot(string what) => what switch
    {
        ProgramEnds when signs.Runs is null => "The end of a program cannot be told on this computer.",
        WantsAttention when signs.Attention is null => "Which window asks for attention cannot be told on this computer.",
        PlayingEnds when media is null => "What plays cannot be told on this computer.",
        CallBegins or CallEnds when signs.Calls is null => "Calls cannot be told on this computer.",
        NewFile when signs.Folders is null => "New files cannot be told on this computer.",
        DriveConnected when signs.Drives is null => "Drives cannot be told on this computer.",
        HeadsetConnected when signs.Headsets is null => "Headsets cannot be told on this computer.",
        BatteryReaches when signs.Power is null => "The battery cannot be told on this computer.",
        InternetBack when signs.Internet is null => "The internet connection cannot be told on this computer.",
        PrintingEnds when signs.Printing is null => "Printing cannot be told on this computer.",
        _ => null,
    };

    private static string Named(string what, DateTimeOffset since, string target, string said) => string.Join(Between, what, since.ToUnixTimeMilliseconds().ToString(CultureInfo.InvariantCulture), target, said);

    private Wait Begin(Wait wait)
    {
        _waits[wait.Id] = wait;
        if (!_listens)
        {
            _listens = true;
            if (windows.Signals is { } signals)
                signals.Told += Signalled;
            if (signs.Attention is { } attention)
                attention.Stirred += Hurry;
        }

        _timer ??= clock.CreateTimer(_ => Tick(), null, Pace, Pace);
        return wait;
    }

    // A window's own signals come by the dozen: they are looked at together.
    private void Signalled(nint window, WindowMoment moment)
    {
        if (moment is WindowMoment.Opened or WindowMoment.Closed or WindowMoment.Titled)
            Hurry();
    }

    private void Hurry() => _timer?.Change(Soon, Pace);

    private void Tick()
    {
        var came = false;
        // One look that takes longer than a second is not looked at twice.
        if (!_gate.TryEnter())
            return;
        try
        {
            var now = clock.GetUtcNow();
            foreach (var old in _waits.Values.Where(w => now - w.Asked > Forgotten).ToList())
            {
                old.End?.Dispose();
                old.Files?.Dispose();
                _waits.Remove(old.Id);
            }

            if (_waits.Count == 0)
            {
                _timer?.Dispose();
                _timer = null;
                _opened.Clear();
                return;
            }

            foreach (var wait in _waits.Values.Where(w => w.Came is null).ToList())
            {
                var stuck = wait.Stuck;
                Check(wait);
                came |= wait.Came is not null || (wait.Stuck && !stuck);
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or System.ComponentModel.Win32Exception)
        {
            // Something went away while it was looked at. It is looked at again in a second.
            Console.Error.WriteLine($"What is waited for could not be looked at: {ex.Message}");
        }
        finally
        {
            _gate.Exit();
        }

        if (came)
            Stirred?.Invoke();
    }

    private ToolOutcome Told(Wait wait)
    {
        wait.Asked = clock.GetUtcNow();
        if (wait.Came is null)
            Check(wait);
        var next = new Dictionary<string, string> { ["name"] = Named(wait.What, clock.GetUtcNow(), Following(wait), wait.Said) };
        var kind = wait.What switch
        {
            ProgramEnds => wait.Run?.InTerminal == true ? "command" : "program", WindowOpens or WindowCloses => "window", WantsAttention => "attention", PlayingEnds => "playing",
            PersonBack => "person", NewFile => "file", DriveConnected => "drive", HeadsetConnected => "headset", BatteryReaches => "battery", InternetBack => "internet", PrintingEnds => "printing", _ => "call",
        };
        return wait.Came is { } came
            ? ToolOutcome.Text($"{came.Name}{(came.Detail.Length > 0 ? $". {came.Detail}" : "")}.{wait.More}").WithProgress(new WatchedProgress { Name = came.Name, Kind = kind, Detail = came.Detail, State = came.State, Place = wait.Place, Next = next })
            : ToolOutcome.Text($"{Waits(wait)}: this has not happened yet. {wait.Detail}.").WithProgress(new WatchedProgress
            {
                Name = Waits(wait), Kind = kind, Detail = wait.Detail, Percent = wait.Percent, State = wait.Stuck ? ProgressStates.Still : ProgressStates.Going, Again = new() { ["name"] = wait.Id }, Next = next,
            });
    }

    // What is to happen, as the person reads it.
    private static string Waits(Wait wait) => wait.What switch
    {
        ProgramEnds => $"{Name(wait, "The program")} ends",
        WindowOpens => wait.Words.Count == 0 ? "A window opens" : $"{Name(wait, "A window")} opens",
        WindowCloses => $"{Name(wait, "The window")} closes",
        WantsAttention => wait.Words.Count == 0 ? "A window wants you" : $"{Name(wait, "A window")} wants you",
        PlayingEnds => $"{Name(wait, "What plays")} ends",
        CallBegins => wait.Words.Count == 0 ? "A call begins" : $"A call begins in {Name(wait, "")}",
        CallEnds => "The call ends",
        NewFile => $"New files in {FolderName(wait)}",
        DriveConnected => "A USB drive",
        HeadsetConnected => "A headset",
        BatteryReaches => GoalName(wait.Target),
        InternetBack => "The internet is back",
        PrintingEnds => "Printing ends",
        _ => "You are back",
    };

    // What the person called it, and where they named nothing what it is called itself.
    private static string Name(Wait wait, string otherwise) =>
        wait.What == PlayingEnds && wait.Item is { Title.Length: > 0 } item ? Cut(item.Title)
        : wait.Run is { InTerminal: true } run && !(wait.Words.Count > 0 && (wait.Words.All(Work.Contains) || Fits($"{run.Name} {run.Command}", wait.Words))) ? Command(run)
        : wait.Words.Count > 0 ? Waiting.Said.Capital(wait.Said)
        : wait.Window is { Title.Length: > 0 } window ? Cut(window.Title) : otherwise;

    private static string Cut(string text) => ComputerState.Plain(text).Trim() is var plain && plain.Length > 50 ? plain[..50] + "…" : plain;

    private void Check(Wait wait)
    {
        switch (wait.What)
        {
            case ProgramEnds: CheckProgram(wait); break;
            case WindowOpens: CheckOpening(wait); break;
            case WindowCloses: CheckClosing(wait); break;
            case WantsAttention: CheckAttention(wait); break;
            case PlayingEnds: CheckPlaying(wait); break;
            case CallBegins: CheckCallBegins(wait); break;
            case CallEnds: CheckCallEnds(wait); break;
            case PersonBack: CheckPerson(wait); break;
            case NewFile: CheckFiles(wait); break;
            case DriveConnected: CheckDrive(wait); break;
            case HeadsetConnected: CheckHeadset(wait); break;
            case BatteryReaches: CheckBattery(wait); break;
            case InternetBack: CheckInternet(wait); break;
            case PrintingEnds: CheckPrinting(wait); break;
        }
    }

    private static bool Fits(string text, IReadOnlyList<string> words) =>
        words.All(w => Waiting.Said.Has(text, [w]) || (OtherWords.TryGetValue(w, out var others) && others.Any(o => Waiting.Said.Has(text, [o]))));

    // ---- programs -----------------------------------------------------------------------------

    private static string Of(Run run) => $"{run.Id}-{run.Began}";

    // A command without its path and what follows its first words: "dotnet build".
    private static string Command(Run run)
    {
        var words = run.Command.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
        if (words.Count == 0)
            return ComputerState.Plain(run.Name);
        words[0] = run.Name;
        return Cut(string.Join(' ', words.TakeWhile((w, i) => i == 0 || (i < 3 && !w.StartsWith('-') && !w.Contains('/') && !w.Contains('\\')))));
    }

    private Run? FindRun(Wait wait)
    {
        var all = signs.Runs!.All();
        var commands = all.Where(r => r.InTerminal).OrderByDescending(r => r.Began).ToList();
        if (wait.Words.Count > 0)
        {
            if (commands.Find(r => Fits($"{r.Name} {r.Command}", wait.Words)) is { } command)
                return command;
            if (FindWindow(wait) is { Process: > 0 } window && all.FirstOrDefault(r => r.Id == window.Process) is { } its)
                return Within(its);
            var named = all.Where(r => !r.InTerminal && Fits(r.Name, wait.Words)).ToList();
            // Of a program with many processes the one that started the others is meant.
            if (named.Where(r => named.All(p => p.Id != r.Parent)).MinBy(r => r.Began) is { } first)
                return Within(first);
        }

        // Whoever names a terminal means what runs in it: that one ends, and the terminal stays.
        Run Within(Run run)
        {
            var by = all.ToDictionary(r => r.Id);
            return commands.Find(c =>
            {
                for (var (at, steps) = (c, 0); steps < 20 && by.TryGetValue(at.Parent, out var parent); at = parent, steps++)
                    if (parent.Id == run.Id)
                        return true;
                return false;
            }) ?? run;
        }

        // "The build", with one command in a terminal: that one.
        return commands.Count == 1 && (wait.Words.Count == 0 || wait.Words.All(Work.Contains)) ? commands[0]
            : wait.Words.Count == 0 && commands.Count == 0 && windows.Focused() is { Shell: false, Process: > 0 } front ? all.FirstOrDefault(r => r.Id == front.Process) : null;
    }

    private string NoRun(string said)
    {
        var commands = signs.Runs!.All().Where(r => r.InTerminal).Select(Command).Distinct().Take(8).ToList();
        var open = windows.All().Select(w => $"'{Cut(w.Title)}' ({w.Program})").Take(12).ToList();
        return $"No program that runs now is called \"{ComputerState.Plain(said)}\", so there is no end to wait for. {(commands.Count > 0 ? $"Running in a terminal: {string.Join("; ", commands)}. " : "")}{(open.Count > 0 ? $"Open windows: {string.Join("; ", open)}. " : "")}Call this again with one of these names, or ask the person which one they mean.";
    }

    private void CheckProgram(Wait wait)
    {
        var now = clock.GetUtcNow();
        if (wait.Run is null)
        {
            var all = signs.Runs!.All();
            // One of an earlier wait that is not there any more ended meanwhile. The next one of its name has yet to begin.
            wait.Run = wait.Target.Length > 0 ? all.FirstOrDefault(r => Of(r) == wait.Target) : FindRun(wait) is { } next && next.Began >= wait.Since.ToUnixTimeMilliseconds() ? next : null;
            if (wait.Run is null)
            {
                if (wait.Target.Length > 0)
                    wait.Came = ($"{Name(wait, "The program")} ended", "", ProgressStates.Over);
                else
                    wait.Detail = "Not running now";
                return;
            }

            wait.End = signs.Runs.Follow(wait.Run, Hurry);
        }

        var run = wait.Run;
        var runs = TimeSpan.FromMilliseconds(Math.Max(0, now.ToUnixTimeMilliseconds() - run.Began));
        var over = wait.End?.Over ?? signs.Runs!.All().All(r => Of(r) != Of(run));
        if (!over)
        {
            if (runs < HandsOver && !run.InTerminal)
                wait.Child = signs.Runs!.All().Where(r => r.Parent == run.Id && r.Began >= run.Began).MaxBy(r => r.Began) ?? wait.Child;
            wait.Detail = $"{(run.InTerminal ? "Terminal" : signs.Runs!.Called(run))} · {Waiting.Said.Long(runs)}";
            return;
        }

        var code = wait.End?.Code;
        wait.End?.Dispose();
        wait.End = null;
        if (wait.Child is { } child && runs < HandsOver + Pace && signs.Runs!.All().Any(r => Of(r) == Of(child)))
        {
            (wait.Run, wait.Child, wait.End) = (child, null, signs.Runs.Follow(child, Hurry));
            return;
        }

        // Only what is given in a terminal says by its number whether it did what it was to do.
        wait.Came = run.InTerminal && code is not (null or 0)
            ? ($"{Name(wait, "The program")} ended with an error", $"Error code {code}, after {Waiting.Said.Long(runs)}", ProgressStates.Lost)
            : ($"{Name(wait, "The program")} ended", $"After {Waiting.Said.Long(runs)}", ProgressStates.Over);
    }

    // ---- windows ------------------------------------------------------------------------------

    private static bool IsOf(WindowInfo window, Wait wait) => !window.Shell && Fits($"{window.Title} {window.Program}", wait.Words);

    private WindowInfo? FindWindow(Wait wait) =>
        wait.Words.Count == 0 ? windows.Focused() is { Shell: false } front ? front : null : windows.All().FirstOrDefault(w => IsOf(w, wait));

    private string NoWindow(string said)
    {
        var open = windows.All().Select(w => $"'{Cut(w.Title)}' ({w.Program})").Take(15).ToList();
        return $"No open window is called \"{ComputerState.Plain(said)}\", so none can be waited for to close. {(open.Count > 0 ? $"Open windows: {string.Join("; ", open)}." : "No window is open.")} Call this again with one of these names, or ask the person which one they mean.";
    }

    private void CheckOpening(Wait wait)
    {
        var fitting = windows.All().Where(w => IsOf(w, wait)).ToList();
        // Those that are there as it begins are not what is waited for.
        wait.Known ??= [.. fitting.Select(w => w.Id)];
        if (fitting.Find(w => !wait.Known.Contains(w.Id)) is { } opened)
        {
            wait.Window = opened;
            wait.Came = ($"{Name(wait, "A window")} opened", Cut(opened.Title), ProgressStates.Over);
            return;
        }

        wait.Known.IntersectWith(fitting.Select(w => w.Id));
        wait.Detail = wait.Known.Count > 0 && wait.Words.Count > 0 ? "Open already, and the next one is waited for" : "Not open yet";
    }

    private void CheckClosing(Wait wait)
    {
        if (wait.Window is null)
        {
            wait.Window = wait.Target.Length > 0 ? windows.All().FirstOrDefault(w => w.Id.ToString(CultureInfo.InvariantCulture) == wait.Target) : FindNamed();
            if (wait.Window is null)
            {
                if (wait.Target.Length > 0)
                    wait.Came = ($"{Name(wait, "The window")} closed", "", ProgressStates.Over);
                else
                    wait.Detail = "Not open now";
                return;
            }
        }

        if (windows.All().FirstOrDefault(w => w.Id == wait.Window.Id) is { } there)
        {
            wait.Window = there;
            wait.Detail = wait.Words.Count > 0 && !there.Title.Equals(wait.Said, StringComparison.OrdinalIgnoreCase) ? $"Open now · {Cut(there.Title)}" : "Open now";
            return;
        }

        wait.Came = ($"{Name(wait, "The window")} closed", "", ProgressStates.Over);

        WindowInfo? FindNamed() => wait.Words.Count == 0 ? null : FindWindow(wait);
    }

    private void CheckAttention(Wait wait)
    {
        var (now, all, wanting) = (clock.GetUtcNow(), windows.All(), signs.Attention!.Now());
        // What was open when the first of these began was so for long enough.
        var first = _opened.Count == 0;
        foreach (var window in all)
            _opened.TryAdd(window.Id, first ? DateTimeOffset.MinValue : now);
        foreach (var gone in _opened.Keys.Where(id => all.All(w => w.Id != id)).ToList())
            _opened.Remove(gone);
        if (all.FirstOrDefault(w => wanting.TryGetValue(w.Id, out var at) && at >= wait.Since && at - _opened[w.Id] > JustOpened && IsOf(w, wait)) is { } asks)
        {
            wait.Window = asks;
            wait.Came = ($"{(wait.Words.Count > 0 ? Waiting.Said.Capital(wait.Said) : Cut(asks.Title))} wants you", wait.Words.Count > 0 ? Cut(asks.Title) : "", ProgressStates.Over);
            return;
        }

        wait.Detail = wait.Words.Count == 0 ? "Nothing yet"
            : all.FirstOrDefault(w => IsOf(w, wait)) is not { } its ? "Not open now"
            : windows.Focused()?.Id == its.Id ? "In front now" : "Open in the background";
    }

    // ---- music and videos -----------------------------------------------------------------------

    private static string Of(Playing item) => $"{item.Source}#{item.Number}";

    private Playing? FindItem(Wait wait) =>
        media!.Now().Where(p => wait.Words.Count == 0 || Fits($"{p.Title} {p.Artist} {p.Program}", wait.Words)).OrderByDescending(p => p.Plays).ThenByDescending(p => p.Meant).FirstOrDefault();

    private void CheckPlaying(Wait wait)
    {
        // How near its end what was paused stands there because it is over.
        var end = TimeSpan.FromSeconds(2);
        var now = clock.GetUtcNow();
        var all = media!.Now();
        if (wait.Item is null)
        {
            wait.Item = wait.Target.Length > 0 ? all.FirstOrDefault(p => Of(p) == wait.Target) : FindItem(wait) is { Plays: true } next ? next : null;
            if (wait.Item is null)
            {
                if (wait.Target.Length > 0)
                    wait.Came = ($"{Name(wait, "What played")} ended", "", ProgressStates.Over);
                else
                    wait.Detail = "Nothing plays now";
                return;
            }
        }

        var item = wait.Item;
        var there = all.FirstOrDefault(p => Of(p) == Of(item));
        if (there is not null && there.Title == item.Title)
        {
            wait.Odd = null;
            wait.Item = item = there;
            if (there is { Plays: false, Length: { } whole, Position: { } at } && whole - at < end)
            {
                Ended();
                return;
            }

            var left = there is { Length: { } length, Position: { } position } && length > position ? length - position : (TimeSpan?)null;
            wait.Percent = left is null ? null : (int)Math.Clamp(there.Position!.Value * 100 / there.Length!.Value, 0, 99);
            wait.Detail = $"{there.Program} · {(!there.Plays ? "Paused" : left is { } rest ? $"{Waiting.Said.Long(rest)} left" : "Playing")}";
            return;
        }

        // It has gone, or its program plays the next one. A page that is loaded anew is without a name for a moment.
        wait.Odd ??= now;
        if (now - wait.Odd >= Settled)
            Ended();

        void Ended() => wait.Came = ($"{Name(wait, "What played")} ended", there is not null && there.Title.Length > 0 && there.Title != item.Title ? $"{item.Program} plays {Cut(there.Title)} now" : item.Program, ProgressStates.Over);
    }

    // ---- calls ----------------------------------------------------------------------------------

    // Those who listen now, of the program that was named where one of them is of it.
    private List<Caller> Now(Wait wait)
    {
        var all = signs.Calls!.Now();
        return wait.Words.Count == 0 ? [.. all] : [.. all.Where(c => Fits(c.Program, wait.Words))];
    }

    private void CheckCallBegins(Wait wait)
    {
        var (now, all) = (clock.GetUtcNow(), Now(wait));
        wait.Known ??= [.. all.Select(c => (nint)c.Process)];
        wait.Known.IntersectWith(all.Select(c => (nint)c.Process));
        foreach (var gone in wait.Callers.Keys.Where(p => all.All(c => c.Process != p)).ToList())
            wait.Callers.Remove(gone);
        foreach (var caller in all.Where(c => !wait.Known.Contains(c.Process)))
        {
            wait.Callers.TryAdd(caller.Process, (caller, now));
            if (now - wait.Callers[caller.Process].At >= Speaks)
            {
                wait.Came = ("A call began", caller.Program, ProgressStates.Over);
                return;
            }
        }

        wait.Detail = "Nothing yet";
    }

    private void CheckCallEnds(Wait wait)
    {
        var (now, all) = (clock.GetUtcNow(), Now(wait));
        if (!wait.Begun)
        {
            foreach (var caller in all)
                wait.Callers[caller.Process] = (caller, now);
            wait.Begun = all.Count > 0 || wait.Target.Length > 0;
            wait.Detail = "No call now";
            if (!wait.Begun)
                return;
        }

        // With several that listen it is not known which one the call is in: it is the one that ends.
        foreach (var (process, (caller, _)) in wait.Callers)
        {
            if (all.Any(c => c.Process == process))
            {
                wait.Quiet.Remove(process);
                continue;
            }

            wait.Quiet.TryAdd(process, now);
            if (now - wait.Quiet[process] < Free)
                continue;
            wait.Came = ("The call ended", caller.Program, ProgressStates.Over);
            return;
        }

        if (wait.Callers.Count == 0)
            wait.Came = ("The call ended", "", ProgressStates.Over);
        else
            wait.Detail = $"{string.Join(", ", wait.Callers.Values.Select(c => c.Who.Program).Distinct())} · Going on";
    }

    // ---- the person -----------------------------------------------------------------------------

    private void CheckPerson(Wait wait)
    {
        var now = clock.GetUtcNow();
        var last = now - still();
        // What the assistant does with the mouse is nobody's coming back.
        var theirs = last > acted() + TimeSpan.FromMilliseconds(300);
        // The system counts the stillness anew each time it is asked, and never quite the same.
        if (wait.Left is { } left && theirs && last > left + Pace)
        {
            wait.Came = ("You are back", $"Away for {Waiting.Said.Long(last - left)}", ProgressStates.Over);
            return;
        }

        if (wait.Left is null && now - last >= Away)
            wait.Left = last;
        wait.Detail = wait.Left is null ? "Here now" : "Away now";
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _timer?.Dispose();
            _timer = null;
            foreach (var wait in _waits.Values)
            {
                wait.End?.Dispose();
                wait.Files?.Dispose();
            }

            _waits.Clear();
            if (_listens && windows.Signals is { } signals)
                signals.Told -= Signalled;
        }

        signs.Attention?.Dispose();
    }
}
