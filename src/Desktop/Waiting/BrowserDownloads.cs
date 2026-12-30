using System.Text.RegularExpressions;

using TheKrystalShip.Agent.Contracts;

namespace TheKrystalShip.Desktop.Waiting;

/// <summary>
/// The downloads of the browsers, by the file a browser writes while one goes on. Firefox names it after the download. Edge and
/// Chrome may call it "Unconfirmed 351756.crdownload" to its end, so what it becomes is known by its being renamed. The system tells that as it happens
/// (<see cref="FileSystemWatcher"/>), which is also what ends a wait for it.
/// </summary>
/// <param name="folders">Where they go.</param>
/// <param name="browsers">The browsers that are open, as a person knows them, of those that write files such as Chrome's.</param>
internal sealed partial class BrowserDownloads(Func<IReadOnlyList<string>> folders, Func<IReadOnlyList<string>> browsers, TimeProvider clock) : IGoingOn, IDisposable
{
    /// <summary>One that was written to no later than this ago goes on. A download that broke off leaves its file behind for good.</summary>
    private static readonly TimeSpan Fresh = TimeSpan.FromMinutes(15);

    /// <summary>One that was not written to for so long rests.</summary>
    private static readonly TimeSpan Resting = TimeSpan.FromMinutes(1);

    private static readonly string[] Unfinished = [".crdownload", ".part", ".opdownload"];

    private readonly Lock _gate = new();
    private readonly Dictionary<string, string> _became = new(Paths);
    private readonly Dictionary<string, Going> _seen = new(Paths);
    // Those whose file was gone at the last look, with nothing yet that says what became of it.
    private readonly HashSet<string> _gone = new(Paths);
    private readonly Dictionary<string, FileSystemWatcher> _watches = new(Paths);

    public event Action? Stirred;

    private static StringComparer Paths => OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    public IReadOnlyList<Going> Now()
    {
        lock (_gate)
        {
            var at = folders();
            foreach (var folder in at)
                Watch(folder);
            var now = clock.GetUtcNow().UtcDateTime;
            var found = new List<Going>();
            foreach (var file in at.SelectMany(Files))
                if (Read(file) is { } read && now - read.Written < Fresh)
                    found.Add((_seen[file] = Of(file, read.Length)) with { Rests = now - read.Written > Resting });
            return found;
        }
    }

    public Going? Of(string id)
    {
        lock (_gate)
        {
            if (!_seen.TryGetValue(id, out var last))
            {
                // This program starts anew with each model, and a wait of before goes on: its id is the file.
                if (!IsUnfinished(id) || Path.GetDirectoryName(id) is not { Length: > 0 } folder || !Directory.Exists(folder))
                    return null;
                Watch(folder);
                last = _seen[id] = Of(id, 0);
            }

            var file = id;
            for (var steps = 0; steps < 8 && !File.Exists(file) && _became.TryGetValue(file, out var next); steps++)
                file = next;
            if (IsUnfinished(file) && Read(file) is { } read)
            {
                _gone.Remove(id);
                return _seen[id] = Of(file, read.Length) with { Id = id };
            }

            // The name it was to have, for one whose renaming nobody told of.
            if (IsUnfinished(file) && NameOf(file) is { } name && Path.Combine(Path.GetDirectoryName(file)!, name) is var expected && Read(expected) is { } there && there.Length >= last.Done && there.Length > 0)
                file = expected;
            if (!IsUnfinished(file))
                return _seen[id] = last with { Name = Path.GetFileName(file), State = ProgressStates.Over, Place = file };
            // The file goes a moment before the word of it comes.
            return _gone.Add(id) ? last : _seen[id] = last with { State = ProgressStates.Lost };
        }
    }

    private Going Of(string file, long length)
    {
        var chrome = !file.EndsWith(".part", StringComparison.OrdinalIgnoreCase);
        var who = !chrome ? "Firefox" : browsers() is [var one] ? one : "the browser";
        return new Going(file, NameOf(file), GoingKinds.Download, who, length, null);
    }

    private static IEnumerable<string> Files(string folder)
    {
        try
        {
            return [.. Directory.EnumerateFiles(folder).Where(IsUnfinished)];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    private static bool IsUnfinished(string file) => Unfinished.Any(end => file.EndsWith(end, StringComparison.OrdinalIgnoreCase));

    /// <summary>What an unfinished file is to be called: <c>film.Xa3B9kLm.zip.part</c> and <c>film.zip.crdownload</c> are both film.zip. Null where its name does not say.</summary>
    internal static string? NameOf(string file)
    {
        var name = Path.GetFileNameWithoutExtension(file);
        if (Nameless().IsMatch(name))
            return null;
        return file.EndsWith(".part", StringComparison.OrdinalIgnoreCase) && Marked().Match(name) is { Success: true } marked ? marked.Groups["name"].Value + marked.Groups["end"].Value : name;
    }

    // The folder's own list says how long a file was when somebody last asked: Windows writes it there late. The open file knows.
    private static (long Length, DateTime Written)? Read(string file)
    {
        try
        {
            using var open = File.OpenHandle(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            return (RandomAccess.GetLength(open), File.GetLastWriteTimeUtc(open));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private void Watch(string folder)
    {
        if (_watches.ContainsKey(folder))
            return;
        var watch = _watches[folder] = new FileSystemWatcher(folder) { NotifyFilter = NotifyFilters.FileName, IncludeSubdirectories = false };
        watch.Renamed += (_, e) =>
        {
            if (!IsUnfinished(e.OldFullPath))
                return;
            lock (_gate)
                _became[e.OldFullPath] = e.FullPath;
            Stirred?.Invoke();
        };
        // Cancelled, or moved to another folder at its end.
        watch.Deleted += (_, e) =>
        {
            if (IsUnfinished(e.FullPath))
                Stirred?.Invoke();
        };
        watch.EnableRaisingEvents = true;
    }

    public void Dispose()
    {
        foreach (var watch in _watches.Values)
            watch.Dispose();
    }

    [GeneratedRegex(@"^Unconfirmed \d+$", RegexOptions.IgnoreCase)]
    private static partial Regex Nameless();

    [GeneratedRegex(@"^(?<name>.+)\.[\w-]{8}(?<end>(\.[^.]{1,10})?)$")]
    private static partial Regex Marked();
}
