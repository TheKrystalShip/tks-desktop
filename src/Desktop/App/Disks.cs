namespace TheKrystalShip.Desktop.App;

/// <summary>What is asked of a disk alike on every system.</summary>
internal static class Disks
{
    /// <summary>The app's own folder for the models, in the place that was found or picked.</summary>
    public const string OwnFolder = "TKS Assistant models";

    /// <summary>The bytes free on the disk of a folder, which need not be there; null when it does not say.</summary>
    public static long? Free(string folder)
    {
        try
        {
            var there = Path.GetFullPath(folder);
            while (!Directory.Exists(there) && Path.GetDirectoryName(there) is { } above)
                there = above;
            return new DriveInfo(OperatingSystem.IsWindows() ? Path.GetPathRoot(there)! : there).AvailableFreeSpace;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }
    }

    /// <summary>The folder for the models within one the person picked: itself when it is empty or has them already, and else one of its own in it.</summary>
    public static string ModelsFolderIn(string picked) =>
        !Directory.EnumerateFileSystemEntries(picked).Any() || Directory.Exists(Path.Combine(picked, "models")) || Directory.Exists(Path.Combine(picked, Selection.EngineFolder))
            ? picked : Path.Combine(picked, OwnFolder);
}
