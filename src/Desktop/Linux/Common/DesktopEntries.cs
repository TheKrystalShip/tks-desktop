using System.Diagnostics;
using System.Text;

using TheKrystalShip.Desktop.Screen;

namespace TheKrystalShip.Desktop.Linux.Common;

/// <summary>The programs of this computer's menu, from their desktop entries, and how one is started apart from this program.</summary>
internal static class DesktopEntries
{
    /// <summary>Every program the menus list: the person's own entry of a file name stands for the system's.</summary>
    public static IReadOnlyList<AppEntry> All(Func<string, string?> variable)
    {
        static string? Set(string? value) => string.IsNullOrEmpty(value) ? null : value;
        var home = Set(variable("XDG_DATA_HOME")) ?? Path.Combine(variable("HOME") ?? "/", ".local/share");
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var entries = new List<AppEntry>();
        foreach (var folder in (string[])[home, .. (Set(variable("XDG_DATA_DIRS")) ?? "/usr/local/share:/usr/share").Split(':')])
        {
            var applications = Path.Combine(folder, "applications");
            if (!Directory.Exists(applications))
                continue;
            foreach (var file in Directory.EnumerateFiles(applications, "*.desktop", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
                if (Path.GetRelativePath(applications, file).Replace('/', '-') is var id && seen.Add(id) && Read(File.ReadLines(file)) is { } entry)
                    entries.Add(entry with { Id = id });
        }

        return entries;
    }

    /// <summary>The program an entry's lines describe, or null when it is none a menu lists.</summary>
    internal static AppEntry? Read(IEnumerable<string> lines)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        var within = false;
        foreach (var line in lines)
        {
            if (line.StartsWith('['))
                within = line.Trim() == "[Desktop Entry]";
            else if (within && line.IndexOf('=') is var at and > 0)
                values.TryAdd(line[..at].Trim(), line[(at + 1)..].Trim());
        }

        bool Is(string key) => values.GetValueOrDefault(key) == "true";
        return values.GetValueOrDefault("Type") == "Application" && !Is("NoDisplay") && !Is("Hidden")
               && values.TryGetValue("Name", out var name) && values.TryGetValue("Exec", out var command) && Words(command) is { Length: > 0 } words
            ? new AppEntry(name, words, Is("Terminal"))
            {
                Kind = values.GetValueOrDefault("GenericName") ?? "",
                Shows = values.GetValueOrDefault("Categories")?.Split(';').Contains("FileManager") == true,
                Keywords = values.GetValueOrDefault("Keywords")?.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) ?? [],
            }
            : null;
    }

    // An entry's command: its quotes and escapes, with the places of the files it could be given left out.
    internal static string[] Words(string command)
    {
        var words = new List<string>();
        var word = new StringBuilder();
        bool quoted = false, any = false;
        for (var i = 0; i < command.Length; i++)
        {
            var c = command[i];
            if (c == '\\' && quoted && i + 1 < command.Length)
            {
                word.Append(command[++i]);
            }
            else if (c == '"')
            {
                (quoted, any) = (!quoted, true);
            }
            else if (c == '%' && !quoted && i + 1 < command.Length)
            {
                if (command[++i] == '%')
                    word.Append('%');
            }
            else if (c == ' ' && !quoted)
            {
                if (word.Length > 0 || any)
                    words.Add(word.ToString());
                word.Clear();
                any = false;
            }
            else
            {
                word.Append(c);
            }
        }

        if (word.Length > 0 || any)
            words.Add(word.ToString());
        return [.. words];
    }

    /// <summary>
    /// The program a person means: by its name, else by the sort of program it says it is, else by a word it goes by. A name
    /// with its sort in brackets, <c>Mousepad (Text Editor)</c>, as the list of programs writes it, is found by the name.
    /// </summary>
    /// <param name="usual">The entry of the program the person has chosen for a type of file or address; null when nobody says.</param>
    public static AppEntry? Find(string wanted, IReadOnlyList<AppEntry> entries, Func<string, string?>? usual = null) =>
        entries.FirstOrDefault(e => e.Name.Equals(wanted.Trim(), StringComparison.OrdinalIgnoreCase))
        ?? (usual is not null && TypeOf(wanted) is { } type ? type == Folders ? ForFolders(entries, usual) : entries.FirstOrDefault(e => e.Id == usual(type)) : null)
        ?? ByName(wanted, entries)
        ?? (wanted.TrimEnd().EndsWith(')') && wanted.LastIndexOf(" (", StringComparison.Ordinal) is var at and > 0 ? ByName(wanted[..at], entries) : null);

    /// <summary>What a folder is of, to the lists of what opens what.</summary>
    private const string Folders = "inode/directory";

    // What a person calls a program they have one of, by what it opens. Several may call themselves so, and the one they mean is the one they chose.
    private static string? TypeOf(string wanted) => wanted.Trim().ToLowerInvariant() switch
    {
        "text editor" or "editor" or "notepad" => "text/plain",
        "web browser" or "browser" or "internet" => "x-scheme-handler/https",
        "file manager" or "files" or "file explorer" or "explorer" => Folders,
        "image viewer" or "picture viewer" or "photo viewer" => "image/png",
        "video player" or "media player" => "video/mp4",
        "music player" => "audio/mpeg",
        "pdf viewer" or "document viewer" => "application/pdf",
        _ => null,
    };

    /// <summary>The program that shows folders: the one that was chosen, where it does that. Some computers give a folder to a terminal, which shows none.</summary>
    public static AppEntry? ForFolders(IReadOnlyList<AppEntry> entries, Func<string, string?> usual) =>
        entries.FirstOrDefault(e => e.Shows && !e.Terminal && e.Id == usual(Folders)) ?? entries.FirstOrDefault(e => e.Shows && !e.Terminal);

    private static AppEntry? ByName(string wanted, IReadOnlyList<AppEntry> entries) =>
        AppNames.Find(wanted, entries, e => e.Name)
        ?? AppNames.Find(wanted, entries, e => e.Kind)
        ?? entries.FirstOrDefault(e => e.Keywords.Contains(wanted.Trim(), StringComparer.OrdinalIgnoreCase));

    /// <summary>
    /// Starts a program in a session of its own, so it outlives this one, with nothing of this program's input and output:
    /// what it wrote there would reach the harness as a message.
    /// </summary>
    public static bool Start(IReadOnlyList<string> command)
    {
        var program = command[0];
        var there = program.Contains('/')
            ? File.Exists(program)
            : (Environment.GetEnvironmentVariable("PATH") ?? "").Split(':').Any(p => p.Length > 0 && File.Exists(Path.Combine(p, program)));
        if (!there)
            return false;
        var start = new ProcessStartInfo("setsid") { UseShellExecute = false };
        foreach (var argument in (string[])["--fork", "sh", "-c", "exec \"$@\" </dev/null >/dev/null 2>&1", "sh", .. command])
            start.ArgumentList.Add(argument);
        using var process = Process.Start(start)!;
        process.WaitForExit();
        return process.ExitCode == 0;
    }
}

/// <summary>A program of the menu: its name, what starts it, and whether it runs in a terminal.</summary>
internal sealed record AppEntry(string Name, string[] Command, bool Terminal)
{
    /// <summary>Its entry's file, by which the system's lists name it.</summary>
    public string Id { get; init; } = "";

    /// <summary>Whether it shows what is in folders.</summary>
    public bool Shows { get; init; }

    /// <summary>What sort of program it is, as "Text Editor".</summary>
    public string Kind { get; init; } = "";

    public string[] Keywords { get; init; } = [];
}
