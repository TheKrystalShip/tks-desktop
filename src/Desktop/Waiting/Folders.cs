namespace TheKrystalShip.Desktop.Waiting;

/// <summary>The person's folders, found by what they call them, and which files in one are still being written.</summary>
/// <param name="theirs">The folders every person has, by the names people have for them: Downloads, Documents, Pictures.</param>
/// <param name="roots">Where their other folders are looked for.</param>
/// <param name="written">Those of some files that a program is still writing.</param>
public sealed class Folders(Func<IReadOnlyList<(string Name, string Path)>> theirs, Func<IReadOnlyList<string>> roots, Func<IReadOnlyList<string>, IReadOnlyCollection<string>> written)
{
    // A home folder with more in it than this is not gone through whole.
    private const int Most = 6000, Deep = 5;

    private static readonly HashSet<string> Filler = new(StringComparer.OrdinalIgnoreCase)
        { "the", "a", "an", "my", "this", "that", "in", "into", "on", "of", "to", "from", "folder", "folders", "directory", "new", "file", "files", "any", "something" };

    /// <summary>The folders every person has that are there.</summary>
    public IReadOnlyList<(string Name, string Path)> Theirs() => [.. theirs().Where(f => f.Path.Length > 0 && Directory.Exists(f.Path))];

    /// <summary>The folder of a name, or of a full path; null for none.</summary>
    public string? Find(string said)
    {
        var path = said.Trim('"', '\'', ' ');
        if (path.StartsWith("~/", StringComparison.Ordinal))
            path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), path[2..]);
        if (Path.IsPathFullyQualified(path))
        {
            if (Directory.Exists(path))
                return Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
            // The model may have guessed where it is, and what it is called is the person's.
            said = Path.GetFileName(Path.TrimEndingDirectorySeparator(path));
        }

        var words = Said.Split(said).Where(w => !Filler.Contains(w)).ToList();
        if (words.Count == 0)
            return null;
        if (Theirs().Where(f => Said.Has(f.Name, words) || Said.Has(Path.GetFileName(f.Path), words)).Select(f => f.Path).FirstOrDefault() is { } known)
            return known;

        // The nearest first, and one that is called just so before one that only begins with it.
        string? near = null;
        var (seen, waiting) = (0, new Queue<(string Path, string Below, int Depth)>(Theirs().Select(f => (f.Path, f.Name, 1)).Concat(roots().Where(Directory.Exists).Select(r => (r, "", 0)))));
        var been = new HashSet<string>(StringComparer.Ordinal);
        while (waiting.TryDequeue(out var at) && seen < Most)
        {
            if (!been.Add(at.Path))
                continue;
            foreach (var folder in Within(at.Path))
            {
                seen++;
                var (name, below) = (Path.GetFileName(folder), $"{at.Below} {Path.GetFileName(folder)}");
                // "Scans on the desktop" names the folder it is in too.
                var its = Said.Split(name);
                if (its.Count > 0 && its.Count <= words.Count && its.All(i => words.Contains(i, StringComparer.OrdinalIgnoreCase)) && Said.Has(below, words))
                    return folder;
                if (near is null && Said.Has(below, words) && words.Any(w => Said.Has(name, [w])))
                    near = folder;
                if (at.Depth + 1 < Deep)
                    waiting.Enqueue((folder, below, at.Depth + 1));
            }
        }

        return near;
    }

    /// <summary>Those of some files that a program is still writing.</summary>
    public IReadOnlyCollection<string> Written(IReadOnlyList<string> files) => files.Count == 0 ? [] : written(files);

    // Without what is hidden, and without links, which may lead back.
    private static string[] Within(string folder)
    {
        try
        {
            return [.. new DirectoryInfo(folder).EnumerateDirectories("*", new EnumerationOptions { AttributesToSkip = FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint }).Select(d => d.FullName)];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }
}
