using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

using TheKrystalShip.Desktop.Screen;

namespace TheKrystalShip.Desktop.Clipboards;

[JsonConverter(typeof(JsonStringEnumConverter<EntryKind>))]
public enum EntryKind
{
    Text,
    Picture,
    Video,
    File,
}

/// <summary>One thing in the assistant's clipboard.</summary>
public sealed record ClipboardEntry
{
    /// <summary>What it is called by. No number is given twice.</summary>
    public int Number { get; init; }

    public EntryKind Kind { get; init; }

    public string? Text { get; init; }

    public IReadOnlyList<string> Files { get; init; } = [];

    /// <summary>Whether the files are moved where they are pasted.</summary>
    public bool Cut { get; init; }

    /// <summary>Whether it was taken of the screen.</summary>
    public bool Captured { get; init; }

    /// <summary>How long a video is.</summary>
    public double? Seconds { get; init; }

    /// <summary>The program it came from, and the title of its window; empty for a file named by its path.</summary>
    public string Program { get; init; } = "";

    public string Title { get; init; } = "";

    public DateTimeOffset At { get; init; }

    /// <summary>All its forms as its program gave them. Kept in memory alone, so that after a restart a text is pasted plain.</summary>
    [JsonIgnore]
    public ClipboardContent? Whole { get; init; }

    /// <summary>What it is, in a word or two.</summary>
    [JsonIgnore]
    public string Called => Kind switch
    {
        EntryKind.Text => "text",
        EntryKind.Picture => "picture",
        EntryKind.Video => "video",
        _ => Files.Count == 1 ? Directory.Exists(Files[0]) ? "folder" : "file" : $"{Files.Count} files",
    };

    /// <summary>What a file is, by its ending.</summary>
    public static EntryKind KindOf(string path) => Path.GetExtension(path).ToLowerInvariant() switch
    {
        ".png" or ".jpg" or ".jpeg" or ".bmp" => EntryKind.Picture,
        ".mp4" or ".gif" or ".mov" or ".mkv" or ".webm" or ".avi" => EntryKind.Video,
        _ => EntryKind.File,
    };
}

/// <summary>
/// The assistant's own clipboard: the last things the model selected, copied or captured, whatever conversation it was in. It stands in a folder of its
/// own and is there again after a restart. What a newer thing pushes out is erased.
/// </summary>
/// <param name="folder">Where it is kept. Nobody else writes there.</param>
public sealed class ClipboardHistory(string folder, TimeProvider clock)
{
    /// <summary>How many things it holds.</summary>
    public const int Most = 10;

    /// <summary>The longest text it holds: more would be cut, and a text that is not whole is worse than none.</summary>
    public const int MostText = 1_000_000;

    private const int LongestShown = 60, LongestTitle = 40;

    private readonly Lock _gate = new();
    private Kept? _kept;

    private string FileName => Path.Combine(folder, "clipboard.json");

    // The newest first.
    private Kept Now
    {
        get => _kept ??= Load();
        set
        {
            _kept = value;
            Save(value);
        }
    }

    /// <summary>Puts something in. What is in already keeps its number and is the newest again.</summary>
    /// <param name="grows">Whether it takes the place of the newest one, whose text is a part of it or the other way round: a selection that is made larger step by step.</param>
    public ClipboardEntry Add(ClipboardEntry entry, bool grows = false)
    {
        lock (_gate)
        {
            var now = Now;
            var same = now.Entries.FirstOrDefault(e => Same(e, entry))
                ?? (grows && now.Entries is [{ Text: { } last } newest, ..] && entry.Text is { } text && (text.Contains(last, StringComparison.Ordinal) || last.Contains(text, StringComparison.Ordinal)) ? newest : null);
            entry = entry with { Number = same?.Number ?? now.Next, At = clock.GetUtcNow(), Whole = entry.Whole ?? (same is not null && Same(same, entry) ? same.Whole : null) };
            List<ClipboardEntry> entries = [entry, .. now.Entries.Where(e => e.Number != entry.Number)];
            foreach (var old in entries.Skip(Most))
                Erase(old);
            Now = new Kept(same is null ? now.Next + 1 : now.Next, [.. entries.Take(Most)]);
            return entry;
        }
    }

    /// <summary>Keeps a picture that is in no file yet, and gives its path.</summary>
    public string Keep(Frame picture)
    {
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, $"picture {clock.GetLocalNow().ToString("yyyy-MM-dd HH.mm.ss.fff", CultureInfo.InvariantCulture)}.png");
        File.WriteAllBytes(path, picture.Png());
        return path;
    }

    public ClipboardEntry? Find(int number)
    {
        lock (_gate)
            return There().FirstOrDefault(e => e.Number == number);
    }

    /// <summary>What the person's own clipboard is called to the model, which pastes it by this name.</summary>
    public const string Persons = "person";

    /// <summary>What the model reads of it, the newest first and no longer than <paramref name="most"/> characters; empty when there is nothing to tell.</summary>
    /// <param name="persons">What sort of thing the person has copied themselves: that alone is told, and never what it says.</param>
    public string Told(int most = int.MaxValue, string? persons = null)
    {
        const string opens = "<clipboard>";
        var closes = (persons is null ? "" : $"\n{Persons} {persons} that the person copied themselves") + "\n</clipboard>";
        lock (_gate)
        {
            var text = new StringBuilder(opens);
            foreach (var line in There().Select(Line))
            {
                if (text.Length + line.Length + 1 + closes.Length > most)
                    break;
                text.Append('\n').Append(line);
            }

            return text.Length == opens.Length && persons is null ? "" : text.Append(closes).ToString();
        }
    }

    // A file may have been deleted or moved since.
    private IReadOnlyList<ClipboardEntry> There()
    {
        var now = Now;
        var there = now.Entries.Where(e => e.Files.Count == 0 || e.Files.Any(Exists)).ToList();
        if (there.Count < now.Entries.Count)
            Now = now with { Entries = there };
        return Now.Entries;
    }

    // A drive of another computer may take seconds to say that it is not there, and the list has no time for it.
    private static bool Exists(string path)
    {
        if (path.StartsWith(@"\\", StringComparison.Ordinal))
            return true;
        try
        {
            if (OperatingSystem.IsWindows() && Path.GetPathRoot(path) is { Length: > 0 } root && new DriveInfo(root).DriveType == DriveType.Network)
                return true;
        }
        catch (ArgumentException)
        {
        }

        return Path.Exists(path);
    }

    private static bool Same(ClipboardEntry a, ClipboardEntry b) =>
        a.Text is not null ? b.Text is not null && Alike(a.Text, b.Text)
        : b.Text is null && a.Cut == b.Cut && a.Files.SequenceEqual(b.Files, StringComparer.OrdinalIgnoreCase);

    // Whether two texts are one but for how they are spaced: a page that is selected and then copied breaks its lines otherwise.
    private static bool Alike(string a, string b)
    {
        var (i, j) = (0, 0);
        while (true)
        {
            while (i < a.Length && char.IsWhiteSpace(a[i])) i++;
            while (j < b.Length && char.IsWhiteSpace(b[j])) j++;
            if (i == a.Length || j == b.Length)
                return i == a.Length && j == b.Length;
            if (a[i++] != b[j++])
                return false;
        }
    }

    private string Line(ClipboardEntry entry)
    {
        var from = (entry.Program, entry.Title) switch
        {
            ("", "") => entry.Captured ? " captured" : "",
            ("", var title) => $" captured from {title}",
            (var program, var title) => $" {(entry.Captured ? "captured from" : "from")} '{Short(title, LongestTitle)}' ({program})",
        };
        var what = entry.Text is { } text
            ? $"{(text.Length > LongestShown ? $"{text.Length} characters: " : "")}\"{Short(text, LongestShown)}\""
            : string.Join(", ", entry.Files.Take(3).Select(f => Short(Path.GetFileName(Path.TrimEndingDirectorySeparator(f)), LongestShown)))
                + (entry.Files.Count > 3 ? $" and {entry.Files.Count - 3} more" : "")
                + (entry.Seconds is { } seconds ? $", {Math.Max(1, (int)Math.Round(seconds))} s" : "");
        return $"{entry.Number} {entry.Called}{from}, {Ago(clock.GetUtcNow() - entry.At)}: {what}";
    }

    private static string Short(string text, int most)
    {
        // Enough of it to be cut, and never a million characters gone through for a line.
        var line = ComputerState.Plain(string.Join(' ', (text.Length > most * 8 ? text[..(most * 8)] : text).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)));
        return line.Length > most ? line[..most].TrimEnd() + "…" : line;
    }

    private static string Ago(TimeSpan since) => since switch
    {
        { TotalMinutes: < 1 } => "just now",
        { TotalMinutes: < 2 } => "a minute ago",
        { TotalHours: < 1 } => $"{(int)since.TotalMinutes} minutes ago",
        { TotalHours: < 2 } => "an hour ago",
        { TotalDays: < 1 } => $"{(int)since.TotalHours} hours ago",
        { TotalDays: < 2 } => "a day ago",
        _ => $"{(int)since.TotalDays} days ago",
    };

    // ---- on the disk ---------------------------------------------------------------------------

    private Kept Load()
    {
        try
        {
            if (File.Exists(FileName) && JsonSerializer.Deserialize(File.ReadAllBytes(FileName), ClipboardJson.Default.Kept) is { Entries: not null } kept)
                return kept;
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"The assistant's clipboard could not be read from {FileName}, so it begins empty: {ex.Message}");
        }

        return new Kept(1, []);
    }

    // Whole or not at all. Without it the clipboard works on, until the next restart.
    private void Save(Kept kept)
    {
        try
        {
            Directory.CreateDirectory(folder);
            var next = FileName + ".new";
            File.WriteAllBytes(next, JsonSerializer.SerializeToUtf8Bytes(kept, ClipboardJson.Default.Kept));
            File.Move(next, FileName, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"The assistant's clipboard could not be kept in {FileName}: {ex.Message}");
        }
    }

    // The files that are its own go with their entry. The person's are left.
    private void Erase(ClipboardEntry entry)
    {
        foreach (var file in entry.Files.Where(f => Path.GetDirectoryName(f) == folder))
        {
            try
            {
                File.Delete(file);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Console.Error.WriteLine($"{file} could not be erased: {ex.Message}");
            }
        }
    }

    internal sealed record Kept(int Next, IReadOnlyList<ClipboardEntry> Entries);
}

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(ClipboardHistory.Kept))]
internal sealed partial class ClipboardJson : JsonSerializerContext;
