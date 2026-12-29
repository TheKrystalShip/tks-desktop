using System.Text.Json;
using System.Text.Json.Serialization;

namespace TheKrystalShip.Desktop.App;

/// <summary>What the harness answers of the person's folders (<c>GET /knowledge/files</c>).</summary>
/// <param name="Files">The files of them the index knows.</param>
/// <param name="WithText">Those whose text is in it; the others are found by their names.</param>
/// <param name="Waiting">Those of them that wait to be found by their meaning.</param>
/// <param name="WaitingPassages">The passages that wait, which the time of a run is counted in.</param>
/// <param name="Passages">All of them.</param>
public sealed record FoldersStanding(
    IReadOnlyList<FolderStanding> Folders, int Files = 0, int WithText = 0, int Waiting = 0, int WaitingPassages = 0, IReadOnlyList<UnreadStanding>? Unread = null, IndexStanding? Index = null, int Passages = 0);

/// <param name="Source">Its id with the harness.</param>
/// <param name="CloudOnly">Files that are only in a cloud, which are not indexed.</param>
/// <param name="Missing">It is not there now, as on a drive that was taken out.</param>
/// <param name="New">It was not read whole yet.</param>
/// <param name="Looked">How many files were looked at, while it is read.</param>
/// <param name="ToLook">Of how many.</param>
public sealed record FolderStanding(string Source, string Path, int Files = 0, int CloudOnly = 0, bool Missing = false, bool New = false, int? Looked = null, int? ToLook = null);

/// <param name="Why"><c>locked</c>, <c>damaged</c>, <c>large</c> or <c>refused</c>.</param>
public sealed record UnreadStanding(string Path, string Why);

/// <summary>The run that indexes everything that waits.</summary>
/// <param name="Of">The passages that waited as it began.</param>
/// <param name="Problem">Why it ended before the end; null when it did not, or was stopped.</param>
public sealed record IndexStanding(bool Running, int Of, int Done, double Seconds, string? Problem = null);

/// <summary>What the harness is asked for: a folder it is to search, or how near a passage has to come to stand beside a message.</summary>
public sealed record FolderAsked(string? Path = null, double? Floor = null);

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(FoldersStanding))]
[JsonSerializable(typeof(FolderAsked))]
public sealed partial class FoldersJson : JsonSerializerContext;

/// <summary>What the app does to index, beside what the harness says of it.</summary>
/// <param name="Running">It makes room, indexes, or puts everything back.</param>
/// <param name="Files">The files that waited as it began.</param>
/// <param name="Problem">Why the last run ended before its end, in words; null when it did not.</param>
public sealed record Indexing(bool Running = false, int Files = 0, string? Problem = null);

/// <summary>The page "Files" of the settings.</summary>
/// <param name="Folders">The folders the person gave.</param>
/// <param name="Near">The names of those most people keep things in that are not among them.</param>
/// <param name="Index">Null while there is no folder, and until the harness has answered.</param>
public sealed record FilesTold(IReadOnlyList<FolderTold> Folders, IReadOnlyList<string> Near, IndexTold? Index)
{
    // What an RTX 3060 did in a second with the model that is recommended, and what the processor beside it does in some 25.
    private const double CardSpeed = 59, Few = 50, ProcessorSpeed = Few / 25;

    // A larger model takes longer for each passage, by about as much as it is larger.
    private static double Lighter(long bytes) => bytes <= 0 ? 1 : Math.Min(1, (double)Catalog.Finding[0].File.Bytes / bytes);

    /// <summary>The most passages the harness gives their vectors by itself (<c>Harness:PersonFilesAtOnce</c>).</summary>
    public static int AtOnce(long bytes) => Math.Max(5, (int)(Few * Lighter(bytes)));

    /// <summary>The passages a second of the first estimate, before this card has run the model.</summary>
    public static double FirstSpeed(long bytes) => CardSpeed * Lighter(bytes);

    /// <summary>The same where there is no card.</summary>
    public static double FirstSpeedWithoutCard(long bytes) => ProcessorSpeed * Lighter(bytes);

    /// <param name="known">The folders most people keep things in, by the name they are called by.</param>
    /// <param name="bytes">The size of the model that finds them.</param>
    /// <param name="missing">The bytes still to be got before anything can be indexed: of the model, and of what runs it.</param>
    /// <param name="getting">How far that has come, in megabytes; null while it is not being got.</param>
    /// <param name="speed">The passages a second of the last run; null before the first with a card.</param>
    /// <param name="stops">The assistant answers nobody meanwhile.</param>
    public static FilesTold Of(
        FoldersStanding? standing, IReadOnlyList<(string Name, string Path)> known, Indexing run, long bytes, long missing, int? getting, double? speed, bool stops, double match = Selection.MatchAtFirst)
    {
        var folders = (standing?.Folders ?? []).Select(f => new FolderTold(
            f.Source, NameOf(f.Path, known), f.Path, f.Files, f.CloudOnly, f.Missing ? f.Path + " is not there now" : null)).ToList();
        var near = known.Where(k => !(standing?.Folders ?? []).Any(f => Within(k.Path, f.Path))).Select(k => k.Name).ToList();
        return new(folders, near, standing is null || folders.Count == 0 ? null : IndexOf(standing, run, bytes, missing, getting, speed ?? FirstSpeed(bytes), stops)
            with { Match = (int)Math.Round(match * 100), MatchAtFirst = (int)Math.Round(Selection.MatchAtFirst * 100) });
    }

    private static IndexTold IndexOf(FoldersStanding at, Indexing run, long bytes, long missing, int? getting, double speed, bool stops)
    {
        var (absent, download) = (missing > 0, (int)(missing / 1_000_000));
        // With a model that is not there yet nothing is indexed, whatever another one did.
        var (files, passages) = absent ? (at.WithText, at.Passages) : (at.Waiting, at.WaitingPassages);
        IReadOnlyList<UnreadTold> unread = [.. (at.Unread ?? []).Select(u => new UnreadTold(System.IO.Path.GetFileName(u.Path), Words(u)))];
        IndexTold State(string state, int files, int done = 0, int minutes = 0) => new(state, files, done, minutes, at.Files - at.WithText, unread);

        if (run.Running)
        {
            var (left, rate) = (at.WaitingPassages, at.Index is { Running: true, Done: > 0, Seconds: > 5 } now ? now.Done / now.Seconds : speed);
            return State("running", run.Files, Math.Clamp(run.Files - at.Waiting, 0, run.Files), Minutes(left, rate));
        }

        if (getting is { } got)
            return State("getting", files) with { Download = download, Got = got };
        // Only a folder's first reading is told: afterwards it is looked through at every change, for a moment.
        if (at.Folders.Where(f => f is { New: true, Missing: false }).ToList() is { Count: > 0 } reading)
            return State("reading", reading.Sum(f => f.ToLook ?? 0), reading.Sum(f => f.Looked ?? 0));
        if (files == 0)
            return State("done", at.WithText);
        if (passages <= AtOnce(bytes) && !absent)
            return State("few", files);
        return State("waiting", files, minutes: Minutes(passages, speed)) with { Download = download, Stops = stops, Problem = run.Problem };
    }

    private static int Minutes(int passages, double speed) => Math.Max(1, (int)Math.Ceiling(passages / Math.Max(1, speed) / 60));

    private static string Words(UnreadStanding unread) => unread.Why switch
    {
        "locked" => "Needs a password",
        "damaged" => "Damaged",
        // The index reads less of a plain text, which is all of it words.
        "large" => System.IO.Path.GetExtension(unread.Path).ToLowerInvariant() is ".pdf" or ".docx" or ".docm" or ".xlsx" or ".xlsm" or ".pptx" or ".pptm" or ".odt" or ".ods" or ".odp"
            ? "Larger than 64 MB" : "Larger than 4 MB",
        _ => "The system did not open it",
    };

    private static string NameOf(string path, IReadOnlyList<(string Name, string Path)> known) =>
        known.FirstOrDefault(k => Same(k.Path, path)).Name ?? (System.IO.Path.GetFileName(path.TrimEnd('\\', '/')) is { Length: > 0 } name ? name : path);

    private static bool Same(string a, string b) => string.Equals(a.TrimEnd('\\', '/'), b.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase);

    /// <summary>Whether a folder is another, or stands in it.</summary>
    public static bool Within(string path, string folder) =>
        Same(path, folder) || (path.StartsWith(folder.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase) && path[folder.TrimEnd('\\', '/').Length] is '\\' or '/');
}

/// <param name="Id">Its id with the harness.</param>
/// <param name="Online">Files that are only in OneDrive or its like, and are not indexed.</param>
public sealed record FolderTold(string Id, string Name, string Path, int Files, int Online, string? Problem);

/// <param name="State"><c>reading</c>, <c>waiting</c>, <c>getting</c>, <c>running</c>, <c>few</c> or <c>done</c>.</param>
/// <param name="Files">The files the state is about.</param>
/// <param name="Done">How many of them are done.</param>
/// <param name="Minutes">How long it takes, or still does.</param>
/// <param name="ByName">Files that are found by their names alone.</param>
/// <param name="Unread">Those of them whose text could not be read.</param>
/// <param name="Download">The megabytes to be got first; 0 for none.</param>
/// <param name="Got">How many of them came.</param>
/// <param name="Stops">The assistant answers nobody meanwhile.</param>
/// <param name="Problem">Why the last run ended before its end.</param>
/// <param name="Match">How near a file has to come to be shown to the assistant unasked, in percent.</param>
/// <param name="MatchAtFirst">What that is until the person sets it.</param>
public sealed record IndexTold(
    string State, int Files, int Done, int Minutes, int ByName, IReadOnlyList<UnreadTold> Unread, int Download = 0, int Got = 0, bool Stops = false, string? Problem = null,
    int Match = 0, int MatchAtFirst = 0);

public sealed record UnreadTold(string Name, string Why);
