using System.Text.Json;
using System.Text.Json.Serialization;

namespace TheKrystalShip.Desktop.Tools;

/// <summary>A program the person keeps the assistant out of.</summary>
/// <param name="Name">What the program calls itself.</param>
/// <param name="Program">Its file name, without <c>.exe</c>.</param>
public sealed record ChosenProgram(string Name, string Program);

/// <summary>
/// What the person chose in the app's settings of what is off limits, and of whom the assistant may see the notifications. It stands beside <see cref="OffLimitsFile"/> and not in it, so that the list
/// that comes with the program goes on being updated with it. The app writes it and the agent, a process of its own, reads it.
/// </summary>
public sealed record OffLimitsChoices
{
    /// <summary>The file's name, in the person's own folder of settings.</summary>
    public const string FileName = "choices.json";

    /// <summary>The group of the list that the switch for terminals is about.</summary>
    public const string TerminalsGroup = "terminals";

    /// <summary>Whether terminals are off limits, as the list has them.</summary>
    // What a file of before does not have keeps the value it has here: that is so for a property that is set, and not for one that is only initialized.
    public bool Terminals { get; set; } = true;

    public IReadOnlyList<ChosenProgram> Programs { get; set; } = [];

    /// <summary>The programs whose notifications the assistant may see, by the system's own id of each. None is until the person switches it on.</summary>
    public IReadOnlyList<ChosenProgram> Notifications { get; set; } = [];

    /// <param name="settings">The folder the person's programs keep their settings in.</param>
    public static string PathIn(string settings) => Path.Combine(settings, "tks-desktop", FileName);

    /// <summary>What is chosen; nothing yet when there is no file.</summary>
    /// <exception cref="FormatException">There is a file and it does not read.</exception>
    public static OffLimitsChoices Read(string path)
    {
        try
        {
            if (!File.Exists(path))
                return new();
            using var stream = File.OpenRead(path);
            return JsonSerializer.Deserialize(stream, ChoicesJson.Default.OffLimitsChoices) ?? new();
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            throw new FormatException($"What is chosen of what is off limits could not be read from {path}: {ex.Message}");
        }
    }

    /// <summary>Keeps it, whole or not at all: the agent may read at any moment.</summary>
    public void Write(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var next = path + ".new";
        File.WriteAllText(next, JsonSerializer.Serialize(this, ChoicesJson.Default.OffLimitsChoices));
        File.Move(next, path, overwrite: true);
    }

    public OffLimitsChoices With(ChosenProgram program) => this with { Programs = [.. Without(program.Program).Programs, program] };

    public OffLimitsChoices Without(string program) => this with { Programs = [.. Programs.Where(p => !p.Program.Equals(program, StringComparison.OrdinalIgnoreCase))] };
}

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web, WriteIndented = true, RespectNullableAnnotations = true)]
[JsonSerializable(typeof(OffLimitsChoices))]
internal sealed partial class ChoicesJson : JsonSerializerContext;
