using System.Text.Json;

using TheKrystalShip.Desktop.Screen;

namespace TheKrystalShip.Desktop.App;

/// <summary>What the app keeps from one start to the next.</summary>
/// <param name="Accent">The accent of the palette the person sees: the bubble takes it while the page, which has the palette, is still loading.</param>
/// <param name="Monitor">The number of the monitor the bubble stands on.</param>
/// <param name="SpeechMemory">What of <see cref="SpeechTuning"/> the person chose; null where they did not.</param>
/// <param name="SpeechThreads">The same.</param>
/// <param name="SpeechRate">The same.</param>
/// <param name="Folder">What of <see cref="Selection"/> the person chose, or the first start did; null where nobody has.</param>
/// <param name="Model">The same.</param>
/// <param name="Hearing">The same.</param>
/// <param name="Turn">The same.</param>
/// <param name="Online">The same.</param>
/// <param name="OnlineModel">The same.</param>
public sealed record Remembered(
    IReadOnlyList<byte>? Accent = null, int Monitor = 1, bool? SpeechMemory = null, int? SpeechThreads = null, int? SpeechRate = null,
    string? Folder = null, string? Model = null, string? Hearing = null, string? Turn = null, string? Online = null, string? OnlineModel = null)
{
    /// <summary>What was kept, or nothing when there is no file or it does not read.</summary>
    public static Remembered Read(string file)
    {
        try
        {
            return JsonSerializer.Deserialize(File.ReadAllText(file), AppJson.Default.Remembered) ?? new();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return new();
        }
    }

    public void Write(string file)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, JsonSerializer.Serialize(this, AppJson.Default.Remembered));
    }

    /// <summary>The monitor that is meant, or the first while it is not connected.</summary>
    public MonitorInfo On(IReadOnlyList<MonitorInfo> monitors) => monitors.FirstOrDefault(m => m.Number == Monitor) ?? monitors[0];

    /// <summary>A colour as the bubble takes it; null for what is none.</summary>
    public static (byte R, byte G, byte B)? Colour(IReadOnlyList<byte>? accent) => accent is [var r, var g, var b] ? (r, g, b) : null;
}
