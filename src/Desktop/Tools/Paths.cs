namespace TheKrystalShip.Desktop.Tools;

/// <summary>A folder or a document named by its whole path, which is opened as such and never run.</summary>
internal static class Paths
{
    // What starts something when it is opened: the programs the agent may start are open_app's, and off-limits.json's to say.
    private static readonly HashSet<string> Run = new(StringComparer.OrdinalIgnoreCase)
    {
        ".exe", ".com", ".bat", ".cmd", ".ps1", ".psm1", ".vbs", ".vbe", ".js", ".jse", ".wsf", ".wsh", ".hta", ".msi", ".msp", ".msc", ".scr", ".pif",
        ".cpl", ".reg", ".lnk", ".url", ".jar", ".sh", ".desktop", ".appimage", ".appref-ms", ".application", ".settingcontent-ms",
    };

    /// <summary>Whether this is a whole path, and not a name on the screen.</summary>
    public static bool Is(string text) => Path.IsPathFullyQualified(text.Trim());

    /// <summary>What a path names: a folder, or a file, whose ending may be left out as the system's own windows do. Null, and why, when there is none to open.</summary>
    public static (string? Path, string Why) Find(string text)
    {
        var path = text.Trim();
        if (Directory.Exists(path))
            return (path, "");
        if (!File.Exists(path))
        {
            var folder = Path.GetDirectoryName(path);
            var named = folder is null || !Directory.Exists(folder) ? [] : Directory.EnumerateFiles(folder)
                .Where(f => Path.GetFileNameWithoutExtension(f).Equals(Path.GetFileName(path), StringComparison.OrdinalIgnoreCase)).Take(2).ToList();
            if (named.Count != 1)
                return (null, named.Count == 0 ? $"There is no '{path}'." : $"More than one file is called '{path}'. Name one with its ending.");
            path = named[0];
        }

        return Run.Contains(Path.GetExtension(path)) || Path.GetExtension(path).Length == 0
            ? (null, $"'{path}' is a program or no document, and only folders and documents are opened by their path. Start a program with open_app.")
            : (path, "");
    }
}
