namespace TheKrystalShip.Desktop.App;

/// <summary>
/// The app's <c>settings.env</c>: <c>KEY=VALUE</c> lines given to every program it starts, as a systemd unit's EnvironmentFile
/// is. A path of the app's own folder is written from it, and is made whole here.
/// </summary>
public static class SettingsFile
{
    public const string FileName = "settings.env";

    private static readonly HashSet<string> Paths = new(StringComparer.Ordinal)
    {
        "LLAMA_ARG_MODEL", "LLAMA_ARG_MMPROJ", "LLAMA_ARG_SPEC_DRAFT_MODEL",
        "Speech__SocketPath", "Speech__ModelPath", "Speech__TurnModelPath", "Speech__SpeechModelPath",
    };

    /// <exception cref="FormatException">A line is neither empty, a comment nor <c>KEY=VALUE</c>.</exception>
    public static Dictionary<string, string> Read(IEnumerable<string> lines, string folder)
    {
        var settings = new Dictionary<string, string>(StringComparer.Ordinal);
        var number = 0;
        foreach (var line in lines)
        {
            number++;
            var text = line.Trim();
            if (text.Length == 0 || text[0] == '#')
                continue;
            var at = text.IndexOf('=');
            if (at <= 0)
                throw new FormatException($"Line {number} of {FileName} is not KEY=VALUE: {text}");
            var (key, value) = (text[..at].Trim(), text[(at + 1)..].Trim());
            settings[key] = Paths.Contains(key) && value.Length > 0 && !Path.IsPathRooted(value) ? Path.Combine(folder, value) : value;
        }

        return settings;
    }
}
