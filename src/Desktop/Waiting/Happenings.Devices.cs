using System.Globalization;
using System.Text.RegularExpressions;

using TheKrystalShip.Agent.Contracts;
using TheKrystalShip.Desktop.Screen;

namespace TheKrystalShip.Desktop.Waiting;

/// <summary>Files, drives, headsets, the battery, the internet and the printer.</summary>
public sealed partial class Happenings
{
    /// <summary>A file that stays as it is for so long, and that nobody writes, is there whole.</summary>
    internal static readonly TimeSpan Whole = TimeSpan.FromSeconds(2);

    /// <summary>Files that are there are told of after so long, though another is still coming.</summary>
    internal static readonly TimeSpan Together = TimeSpan.FromSeconds(10);

    /// <summary>What a system does with a drive that was plugged in is done in so long, or it leaves it to the person.</summary>
    internal static readonly TimeSpan Opens = TimeSpan.FromSeconds(6);

    /// <summary>A printer that does not go on for so long waits for somebody.</summary>
    internal static readonly TimeSpan Halted = TimeSpan.FromSeconds(20);

    // The internet was not there as it began to be waited for.
    private const string Out = "out";

    // What was already told in a folder, for the next wait there: a file that came in between is not lost.
    private readonly Dictionary<string, HashSet<string>> _told = new(StringComparer.Ordinal);

    // The target of the wait that follows this one, where each time is asked for.
    private static string Following(Wait wait) => wait.What switch
    {
        NewFile => wait.Target,
        // It has to be left before it is reached again.
        BatteryReaches => wait.Target.TrimStart('~').Insert(0, "~"),
        _ => "",
    };

    // ---- files --------------------------------------------------------------------------------

    /// <summary>What comes into one folder. The system says when to look; a folder of another computer is looked at now and then.</summary>
    private sealed class Coming : IDisposable
    {
        private static readonly TimeSpan Anyway = TimeSpan.FromSeconds(10);
        private readonly FileSystemWatcher? _watch;
        private volatile bool _stirred = true;
        private DateTimeOffset _looked;

        public Coming(string folder)
        {
            try
            {
                _watch = new FileSystemWatcher(folder) { NotifyFilter = NotifyFilters.FileName };
                _watch.Created += (_, _) => _stirred = true;
                _watch.Renamed += (_, _) => _stirred = true;
                _watch.Deleted += (_, _) => _stirred = true;
                _watch.Error += (_, _) => _stirred = true;
                _watch.EnableRaisingEvents = true;
            }
            catch (Exception ex) when (ex is IOException or ArgumentException)
            {
                // The system watches no more folders, or not this one.
                _watch?.Dispose();
                _watch = null;
            }
        }

        /// <summary>Those that count as there, with when they were last seen.</summary>
        public Dictionary<string, DateTimeOffset>? Known { get; set; }

        /// <summary>The new ones, with how they were and since when they are so.</summary>
        public Dictionary<string, (long Size, DateTime Changed, DateTimeOffset Since)> New { get; } = new(StringComparer.Ordinal);

        public bool Due(DateTimeOffset now)
        {
            if (!_stirred && New.Count == 0 && now - _looked < Anyway)
                return false;
            _stirred = false;
            _looked = now;
            return true;
        }

        public void Dispose() => _watch?.Dispose();
    }

    private static readonly string[] Unfinished = [".crdownload", ".part", ".opdownload", ".partial", ".filepart", ".tmp", ".temp"];

    private static bool IsUnfinished(FileInfo file) => Unfinished.Contains(file.Extension, StringComparer.OrdinalIgnoreCase);

    private static string FolderName(Wait wait) => Cut(Path.GetFileName(wait.Target) is { Length: > 0 } name ? name : wait.Target);

    private string NoFolder(string said) =>
        $"{(said.Length == 0 ? "Which folder is meant has to stand in name." : $"No folder is called \"{ComputerState.Plain(said)}\".")} The person's folders are: {string.Join("; ", signs.Folders!.Theirs().Select(f => $"{f.Name} ({ComputerState.Plain(f.Path)})"))}. Call this again with the full path of the folder in name, or ask the person which folder they mean.";

    private void CheckFiles(Wait wait)
    {
        var now = clock.GetUtcNow();
        var coming = wait.Files ??= new Coming(wait.Target);
        if (!coming.Due(now))
            return;
        List<FileInfo> all;
        try
        {
            all = [.. new DirectoryInfo(wait.Target).EnumerateFiles("*", new EnumerationOptions { AttributesToSkip = FileAttributes.Hidden | FileAttributes.System, IgnoreInaccessible = true }).Where(f => !f.Name.StartsWith('.') && !f.Name.StartsWith("~$", StringComparison.Ordinal))];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            wait.Detail = "The folder is not there now";
            return;
        }

        var loads = all.Exists(IsUnfinished);
        all.RemoveAll(IsUnfinished);
        if (coming.Known is null)
        {
            // What was being written as the person asked is new to them.
            var recent = all.Where(f => wait.Since - Later(f) < TimeSpan.FromHours(1)).Select(f => f.FullName).ToList();
            var written = signs.Folders!.Written(recent);
            var told = _told.GetValueOrDefault(wait.Target);
            coming.Known = all.Where(f => told is not null ? told.Contains(f.Name) : f.CreationTimeUtc < wait.Since.UtcDateTime && !written.Contains(f.FullName)).ToDictionary(f => f.Name, _ => now, StringComparer.Ordinal);
            _told.Remove(wait.Target);
        }

        foreach (var file in all.Where(f => coming.Known.ContainsKey(f.Name)))
            coming.Known[file.Name] = now;
        // A program that saves a file may take it away and put it back.
        foreach (var gone in coming.Known.Where(k => now - k.Value > Settled + Pace).Select(k => k.Key).ToList())
            coming.Known.Remove(gone);
        var fresh = all.FindAll(f => !coming.Known.ContainsKey(f.Name));
        foreach (var gone in coming.New.Keys.Where(n => fresh.TrueForAll(f => f.Name != n)).ToList())
            coming.New.Remove(gone);
        foreach (var file in fresh)
            if (!coming.New.TryGetValue(file.Name, out var was) || was.Size != file.Length || was.Changed != file.LastWriteTimeUtc)
                coming.New[file.Name] = (file.Length, file.LastWriteTimeUtc, now);

        // A browser puts an empty file where the download will be.
        var resting = fresh.FindAll(f => now - coming.New[f.Name].Since >= Whole && !(f.Length == 0 && loads));
        var held = signs.Folders!.Written([.. resting.Select(f => f.FullName)]);
        var there = resting.FindAll(f => !held.Contains(f.FullName));
        if (there.Count == 0 || (there.Count < fresh.Count && there.TrueForAll(f => now - coming.New[f.Name].Since < Together)))
        {
            wait.Detail = fresh.Count > 0 ? $"{Cut(fresh[0].Name)} is coming" : "Nothing yet";
            return;
        }

        there.Sort((a, b) => Later(a).CompareTo(Later(b)));
        var last = there[^1];
        wait.Came = (there.Count == 1 ? $"New file in {FolderName(wait)}" : $"{there.Count} new files in {FolderName(wait)}",
            there.Count == 1 ? Cut(last.Name) : there.Count == 2 ? $"{Cut(there[0].Name)} and {Cut(last.Name)}" : $"{Cut(last.Name)} and {there.Count - 1} more", ProgressStates.Over);
        wait.Place = last.FullName;
        const int most = 10;
        wait.More = $" {(there.Count == 1 ? "The path of the file is" : "The paths of the files are")} {string.Join(" ; ", there.Take(most).Select(f => ComputerState.Plain(f.FullName)))}{(there.Count > most ? $" and {there.Count - most} more in the same folder" : "")}.";
        _told[wait.Target] = [.. coming.Known.Keys, .. there.Select(f => f.Name)];
        coming.Dispose();

        static DateTime Later(FileInfo file) => file.CreationTimeUtc > file.LastWriteTimeUtc ? file.CreationTimeUtc : file.LastWriteTimeUtc;
    }

    // ---- what is plugged in ------------------------------------------------------------------------

    private sealed class Arrivals
    {
        public Dictionary<string, DateTimeOffset>? Known { get; set; }
        public Dictionary<string, DateTimeOffset> New { get; } = new(StringComparer.Ordinal);
    }

    // Those that were not there before, once each is there for a moment. One that goes and comes back at once, as a headset does that a call takes over, was never away.
    private List<(Plugged Thing, TimeSpan There)> Arrived(Wait wait, IReadOnlyList<Plugged> all)
    {
        var now = clock.GetUtcNow();
        var seen = wait.Arrivals ??= new Arrivals();
        seen.Known ??= all.ToDictionary(p => p.Id, _ => now, StringComparer.Ordinal);
        foreach (var gone in seen.Known.Where(k => now - k.Value > Settled + Pace && all.All(p => p.Id != k.Key)).Select(k => k.Key).ToList())
            seen.Known.Remove(gone);
        foreach (var gone in seen.New.Keys.Where(id => all.All(p => p.Id != id)).ToList())
            seen.New.Remove(gone);
        foreach (var thing in all)
            if (seen.Known.ContainsKey(thing.Id))
                seen.Known[thing.Id] = now;
            else
                seen.New.TryAdd(thing.Id, now);
        return [.. all.Where(p => seen.New.ContainsKey(p.Id)).Select(p => (p, now - seen.New[p.Id])).Where(p => p.Item2 >= Pace)];
    }

    private void CheckDrive(Wait wait)
    {
        var all = signs.Drives!();
        var come = Arrived(wait, all);
        // The system may still be opening it.
        if (come.Count > 0 && (come.TrueForAll(c => c.Thing.Place is not null) || come.Exists(c => c.There >= Opens)))
        {
            var drive = (come.Find(c => c.Thing.Place is not null) is { Thing: { } open } ? open : null) ?? come[0].Thing;
            wait.Came = ("A USB drive was plugged in", string.Join(", ", come.Select(c => Cut(c.Thing.Name))), ProgressStates.Over);
            wait.Place = drive.Place;
            wait.More = drive.Place is { } place ? $" Its files are in {ComputerState.Plain(place)}." : " The system has not opened it. It may be locked or not formatted, or it is opened once somebody clicks it in the file manager.";
            return;
        }

        wait.Detail = come.Count > 0 ? "Being opened" : all.FirstOrDefault(p => p.Certain && wait.Arrivals!.Known!.ContainsKey(p.Id)) is not { } there ? "None plugged in" : $"{Cut(there.Name)} is plugged in already, and the next one is waited for";
    }

    private void CheckHeadset(Wait wait)
    {
        var all = signs.Headsets!();
        if (Arrived(wait, all) is [var come, ..] some)
        {
            wait.Came = ("A headset was connected", Cut((some.Find(c => c.Thing.Certain) is { Thing: { } certain } ? certain : come.Thing).Name), ProgressStates.Over);
            return;
        }

        wait.Detail = all.FirstOrDefault(p => p.Certain && wait.Arrivals!.Known!.ContainsKey(p.Id)) is { } there ? $"{Cut(there.Name)} is connected already, and the next one is waited for" : "None plugged in";
    }

    // ---- the battery -------------------------------------------------------------------------------

    // Which way it goes is decided as the person asks: "+80" is reached from below, "-20" from above.
    private static string Goal(string said, Power now)
    {
        if (Unplugged().IsMatch(said))
            return "unplugged";
        var number = Number().Match(said) is { Success: true } match ? int.Parse(match.Value, CultureInfo.InvariantCulture) : Words("full", "charged") ? 100 : Words("low", "empty") ? 20 : -1;
        if (number is < 0 or > 100)
        {
            if (Words("charger", "plugged", "outlet", "mains", "power"))
                return "plugged";
            number = now.Outlet ? 100 : 20;
        }

        return now.Percent <= number ? $"+{number}" : $"-{number}";

        bool Words(params string[] any) => any.Any(w => said.Contains(w, StringComparison.OrdinalIgnoreCase));
    }

    [GeneratedRegex(@"\d{1,3}")] private static partial Regex Number();
    [GeneratedRegex(@"\b(unplug|disconnect|pulled|remove|power (is |goes |went )?(out|gone))", RegexOptions.IgnoreCase)] private static partial Regex Unplugged();

    private static string GoalName(string goal) => goal.TrimStart('~') switch
    {
        "plugged" => "The charger is plugged in",
        "unplugged" => "The charger is unplugged",
        "+100" => "The battery is full",
        var number => $"Battery at {number[1..]}%",
    };

    private void CheckBattery(Wait wait)
    {
        if (signs.Power!() is not { } now)
        {
            wait.Detail = "The battery says nothing now";
            return;
        }

        var goal = wait.Target.TrimStart('~');
        var reached = goal switch
        {
            "plugged" => now.Outlet,
            "unplugged" => !now.Outlet,
            "+100" => now.Percent >= 100 || now.Full,
            _ when goal[0] == '+' => now.Percent >= int.Parse(goal[1..], CultureInfo.InvariantCulture),
            _ => now.Percent <= int.Parse(goal[1..], CultureInfo.InvariantCulture),
        };
        var fed = now.Charging ? "Charging" : now.Outlet ? "Plugged in, not charging" : "On battery";
        if (!reached)
            wait.Begun = true;
        else if (wait.Begun || !wait.Target.StartsWith('~'))
        {
            wait.Came = goal is "+100" or "plugged" or "unplugged" ? (GoalName(goal), $"{now.Percent}%", ProgressStates.Over) : ($"The battery is at {now.Percent}%", fed, ProgressStates.Over);
            return;
        }

        wait.Percent = goal.EndsWith("plugged", StringComparison.Ordinal) ? null : now.Percent;
        wait.Detail = $"{fed} · {now.Percent}%";
    }

    // ---- the internet -----------------------------------------------------------------------------

    private void CheckInternet(Wait wait)
    {
        var now = clock.GetUtcNow();
        var reach = signs.Internet!();
        if (reach != Reach.Internet)
        {
            wait.Left ??= now;
            wait.Odd = null;
            wait.Detail = reach == Reach.Local ? "Only the local network" : "Not connected";
            return;
        }

        if (wait.Left is null && wait.Target == Out)
            wait.Left = wait.Since;
        if (wait.Left is not { } left)
        {
            wait.Detail = "Connected now";
            return;
        }

        // It comes and goes as it comes back.
        wait.Odd ??= now;
        if (now - wait.Odd >= Settled)
            wait.Came = ("The internet is back", $"Gone for {Waiting.Said.Long(wait.Odd.Value - left)}", ProgressStates.Over);
        else
            wait.Detail = "Coming back";
    }

    // ---- printing ------------------------------------------------------------------------------------

    private static readonly HashSet<string> PrintFiller = new(StringComparer.OrdinalIgnoreCase) { "print", "printing", "printer", "printed", "printout", "document", "documents", "page", "pages", "paper", "file", "job" };

    private List<Printout> FindPrints(Wait wait)
    {
        var words = wait.Words.Where(w => !PrintFiller.Contains(w)).ToList();
        return [.. signs.Printing!.Now().Where(p => Waiting.Said.Has($"{p.Document} {p.Printer}", words))];
    }

    private string NoPrint(string said)
    {
        var all = signs.Printing!.Now();
        return all.Count == 0 ? "Nothing is being printed now, so there is no end to wait for. What was printed before has left this computer, and the printer has it."
            : $"No document that is being printed is called \"{ComputerState.Plain(said)}\". Being printed: {string.Join("; ", all.Take(10).Select(p => $"'{Cut(p.Document)}' on {Cut(p.Printer)}"))}. Call this again with one of these names, or without name for all of them.";
    }

    private void CheckPrinting(Wait wait)
    {
        var (now, all) = (clock.GetUtcNow(), signs.Printing!.Now());
        if (wait.Prints.Count == 0)
        {
            var asked = wait.Target.Split(',', StringSplitOptions.RemoveEmptyEntries);
            foreach (var one in asked.Length > 0 ? all.Where(p => asked.Contains(p.Id)) : FindPrints(wait))
                wait.Prints[one.Id] = one;
            if (wait.Prints.Count == 0 && asked.Length == 0)
            {
                wait.Detail = "Nothing is being printed now";
                return;
            }
        }

        var left = all.Where(p => wait.Prints.ContainsKey(p.Id)).ToList();
        if (left.Count == 0)
        {
            var ids = wait.Prints.Count > 0 ? wait.Prints.Keys.ToList() : [.. wait.Target.Split(',')];
            var name = wait.Prints.Values.FirstOrDefault() is { } first ? Cut(first.Document) + (wait.Prints.Count > 1 ? $" and {wait.Prints.Count - 1} more" : "") : "";
            wait.Stuck = false;
            wait.Came = ids.Exists(signs.Printing.Failed) ? ("Printing failed", name.Length > 0 ? $"{name}: cancelled or not printed" : "Cancelled or not printed", ProgressStates.Lost) : ("Printing ended", name, ProgressStates.Over);
            return;
        }

        var trouble = left.Select(p => p.Trouble).FirstOrDefault(t => t is not null);
        wait.Odd = trouble is null ? null : wait.Odd ?? now;
        wait.Stuck = wait.Odd is { } since && now - since >= Halted;
        wait.Detail = $"{left.Count} document{(left.Count == 1 ? "" : "s")} left{(trouble is null ? "" : $" · {trouble}")}";
    }
}
