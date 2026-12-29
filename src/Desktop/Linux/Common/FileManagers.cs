using TheKrystalShip.Desktop.Screen;

namespace TheKrystalShip.Desktop.Linux.Common;

/// <summary>The programs of Linux whose windows show folders.</summary>
internal static class FileManagers
{
    private static readonly HashSet<string> Known = new(StringComparer.Ordinal) { "dolphin", "nautilus", "nemo", "caja", "thunar", "pcmanfm", "pcmanfm-qt", "krusader" };

    /// <summary>What sort of window one of a program is.</summary>
    public static WindowSort SortOf(string program) => Known.Contains(program) ? WindowSort.Folder : Sorts.Of(program);
}
