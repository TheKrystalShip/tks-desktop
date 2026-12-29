using TheKrystalShip.Desktop.Screen;

namespace TheKrystalShip.Desktop.Windows;

/// <summary>File Explorer, by which the windows that show folders are known. The desktop and the taskbar are the same program's.</summary>
internal static class FileExplorer
{
    public const string Program = "explorer";

    private const string FolderWindow = "CabinetWClass";

    /// <summary>What sort of window one of a program and a class is.</summary>
    public static WindowSort SortOf(string program, string type) =>
        program != Program ? Sorts.Of(program) : type == FolderWindow ? WindowSort.Folder : WindowSort.OfFolders;
}
