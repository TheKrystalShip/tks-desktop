using System.Globalization;
using System.Text.RegularExpressions;

using TheKrystalShip.Agent.Contracts;

namespace TheKrystalShip.Desktop.Waiting;

/// <summary>
/// The games Steam downloads, by its own file for each (<c>appmanifest_*.acf</c>, in every library). Its state turns to installed once the game can be played. How
/// much has come does not stand there before the end, so that is what the folder it is put together in takes on the disk. The system tells when Steam writes such a file.
/// </summary>
/// <param name="roots">Where Steam may be.</param>
/// <param name="taken">How many bytes a file takes on the disk: Steam makes some as long as they will be before anything is in them.</param>
internal sealed partial class SteamGames(IReadOnlyList<string> roots, Func<string, long> taken) : IGoingOn, IDisposable
{
    private const string Prefix = "steam:";

    // Steam's own states of a game, added up. It documents them nowhere; those two were read while one was downloaded.
    private const int Installed = 4, Begun = 1024, Unfinished = 2 | 256 | 512 | Begun;

    private sealed record Game(string Id, string Name, int State, long Whole, string Library);

    public IReadOnlyList<Going> Now() => [.. Games().Where(g => (g.State & Installed) == 0 || (g.State & Begun) != 0).Select(Of)];

    public Going? Of(string id)
    {
        if (!id.StartsWith(Prefix, StringComparison.Ordinal))
            return null;
        return Games().FirstOrDefault(g => Prefix + g.Id == id) is { } game
            ? _last[id] = Of(game)
            : _last.TryGetValue(id, out var last) ? last with { State = ProgressStates.Lost } : null;
    }

    private readonly Dictionary<string, Going> _last = new(StringComparer.Ordinal);
    private readonly Dictionary<string, FileSystemWatcher> _watches = new(StringComparer.Ordinal);

    public event Action? Stirred;

    private void Watch(string games)
    {
        if (_watches.ContainsKey(games))
            return;
        var watch = _watches[games] = new FileSystemWatcher(games, "appmanifest_*.acf") { NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite, IncludeSubdirectories = false };
        watch.Changed += (_, _) => Stirred?.Invoke();
        watch.Renamed += (_, _) => Stirred?.Invoke();
        watch.Deleted += (_, _) => Stirred?.Invoke();
        watch.EnableRaisingEvents = true;
    }

    public void Dispose()
    {
        foreach (var watch in _watches.Values)
            watch.Dispose();
    }

    private Going Of(Game game)
    {
        var ready = (game.State & Installed) != 0 && (game.State & Unfinished) == 0;
        var one = new Going(
            Prefix + game.Id, game.Name, GoingKinds.Game, "Steam", ready ? game.Whole : Come(game), game.Whole > 0 ? game.Whole : null,
            ready ? ProgressStates.Over : ProgressStates.Going, ready ? "steam://rungameid/" + game.Id : null);
        return _last[one.Id] = one;
    }

    private long Come(Game game)
    {
        try
        {
            return new DirectoryInfo(Path.Combine(game.Library, "steamapps", "downloading", game.Id)).EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => taken(f.FullName));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // It has not begun, or Steam moves the files to their place just now.
            return _last.TryGetValue(Prefix + game.Id, out var last) ? last.Done : 0;
        }
    }

    private IEnumerable<Game> Games()
    {
        foreach (var library in Libraries())
        {
            string[] files;
            try
            {
                files = Directory.GetFiles(Path.Combine(library, "steamapps"), "appmanifest_*.acf");
                Watch(Path.Combine(library, "steamapps"));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            foreach (var file in files)
                if (Text(file) is { } text && Value(text, "appid") is { Length: > 0 } id && Value(text, "name") is { Length: > 0 } name)
                    yield return new Game(id, name, (int)Number(text, "StateFlags"), Number(text, "BytesToStage"), library);
        }
    }

    // Steam is on one disk and its libraries may be on others.
    private HashSet<string> Libraries()
    {
        var all = new HashSet<string>(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
        foreach (var root in roots)
        {
            all.Add(Path.TrimEndingDirectorySeparator(Path.GetFullPath(root)));
            if (Text(Path.Combine(root, "steamapps", "libraryfolders.vdf")) is { } text)
                foreach (Match path in Pair().Matches(text))
                    if (path.Groups[1].Value == "path")
                        all.Add(Path.TrimEndingDirectorySeparator(path.Groups[2].Value.Replace(@"\\", @"\", StringComparison.Ordinal)));
        }

        return all;
    }

    private static string? Text(string file)
    {
        try
        {
            using var reader = new StreamReader(new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete));
            return reader.ReadToEnd();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static string? Value(string text, string key) => Pair().Matches(text).FirstOrDefault(m => m.Groups[1].Value == key)?.Groups[2].Value;

    private static long Number(string text, string key) => long.TryParse(Value(text, key), CultureInfo.InvariantCulture, out var number) ? number : 0;

    [GeneratedRegex("\"([^\"]+)\"[ \\t]+\"([^\"]*)\"")]
    private static partial Regex Pair();
}
