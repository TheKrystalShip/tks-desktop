using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace TheKrystalShip.Desktop.Waiting;

/// <summary>
/// The folders the browsers put downloads in: the person's Downloads folder, and those they chose in a browser, by the browser's own settings. A browser that asks each
/// time where a file goes keeps the last answer there too.
/// </summary>
/// <param name="downloads">The person's Downloads folder.</param>
/// <param name="chromes">Where the browsers made of Chrome's parts keep their profiles, each a folder in it.</param>
/// <param name="firefoxes">Where Firefox does.</param>
internal sealed partial class BrowserFolders(string downloads, IReadOnlyList<string> chromes, IReadOnlyList<string> firefoxes)
{
    public IReadOnlyList<string> All()
    {
        var found = new HashSet<string>(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
        foreach (var folder in new[] { downloads }.Concat(Files(chromes, "Preferences").SelectMany(OfChrome)).Concat(Files(firefoxes, "prefs.js").SelectMany(OfFirefox)))
            if (Path.IsPathFullyQualified(folder) && Directory.Exists(folder))
                found.Add(Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)));
        return [.. found];
    }

    private static IEnumerable<string> Files(IReadOnlyList<string> roots, string name)
    {
        foreach (var root in roots.Where(Directory.Exists))
        {
            string[] profiles;
            try
            {
                profiles = Directory.GetDirectories(root);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            foreach (var file in profiles.Select(p => Path.Combine(p, name)).Where(File.Exists))
                yield return file;
        }
    }

    private static IEnumerable<string> OfChrome(string file)
    {
        try
        {
            using var open = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var told = JsonSerializer.Deserialize(open, ChromeJson.Default.ChromePreferences);
            return new[] { told?.Download?.Folder, told?.SaveFile?.Folder }.OfType<string>();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            // It is being written, and is read again at the next look.
            return [];
        }
    }

    private static IEnumerable<string> OfFirefox(string file)
    {
        try
        {
            return [.. File.ReadLines(file).Select(l => Folder().Match(l)).Where(m => m.Success).Select(m => m.Groups["path"].Value.Replace(@"\\", @"\", StringComparison.Ordinal))];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    [GeneratedRegex("""^user_pref\("browser\.download\.(dir|lastDir)", "(?<path>.+)"\);""")]
    private static partial Regex Folder();
}

/// <summary>Of Chrome's settings, where files go.</summary>
internal sealed record ChromePreferences(ChromeFolder? Download = null, [property: JsonPropertyName("savefile")] ChromeFolder? SaveFile = null);

internal sealed record ChromeFolder([property: JsonPropertyName("default_directory")] string? Folder = null);

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(ChromePreferences))]
internal sealed partial class ChromeJson : JsonSerializerContext;
