using System.Globalization;
using TheKrystalShip.Desktop.Waiting;

namespace TheKrystalShip.Desktop.Linux.Common;

/// <summary>The drives and the batteries of a Linux, as the kernel lists them. No other program has to run for it.</summary>
internal static class Devices
{
    /// <summary>What was plugged in over USB or into a card reader, each part of it that holds files.</summary>
    /// <param name="root">Where the system's folders are.</param>
    public static IReadOnlyList<Plugged> Drives(string root)
    {
        var blocks = Path.Combine(root, "sys/class/block");
        if (!Directory.Exists(blocks))
            return [];
        var (names, places) = (Labels(root), Places(root));
        var all = new DirectoryInfo(blocks).EnumerateFileSystemInfos().Where(b => IsOutside(b.LinkTarget ?? "") && Text(Path.Combine(b.FullName, "size")) is not ("" or "0")).Select(b => b.Name).ToList();
        // A disk that is parted is its parts.
        return [.. all.Where(n => !all.Exists(p => p != n && p.StartsWith(n, StringComparison.Ordinal))).Order(StringComparer.Ordinal)
            .Select(n => new Plugged($"{n} {names.GetValueOrDefault(n)} {Text(Path.Combine(blocks, n, "size"))}", names.GetValueOrDefault(n) ?? $"Drive {n}", places.GetValueOrDefault(n)))];
    }

    public static IReadOnlyList<Plugged> Drives() => Drives("/");

    private static bool IsOutside(string device) => device.Contains("/usb", StringComparison.Ordinal) || (device.Contains("/mmc_host/", StringComparison.Ordinal) && !device.Contains("boot", StringComparison.Ordinal) && Card(device));

    // The memory soldered into a small computer is one of these too, and says so.
    private static bool Card(string device)
    {
        var card = device[..device.IndexOf("/block/", StringComparison.Ordinal)];
        return Text(Path.GetFullPath(Path.Combine("/sys/class/block", card, "type"))) != "MMC";
    }

    private static Dictionary<string, string> Labels(string root)
    {
        var found = new Dictionary<string, string>(StringComparer.Ordinal);
        var folder = new DirectoryInfo(Path.Combine(root, "dev/disk/by-label"));
        if (folder.Exists)
            foreach (var label in folder.EnumerateFileSystemInfos())
                if (label.LinkTarget is { } to)
                    found[Path.GetFileName(to)] = Plain(label.Name, @"\x", 16, 2);
        return found;
    }

    private static Dictionary<string, string> Places(string root)
    {
        var found = new Dictionary<string, string>(StringComparer.Ordinal);
        var file = Path.Combine(root, "proc/self/mounts");
        if (File.Exists(file))
            foreach (var line in File.ReadLines(file))
                if (line.Split(' ') is [var device, var place, ..] && device.StartsWith("/dev/", StringComparison.Ordinal))
                    found.TryAdd(Path.GetFileName(device), Plain(place, @"\", 8, 3));
        return found;
    }

    // A space is written as \x20 in one of these lists and as \040 in the other.
    private static string Plain(string text, string mark, int counted, int digits)
    {
        for (var at = text.IndexOf(mark, StringComparison.Ordinal); at >= 0 && at + mark.Length + digits <= text.Length; at = text.IndexOf(mark, at + 1, StringComparison.Ordinal))
            text = text[..at] + (char)Convert.ToInt32(text.Substring(at + mark.Length, digits), counted) + text[(at + mark.Length + digits)..];
        return text;
    }

    /// <summary>How the computer is fed; null without a battery. That of a mouse is no battery of the computer's.</summary>
    public static Power? Power(string root)
    {
        var folder = new DirectoryInfo(Path.Combine(root, "sys/class/power_supply"));
        if (!folder.Exists)
            return null;
        var all = folder.EnumerateFileSystemInfos().Select(s => s.FullName).Where(s => Text(Path.Combine(s, "scope")) != "Device").ToList();
        var batteries = all.FindAll(s => Text(Path.Combine(s, "type")) == "Battery" && Number(s, "capacity") is not null);
        if (batteries.Count == 0)
            return null;
        var outlets = all.FindAll(s => Text(Path.Combine(s, "type")) != "Battery" && Number(s, "online") is not null);
        var stands = batteries.ConvertAll(b => Text(Path.Combine(b, "status")));
        var charging = stands.Contains("Charging");
        // With two of them, the larger one counts for more.
        double? whole = batteries.Sum(b => Number(b, "energy_full") ?? Number(b, "charge_full")), now = batteries.Sum(b => Number(b, "energy_now") ?? Number(b, "charge_now"));
        var percent = batteries.Count > 1 && whole > 0 && now > 0 ? (int)Math.Round(now.Value * 100 / whole.Value) : (int)Number(batteries[0], "capacity")!.Value;
        return new Power(Math.Clamp(percent, 0, 100), outlets.Count > 0 ? outlets.Exists(o => Number(o, "online") == 1) : !stands.Contains("Discharging"), charging, stands.TrueForAll(s => s == "Full"));
    }

    public static Power? Power() => Power("/");

    private static double? Number(string of, string name) => double.TryParse(Text(Path.Combine(of, name)), CultureInfo.InvariantCulture, out var number) ? number : null;

    private static string Text(string file)
    {
        try
        {
            return File.Exists(file) ? File.ReadAllText(file).Trim() : "";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // It was pulled out while it was read.
            return "";
        }
    }
}
