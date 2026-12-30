using Tmds.DBus.Protocol;

using TheKrystalShip.Desktop.Waiting;

namespace TheKrystalShip.Desktop.Linux.Common;

/// <summary>How far the network goes: NetworkManager knows whether the internet is behind it, and the kernel only whether there is a way out.</summary>
internal sealed class Network
{
    private readonly Lazy<Bus?> _system = new(() => DBusAddress.System is { Length: > 0 } address ? new Bus(address) : null);

    public Reach Now()
    {
        const uint none = 1, signIn = 2, local = 3, full = 4;
        const string manager = "org.freedesktop.NetworkManager";
        var told = _system.Value is not { } bus ? 0 : Task.Run(async () =>
        {
            var asked = Bus.Or(bus.PropertyAsync(manager, "/org/freedesktop/NetworkManager", manager, "Connectivity"), default);
            return await Task.WhenAny(asked, Task.Delay(1000)) == asked && (await asked).Type == VariantValueType.UInt32 ? (await asked).GetUInt32() : 0;
        }).GetAwaiter().GetResult();
        return told switch { full => Reach.Internet, local or signIn => Reach.Local, none => Reach.None, _ => OfRoutes(Read("/proc/net/route"), Read("/proc/net/ipv6_route")) };
    }

    private static string[] Read(string file) => File.Exists(file) ? File.ReadAllLines(file) : [];

    /// <summary>What the kernel's ways lead to, by its own lists of them.</summary>
    internal static Reach OfRoutes(IReadOnlyList<string> four, IReadOnlyList<string> six)
    {
        // The way to everything has no address of its own, and one that goes nowhere stands in the list as well.
        var ways = four.Skip(1).Select(l => l.Split('\t')).Where(l => l.Length > 7 && l[0] != "lo").ToList();
        if (ways.Exists(l => l[1] == "00000000" && l[7] == "00000000")
            || six.Select(l => l.Split(' ', StringSplitOptions.RemoveEmptyEntries)).Any(l => l.Length > 9 && l[9] != "lo" && l[0].All(c => c == '0') && l[1] == "00"))
            return Reach.Internet;
        return ways.Count > 0 ? Reach.Local : Reach.None;
    }
}
