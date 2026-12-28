namespace TheKrystalShip.Desktop.App;

/// <summary>
/// The variables every program the app starts is given: the app's own, and over them the <c>KEY=VALUE</c> lines of a <c>settings.env</c> in its folder of
/// settings, where a person put one. A systemd unit's EnvironmentFile is written the same way.
/// </summary>
public static class SettingsFile
{
    public const string FileName = "settings.env";

    /// <summary>What the programs run with where nobody says otherwise, but for the models (<see cref="Selection"/>).</summary>
    public static IReadOnlyDictionary<string, string> Defaults { get; } = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["LLAMA_ARG_IMAGE_MAX_TOKENS"] = "1120",
        ["LLAMA_ARG_HOST"] = "127.0.0.1",
        ["LLAMA_ARG_PORT"] = "8081",
        // One person, one conversation at a time: one slot.
        ["LLAMA_ARG_N_PARALLEL"] = "1",
        ["LLAMA_ARG_CTX_SIZE"] = "34816",
        // Whisper hears on the card, beside the model's one slot; mesm-tts speaks on one thread of the processor.
        ["Speech__UseGpu"] = "true",
        // No broker divides the card here, and the models stay loaded for as long as the app runs.
        ["Speech__GpuSocketPath"] = "",
        ["Speech__IdleMinutes"] = "0",
    };

    /// <summary>The app's own settings with those of the lines over them.</summary>
    /// <exception cref="FormatException">A line is neither empty, a comment nor <c>KEY=VALUE</c>.</exception>
    public static Dictionary<string, string> Read(IEnumerable<string> lines)
    {
        var settings = new Dictionary<string, string>(Defaults, StringComparer.Ordinal);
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
            settings[text[..at].Trim()] = text[(at + 1)..].Trim();
        }

        return settings;
    }
}
