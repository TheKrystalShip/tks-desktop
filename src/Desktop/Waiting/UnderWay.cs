using System.Globalization;

using TheKrystalShip.Agent.Contracts;
using TheKrystalShip.Agent.Mcp;
using TheKrystalShip.Desktop.Notices;
using TheKrystalShip.Desktop.Screen;

namespace TheKrystalShip.Desktop.Waiting;

/// <summary>Something that goes on by itself on the computer, as it is now.</summary>
/// <param name="Id">What it is known by for as long as it is asked for, however it is called meanwhile.</param>
/// <param name="Name">What a person knows it by; null while nothing says it.</param>
/// <param name="Kind">One of <see cref="GoingKinds"/>.</param>
/// <param name="Who">The program that does it.</param>
/// <param name="Done">How many bytes of it are there.</param>
/// <param name="Whole">How many there will be; null where nobody says.</param>
/// <param name="State">One of <see cref="ProgressStates"/>.</param>
/// <param name="Place">Where what came of it is: a path, or an address the system opens.</param>
/// <param name="Rests">Nothing has come for a while: it is paused, or it broke off and left its file behind.</param>
public sealed record Going(string Id, string? Name, string Kind, string Who, long Done, long? Whole, string State = ProgressStates.Going, string? Place = null, bool Rests = false);

public static class GoingKinds
{
    public const string Download = "download", Game = "game";
}

/// <summary>One sort of thing that goes on by itself. It looks when it is asked, and reads names and sizes, never what is in a file.</summary>
public interface IGoingOn
{
    /// <summary>What goes on now.</summary>
    IReadOnlyList<Going> Now();

    /// <summary>How one that was told before stands, also once it is over; null for an id that is none of its own.</summary>
    Going? Of(string id);

    /// <summary>Raised, on a thread of the system's, when one may be over: the system told of its file. Nothing is looked at before somebody asked.</summary>
    event Action? Stirred;
}

/// <summary>
/// What goes on by itself on the computer and how far it is, for the assistant that waits for it. The model names a thing as the person did, and which one
/// that is, is found here; from then on it is known by its id.
/// </summary>
/// <param name="happenings">What happens by itself and is over in a moment.</param>
/// <param name="messages">The notifications, which are waited for in the same way.</param>
public sealed class UnderWay(IReadOnlyList<IGoingOn> sorts, TimeProvider clock, Messages? messages = null, Happenings? happenings = null) : IDisposable
{
    /// <summary>How long something may stand still before that is told.</summary>
    public static readonly TimeSpan Still = TimeSpan.FromMinutes(10);

    // Between two ids in the name of several things. No file's name holds it.
    private const char Between = '\n';

    // What it says where it finds nothing.
    private string Sees => "Only the downloads of a browser and the games Steam downloads can be watched here." + (messages is { There: true } ? " For messages and notifications call it with what set to message." : "")
        + (happenings is not null ? $" For what else happens on the computer set what to one of these: {string.Join(", ", Happenings.Kinds)}." : "");

    // What a person says of a thing beside its name.
    private static readonly HashSet<string> Filler = new(StringComparer.OrdinalIgnoreCase)
        { "the", "a", "an", "my", "this", "that", "it", "file", "files", "of", "in", "to", "download", "downloads", "downloading", "game", "games", "steam", "browser", "install", "installing", "update" };

    private readonly Lock _gate = new();
    private readonly Dictionary<string, (long Done, DateTimeOffset At)> _moved = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _called = new(StringComparer.Ordinal);

    /// <summary>The notifications, where this system has them.</summary>
    public Messages? Messages => messages;

    /// <summary>Raised when something that was told may be over.</summary>
    public event Action? Stirred
    {
        add
        {
            foreach (var sort in sorts)
                sort.Stirred += value;
            if (messages is not null)
                messages.Stirred += value;
            if (happenings is not null)
                happenings.Stirred += value;
        }

        remove
        {
            foreach (var sort in sorts)
                sort.Stirred -= value;
            if (messages is not null)
                messages.Stirred -= value;
            if (happenings is not null)
                happenings.Stirred -= value;
        }
    }

    /// <summary>How the thing of a name is, or everything there is for none.</summary>
    /// <param name="what">What sort of thing, as the model names it; null for what is loaded.</param>
    public ToolOutcome Look(string? name, string? what = null)
    {
        if (messages is not null && (Messages.Is(name) || what?.Trim().StartsWith(Messages.Kind, StringComparison.OrdinalIgnoreCase) == true || what?.Contains("notification", StringComparison.OrdinalIgnoreCase) == true))
            return messages.Look(name);
        if (happenings is not null)
        {
            if (Happenings.Is(name))
                return happenings.Since(name!);
            if (Happenings.KindOf(what) is { } kind)
                return happenings.Look(kind, name);
        }

        lock (_gate)
        {
            if (name is not null && Known(name) is { } known)
                return Told(known);
            var now = sorts.SelectMany(s => s.Now()).ToList();
            if (now.Count == 0)
                return ToolOutcome.Error($"Nothing is being downloaded now. {Sees}");
            var meant = Meant(now, name?.Trim() ?? "");
            return meant.Count > 0 ? Told(meant) : ToolOutcome.Error($"There is no \"{ComputerState.Plain(name!)}\" under way. Under way now:\n{string.Join('\n', now.Select(g => "- " + Line(g)))}\n{Sees}");
        }
    }

    public void Dispose() => happenings?.Dispose();

    // The things of a name that this answered with before.
    private List<Going>? Known(string name)
    {
        var found = name.Split(Between).Select(id => sorts.Select(s => s.Of(id)).FirstOrDefault(g => g is not null)).ToList();
        return found.TrueForAll(g => g is not null) ? found!.ToList<Going>() : null;
    }

    private List<Going> Meant(List<Going> now, string name)
    {
        // "The Chrome download" says which program does it, and nothing of its name.
        var who = now.Select(g => g.Who).Distinct().Where(w => Words(name).Contains(Words(w)[^1], StringComparer.OrdinalIgnoreCase)).ToList();
        var words = Words(name).Where(w => !Filler.Contains(w) && !who.Exists(p => Words(p)[^1].Equals(w, StringComparison.OrdinalIgnoreCase))).ToList();
        if (words.Count == 0)
        {
            if (who.Count > 0)
                now = now.FindAll(g => who.Contains(g.Who));
            // "This download", "my game": every one of its sort, and with no word at all everything.
            var game = Words(name).Any(w => w.StartsWith("game", StringComparison.OrdinalIgnoreCase) || w.Equals("steam", StringComparison.OrdinalIgnoreCase));
            var download = !game && name.Contains("download", StringComparison.OrdinalIgnoreCase);
            return Moving([.. now.Where(g => game ? g.Kind == GoingKinds.Game : !download || g.Kind == GoingKinds.Download)]);
        }

        var named = now.Where(g => NameOf(g) is { } n && n.Equals(name, StringComparison.OrdinalIgnoreCase)).ToList();
        if (named.Count == 0)
            named = [.. now.Where(g => NameOf(g) is { } n && Words(n) is var its && words.TrueForAll(w => its.Any(i => i.StartsWith(w, StringComparison.OrdinalIgnoreCase))))];
        // A browser may keep the name to itself until the end: the one that has none is the one that is named.
        if (named.Count == 0 && Moving(now.FindAll(g => NameOf(g) is null)) is [var nameless])
        {
            _called[nameless.Id] = ComputerState.Plain(name);
            named = [nameless];
        }

        return Moving(named);
    }

    // Beside one that goes on, one that rests is not what is waited for.
    private static List<Going> Moving(List<Going> all) => all.Exists(g => !g.Rests) ? all.FindAll(g => !g.Rests) : all;

    private static List<string> Words(string text) => Said.Split(text);

    private string? NameOf(Going g) => g.Name ?? _called.GetValueOrDefault(g.Id);

    private ToolOutcome Told(List<Going> things)
    {
        var now = things.ConvertAll(Standing);
        var text = string.Join('\n', now.Select(Line));
        return ToolOutcome.Text(text).WithProgress(Together(now) with { Again = new() { ["name"] = string.Join(Between, now.Select(g => g.Id)) } });
    }

    // Whether it has stood still for too long, by what was seen of it before.
    private Going Standing(Going g)
    {
        if (g.State != ProgressStates.Going)
        {
            _moved.Remove(g.Id);
            return g;
        }

        var at = clock.GetUtcNow();
        if (!_moved.TryGetValue(g.Id, out var last) || last.Done != g.Done)
            _moved[g.Id] = last = (g.Done, at);
        return at - last.At >= Still ? g with { State = ProgressStates.Still } : g;
    }

    private WatchedProgress Together(List<Going> all)
    {
        if (all is [var one])
            return new WatchedProgress { Name = Name(one), Kind = one.Kind, Detail = Detail(one), Percent = Percent(one), State = one.State, Place = one.Place };
        var over = all.Count(g => ProgressStates.Ends(g.State));
        var known = all.TrueForAll(g => g.Whole is not null || ProgressStates.Ends(g.State));
        return new WatchedProgress
        {
            Name = all.TrueForAll(g => g.Kind == GoingKinds.Download) ? $"{all.Count} downloads" : all.TrueForAll(g => g.Kind == GoingKinds.Game) ? $"{all.Count} games" : $"{all.Count} things",
            Kind = all[0].Kind,
            Detail = $"{over} of {all.Count} finished",
            Percent = known ? all.Sum(g => ProgressStates.Ends(g.State) ? 100 : Percent(g)!.Value) / all.Count : null,
            State = over == all.Count ? all.Exists(g => g.State == ProgressStates.Lost) ? ProgressStates.Lost : ProgressStates.Over
                : all.Exists(g => g.State == ProgressStates.Going) ? ProgressStates.Going : ProgressStates.Still,
            Place = all.TrueForAll(g => g.Kind == GoingKinds.Download) ? all.Find(g => g.Place is not null)?.Place : null,
        };
    }

    // Never the whole before it is over: the last part of the work is not downloading.
    private static int? Percent(Going g) => g.State == ProgressStates.Over ? 100 : g.Whole is > 0 and var whole ? (int)Math.Clamp(g.Done * 100 / whole, 0, 99) : null;

    private string Name(Going g) => NameOf(g) is { } name ? ComputerState.Plain(name) : $"The download in {g.Who}";

    /// <summary>How it stands, for the person: a few words beside its name.</summary>
    private static string Detail(Going g) => (g.Kind, g.State) switch
    {
        (GoingKinds.Game, ProgressStates.Over) => "Ready to play",
        (_, ProgressStates.Over) => g.Place is { } place && Path.GetFileName(Path.GetDirectoryName(place)) is { Length: > 0 } folder ? $"Finished, in {folder}" : "Finished",
        (GoingKinds.Game, ProgressStates.Lost) => "No longer installed",
        (_, ProgressStates.Lost) => "Cancelled, or it failed",
        _ => $"{g.Who} · {Amount(g)}",
    };

    private static string Amount(Going g) => g.Whole is { } whole ? $"{Size(Math.Min(g.Done, whole), whole)} of {Size(whole, whole)} {Unit(whole)}" : $"{Size(g.Done, g.Done)} {Unit(g.Done)} so far";

    // The same, for the model.
    private string Line(Going g) => (g.Kind, g.State) switch
    {
        (GoingKinds.Game, ProgressStates.Over) => $"{Name(g)}: finished. The game is installed and ready to play.",
        (_, ProgressStates.Over) => $"{Name(g)}: finished downloading" + (g.Place is { } place ? $", into the folder {ComputerState.Plain(Path.GetFileName(Path.GetDirectoryName(place)) ?? "")}. To open the file, its path is {ComputerState.Plain(place)}" : "") + ".",
        (GoingKinds.Game, ProgressStates.Lost) => $"{Name(g)}: not finished. The game is no longer in Steam's library on this computer.",
        (_, ProgressStates.Lost) => $"{Name(g)}: not finished. The download was cancelled or failed, and there is no file.",
        (_, ProgressStates.Still) => $"{Name(g)}: not finished. {g.Who} has downloaded nothing more of it for {(int)Still.TotalMinutes} minutes, and stands at {Amount(g)}.",
        _ => $"{Name(g)}: {g.Who} is downloading it, {Amount(g)}{(Percent(g) is { } percent ? $", {percent}%" : "")}.",
    };

    private static string Unit(long of) => of < 1_000_000_000 ? "MB" : "GB";

    private static string Size(long bytes, long of) =>
        of < 1_000_000_000 ? Math.Max(bytes > 0 ? 1 : 0, bytes / 1_000_000).ToString(CultureInfo.InvariantCulture) : (bytes / 1e9).ToString("0.0", CultureInfo.InvariantCulture);
}
