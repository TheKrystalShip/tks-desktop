using System.Text.RegularExpressions;

namespace TheKrystalShip.Desktop.App;

/// <summary>A program of an agent's maker, as it was found on this computer.</summary>
/// <param name="File">Where it stands; null when it was not found.</param>
/// <param name="Version">What it says it is; null when it does not say.</param>
public sealed record Installed(string? File, Version? Version)
{
    public static Installed Not { get; } = new(null, null);

    /// <summary>For an agent without a program.</summary>
    public static Installed Needless { get; } = new(null, null);

    /// <summary>Why it cannot be used, as the person is told; null when it can, and when there is no program to need.</summary>
    public string? Problem(MakersProgram? program) =>
        program is null ? null : File is null ? "Not installed" : Version is { } version && version < program.Oldest ? $"Version {version} is too old, {program.Oldest} is needed" : null;

    /// <summary>Looks for it: where its installers put it, and then in the search path.</summary>
    /// <param name="expand">Puts the system's variables into a place.</param>
    /// <param name="path">The search path, as it is now: this process has the one from its start, and the program may have been installed since.</param>
    /// <param name="windows">Whether it is looked for as on Windows.</param>
    public static string? Find(MakersProgram program, Func<string, string> expand, string path, Predicate<string> exists, bool? windows = null)
    {
        var (between, within, ending) = windows ?? OnThis.Windows ? (';', '\\', ".exe") : (':', '/', "");
        var folders = path.Split(between, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (var place in program.Places.Select(expand).Concat(folders.Select(d => $"{expand(d).TrimEnd(within)}{within}{program.Name}{ending}")))
            if (!place.Contains('%') && exists(place))
                return place;
        return null;
    }

    /// <summary>The address in a line a program writes, where it begins as it has to; null where there is none.</summary>
    public static string? PageIn(string line, string begins)
    {
        var at = line.IndexOf(begins, StringComparison.Ordinal);
        return at < 0 ? null : Regex.Match(line[at..], @"^[A-Za-z0-9:/?&=._%~+-]+").Value;
    }

    /// <summary>The version in what a program writes of itself: <c>2.1.316 (Claude Code)</c>, <c>codex-cli 0.180.0</c>.</summary>
    public static Version? VersionIn(string said) => Regex.Match(said, @"\d+\.\d+\.\d+") is { Success: true } found ? new Version(found.Value) : null;
}
