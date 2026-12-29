using TheKrystalShip.Desktop.Screen;

namespace TheKrystalShip.Desktop.Linux.Common;

/// <summary>The programs of the menu, which every desktop of Linux lists alike, and what opens a file or an address.</summary>
internal sealed class MenuPrograms : IPrograms
{
    // A program that runs in a terminal has no window of its own to work.
    private static List<AppEntry> Menu() => [.. DesktopEntries.All(Environment.GetEnvironmentVariable).Where(e => !e.Terminal)];

    public IReadOnlyList<string> Names() => [.. Menu().Select(e => e.Kind.Length > 0 && e.Kind != e.Name ? $"{e.Name} ({e.Kind})" : e.Name)];

    public bool Open(string program)
    {
        if (DesktopEntries.Find(program, Menu()) is { } entry)
            return DesktopEntries.Start(entry.Command);
        var name = program.Trim();
        return name.Length > 0 && DesktopEntries.Start([name]);
    }

    public bool OpenPath(string path) => DesktopEntries.Start(["xdg-open", path]);

    public bool OpenAddress(Uri address) => DesktopEntries.Start(["xdg-open", address.AbsoluteUri]);
}
