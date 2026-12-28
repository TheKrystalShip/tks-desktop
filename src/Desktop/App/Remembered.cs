using System.Text.Json;

namespace TheKrystalShip.Desktop.App;

/// <summary>What the app keeps from one start to the next.</summary>
/// <param name="Accent">The accent of the palette the person sees: the bubble takes it while the page, which has the palette, is still loading.</param>
public sealed record Remembered(IReadOnlyList<byte>? Accent = null)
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

    /// <summary>A colour as the bubble takes it; null for what is none.</summary>
    public static (byte R, byte G, byte B)? Colour(IReadOnlyList<byte>? accent) => accent is [var r, var g, var b] ? (r, g, b) : null;
}
