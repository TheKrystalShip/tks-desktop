using System.Text.Json;
using System.Text.Json.Serialization;

using TheKrystalShip.Desktop.Waiting;

namespace TheKrystalShip.Desktop.Linux.Common;

/// <summary>What sound is played to on a Linux, as the sound server says it.</summary>
internal static class PulseSinks
{
    public static IReadOnlyList<Plugged> Now() => Of(PulseCalls.Ask("sinks", PulseJson.Default.SinkArray));

    /// <summary>What a person hears with, out of an answer: a card that was plugged in, one over Bluetooth, and a socket for headphones with something in it. A screen's own sound is left out.</summary>
    internal static IReadOnlyList<Plugged> Of(IReadOnlyList<Sink> all)
    {
        var found = new List<Plugged>();
        // What a program made itself, such as one that takes out the echo, is no device.
        foreach (var sink in all.Where(s => s.Properties.ContainsKey("device.api") && !Screen(s.Name) && !(s.Ports ?? []).Any(p => p.Name == s.ActivePort && p.Type is "HDMI" or "DisplayPort")))
        {
            var form = sink.Properties.GetValueOrDefault("device.form_factor") ?? "";
            var worn = form is "headset" or "headphone" or "hands-free";
            if (form != "internal" && sink.Properties.GetValueOrDefault("device.bus") != "pci")
                found.Add(new Plugged(sink.Name, sink.Description, Certain: worn || sink.Name.StartsWith("bluez", StringComparison.Ordinal)));
            found.AddRange((sink.Ports ?? []).Where(p => p.Type is "Headphones" or "Headset" && p.Availability == "available").Select(p => new Plugged($"{sink.Name}#{p.Name}", p.Description)));
        }

        return found;

        static bool Screen(string name) => name.Contains("hdmi", StringComparison.OrdinalIgnoreCase);
    }
}

/// <summary>Something that plays, as <c>pactl</c> tells it.</summary>
internal sealed record Sink(string Name, string Description, Dictionary<string, string> Properties, Port[]? Ports = null, [property: JsonPropertyName("active_port")] string? ActivePort = null);

/// <summary>A socket of one. Whether something is in it is said where it is known.</summary>
internal sealed record Port(string Name, string Description, string Type, string Availability);
