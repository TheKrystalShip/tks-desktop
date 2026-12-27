using System.Text.Json;
using System.Text.Json.Serialization;

using TheKrystalShip.Desktop.Screen;

namespace TheKrystalShip.Desktop.Tools;

/// <summary>What the file of things off limits holds; <c>off-limits.json</c> itself says what each part means.</summary>
public sealed record OffLimitsFile
{
    public IReadOnlyList<string> Tools { get; set; } = [];

    public IReadOnlyList<OffLimitsGroup> Programs { get; set; } = [];
}

/// <summary>Programs and windows off limits for one reason.</summary>
public sealed record OffLimitsGroup
{
    public required string Group { get; set; }

    public required string Reason { get; set; }

    public IReadOnlyList<string> Programs { get; set; } = [];

    public IReadOnlyList<string> Classes { get; set; } = [];

    public IReadOnlyList<string> Names { get; set; } = [];

    public string? Title { get; set; }
}

[JsonSourceGenerationOptions(
    JsonSerializerDefaults.Web, ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, RespectNullableAnnotations = true)]
[JsonSerializable(typeof(OffLimitsFile))]
internal sealed partial class OffLimitsJson : JsonSerializerContext;

/// <summary>The windows, programs and tools the agent does not use, and why, in the words the model reads.</summary>
/// <remarks>The list is a file, read once at the start; only the rule the emergency stop rests on is the code's own.</remarks>
public sealed class OffLimits(OffLimitsFile file)
{
    /// <summary>The file's name, beside the program and in the person's own folder of settings.</summary>
    public const string FileName = "off-limits.json";

    /// <summary>The tools the agent goes without.</summary>
    public IReadOnlyList<string> Tools => file.Tools;

    /// <summary>
    /// The list to go by: the person's own file when there is one, else the one that came with the program.
    /// </summary>
    /// <param name="program">The program's folder.</param>
    /// <param name="settings">The folder the person's programs keep their settings in.</param>
    /// <exception cref="FormatException">The file is not there or does not read; the message names it and says what is wrong.</exception>
    public static OffLimits Read(string program, string settings)
    {
        var own = Path.Combine(settings, "tks-desktop", FileName);
        var path = File.Exists(own) ? own : Path.Combine(program, FileName);
        try
        {
            using var stream = File.OpenRead(path);
            return new OffLimits(JsonSerializer.Deserialize(stream, OffLimitsJson.Default.OffLimitsFile) ?? throw new JsonException("it holds nothing"));
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            // With no list there is nothing to go by, and going by an empty one would allow what the person forbade.
            throw new FormatException($"The list of what is off limits could not be read from {path}: {ex.Message}");
        }
    }

    /// <summary>Why <paramref name="window"/> may not be used, or null when it may.</summary>
    public string? Reason(WindowInfo? window)
    {
        if (window is null)
            return null;
        if (window.Elevated)
            return $"'{ComputerState.Plain(window.Title)}' runs as administrator. The person's emergency stop cannot be heard while it is in front, so you may not use it. "
                   + "Tell the person, or switch to another window.";
        return file.Programs.FirstOrDefault(g => Holds(g, window)) is { } group ? Said(group, ComputerState.Plain(window.Title)) : null;
    }

    /// <summary>Why a program of this name may not be opened, or null when it may.</summary>
    public string? ReasonToOpen(string program)
    {
        var name = Path.GetFileNameWithoutExtension(program.Trim().Replace('\\', '/').Split('/')[^1]);
        // A group with a title is about a page: the browser that shows it may be opened.
        return file.Programs.FirstOrDefault(g => g.Title is null
                                                 && (Has(g.Programs, name) || g.Names.Any(n => name.Contains(n, StringComparison.OrdinalIgnoreCase)))) is { } group
            ? Said(group, program)
            : null;
    }

    private static string Said(OffLimitsGroup group, string name) => group.Reason.Replace("{name}", $"'{name}'", StringComparison.Ordinal);

    private static bool Has(IReadOnlyList<string> list, string name) => list.Contains(name, StringComparer.OrdinalIgnoreCase);

    private static bool Holds(OffLimitsGroup group, WindowInfo window) =>
        (Has(group.Programs, window.Program) || Has(group.Classes, window.Class)) && (group.Title is null || Shows(window.Title, group.Title));

    // A browser names its window after the page in front, "Assistant - Google Chrome"; an installed page has the page's title alone.
    private static bool Shows(string window, string page) =>
        window.StartsWith(page, StringComparison.OrdinalIgnoreCase)
        && (window.Length == page.Length || window.AsSpan(page.Length).TrimStart() is ['-' or '—' or '–', ..]);
}
