using System.Runtime.InteropServices;
using System.Runtime.Versioning;

using TheKrystalShip.Desktop.Screen;
using TheKrystalShip.Desktop.Waiting;

namespace TheKrystalShip.Desktop.Linux.Common;

/// <summary>What a Linux knows of the things that go on by themselves.</summary>
[SupportedOSPlatform("linux")]
internal static unsafe partial class Waits
{
    /// <summary>What can be waited for.</summary>
    public static IReadOnlyList<IGoingOn> Of(IWindows windows)
    {
        var settings = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        var folders = new BrowserFolders(
            UserFolders.Of("DOWNLOAD", "Downloads"),
            [.. new[] { "google-chrome", "chromium", "microsoft-edge", "BraveSoftware/Brave-Browser", "vivaldi" }.Select(b => Path.Combine(settings, b))],
            // Firefox keeps its profiles in one of these, by its version and its package.
            [Path.Combine(UserFolders.Home, ".mozilla/firefox"), Path.Combine(settings, "mozilla/firefox"), Path.Combine(UserFolders.Home, "snap/firefox/common/.mozilla/firefox")]);
        return [new BrowserDownloads(folders.All, () => Sorts.Chromes(windows.All()), TimeProvider.System), new SteamGames([.. Steam().Where(Directory.Exists)], Taken)];
    }

    /// <summary>The person's folders, wherever they moved them to, and all else in their home.</summary>
    public static Folders Folders() => new(
        () => [("Downloads", UserFolders.Of("DOWNLOAD", "Downloads")), ("Desktop", UserFolders.Of("DESKTOP", "Desktop")), ("Documents", UserFolders.Of("DOCUMENTS", "Documents")), ("Pictures", UserFolders.Of("PICTURES", "Pictures")), ("Videos", UserFolders.Of("VIDEOS", "Videos")), ("Music", UserFolders.Of("MUSIC", "Music"))],
        () => [UserFolders.Home],
        Written);

    // The kernel shows which files each of the person's programs has open, and for what.
    private static IReadOnlyCollection<string> Written(IReadOnlyList<string> files)
    {
        var (asked, found) = (files.ToHashSet(StringComparer.Ordinal), new HashSet<string>(StringComparer.Ordinal));
        foreach (var program in Directory.EnumerateDirectories("/proc").Where(p => char.IsAsciiDigit(p[6])))
            try
            {
                foreach (var open in new DirectoryInfo(program + "/fd").EnumerateFileSystemInfos())
                    if (open.LinkTarget is { } file && asked.Contains(file) && !found.Contains(file) && ForWriting($"{program}/fdinfo/{open.Name}"))
                        found.Add(file);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // It is somebody else's, or it ended meanwhile.
            }

        return found;

        static bool ForWriting(string info) =>
            File.ReadLines(info).FirstOrDefault(l => l.StartsWith("flags:", StringComparison.Ordinal)) is { } line && (Convert.ToInt64(line[6..].Trim(), 8) & 3) != 0;
    }

    // As its own package puts it, and as Flatpak and Snap do.
    private static IEnumerable<string> Steam() =>
        new[] { ".local/share/Steam", ".steam/steam", ".var/app/com.valvesoftware.Steam/.local/share/Steam", "snap/steam/common/.local/share/Steam" }.Select(p => Path.Combine(UserFolders.Home, p));

    // The kernel's own record of a file: how many blocks of 512 bytes stand at 48 in it.
    private static long Taken(string file)
    {
        const int here = -100, noFollow = 0x100;
        const uint blocks = 0x400;
        var record = stackalloc byte[256];
        return statx(here, file, noFollow, blocks, record) == 0 ? *(long*)(record + 48) * 512 : 0;
    }

    [LibraryImport("libc", StringMarshalling = StringMarshalling.Utf8)] private static partial int statx(int folder, string file, int flags, uint wanted, byte* record);
}

/// <summary>The person's folders, which a file of its own names in their language (xdg-user-dirs).</summary>
[SupportedOSPlatform("linux")]
internal static class UserFolders
{
    public static string Home => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    /// <param name="key">What the file calls it.</param>
    /// <param name="otherwise">Its name in the home folder where the file has none.</param>
    public static string Of(string key, string otherwise)
    {
        try
        {
            var line = File.ReadLines(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "user-dirs.dirs")).FirstOrDefault(l => l.StartsWith($"XDG_{key}_DIR=", StringComparison.Ordinal));
            if (line?.Split('=', 2)[1].Trim().Trim('"') is { Length: > 0 } place)
                return place.Replace("$HOME", Home, StringComparison.Ordinal).TrimEnd('/');
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // There is none, and the folders have their first names.
        }

        return Path.Combine(Home, otherwise);
    }
}
