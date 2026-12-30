using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

using TheKrystalShip.Desktop.Waiting;

namespace TheKrystalShip.Desktop.Linux.Common;

/// <summary>Who listens to a microphone on a Linux, as the sound server says it: PipeWire and PulseAudio answer <c>pactl</c> alike.</summary>
internal sealed class PulseCalls(IRuns runs) : ICalls
{
    public IReadOnlyList<Caller> Now()
    {
        var all = Ask("source-outputs", PulseJson.Default.RecordingArray);
        if (all.Count == 0)
            return [];
        // Without this program's own and the app's, which listen all day.
        var others = runs.All().ToDictionary(r => r.Id);
        // What a program tells the sound server it is called is often its library's name: Discord is "WEBRTC VoiceEngine" there.
        return [.. Of(all).Where(c => others.ContainsKey(c.Process)).Select(c => c with { Program = runs.Called(others[c.Process]) })];
    }

    /// <summary>The programs of an answer that do listen, each once.</summary>
    internal static IReadOnlyList<Caller> Of(IReadOnlyList<Recording> all) =>
        [.. all.Where(r => !r.Corked).Select(r => (Number: r.Properties.GetValueOrDefault("application.process.id") ?? "", Name: r.Properties.GetValueOrDefault("application.name") ?? r.Properties.GetValueOrDefault("application.process.binary") ?? "a program"))
            .Where(r => int.TryParse(r.Number, CultureInfo.InvariantCulture, out _)).Select(r => new Caller(int.Parse(r.Number, CultureInfo.InvariantCulture), r.Name)).DistinctBy(c => c.Process)];

    /// <summary>One of the lists of the sound server; empty where nobody answers.</summary>
    public static IReadOnlyList<T> Ask<T>(string list, JsonTypeInfo<T[]> shape)
    {
        try
        {
            using var asked = Process.Start(new ProcessStartInfo("pactl") { RedirectStandardOutput = true, RedirectStandardError = true, ArgumentList = { "-f", "json", "list", list } })!;
            var said = asked.StandardOutput.ReadToEndAsync();
            if (!said.Wait(TimeSpan.FromSeconds(2)))
            {
                asked.Kill();
                return [];
            }

            return JsonSerializer.Deserialize(said.Result, shape) ?? [];
        }
        catch (Exception ex) when (ex is Win32Exception or JsonException or InvalidOperationException)
        {
            // There is no sound server, or it is just starting again.
            return [];
        }
    }

    /// <summary>Whether the sound server can be asked here at all.</summary>
    public static bool There => (Environment.GetEnvironmentVariable("PATH") ?? "").Split(':').Any(p => p.Length > 0 && File.Exists(Path.Combine(p, "pactl")));
}

/// <summary>Something that records, as <c>pactl</c> tells it.</summary>
/// <param name="Corked">It holds the microphone and does not listen just now.</param>
internal sealed record Recording(bool Corked, Dictionary<string, string> Properties);

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(Recording[]))]
[JsonSerializable(typeof(Sink[]))]
internal sealed partial class PulseJson : JsonSerializerContext;
