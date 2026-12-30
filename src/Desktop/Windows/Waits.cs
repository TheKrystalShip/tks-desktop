using System.Runtime.InteropServices;
using System.Runtime.Versioning;

using Microsoft.Win32;

using TheKrystalShip.Desktop.Screen;
using TheKrystalShip.Desktop.Waiting;
using TheKrystalShip.Desktop.Windows.App;

namespace TheKrystalShip.Desktop.Windows;

/// <summary>What Windows knows of the things that go on by themselves, and of whether the person is there.</summary>
[SupportedOSPlatform("windows10.0.19041")]
internal static unsafe partial class Waits
{
    /// <summary>What can be waited for.</summary>
    public static IReadOnlyList<IGoingOn> Of(IWindows windows)
    {
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        var folders = new BrowserFolders(
            Downloads(),
            [.. new[] { @"Microsoft\Edge", @"Google\Chrome", "Chromium", @"BraveSoftware\Brave-Browser", "Vivaldi" }.Select(b => Path.Combine(local, b, "User Data"))],
            [Path.Combine(roaming, @"Mozilla\Firefox\Profiles")]);
        return [new BrowserDownloads(folders.All, () => Sorts.Chromes(windows.All()), TimeProvider.System), new SteamGames(Steam(), Taken)];
    }

    /// <summary>Where the person's downloads go, which .NET has no name for: they may have moved it to another drive.</summary>
    public static string Downloads()
    {
        var place = AppNative.SHGetKnownFolderPath(new("374de290-123f-4565-9164-39c4925e467b"), 0, 0, out var path) < 0 ? null : Marshal.PtrToStringUni(path);
        Marshal.FreeCoTaskMem(path);
        return place ?? "";
    }

    /// <summary>How long nobody has used the mouse or the keyboard, the assistant among them.</summary>
    public static TimeSpan Still()
    {
        var last = new LastInput { Bytes = (uint)sizeof(LastInput) };
        return GetLastInputInfo(ref last) == 0 ? TimeSpan.Zero : TimeSpan.FromMilliseconds(unchecked((uint)Environment.TickCount - last.At));
    }

    /// <summary>The person's folders, wherever they moved them to, and all else in their home and on their other drives.</summary>
    public static Folders Folders() => new(
        () => [("Downloads", Downloads()), ("Desktop", Of(Environment.SpecialFolder.DesktopDirectory)), ("Documents", Of(Environment.SpecialFolder.MyDocuments)), ("Pictures", Of(Environment.SpecialFolder.MyPictures)), ("Videos", Of(Environment.SpecialFolder.MyVideos)), ("Music", Of(Environment.SpecialFolder.MyMusic))],
        () => [Of(Environment.SpecialFolder.UserProfile), .. DriveInfo.GetDrives().Where(d => d.DriveType is DriveType.Fixed or DriveType.Removable && d.IsReady && !Of(Environment.SpecialFolder.Windows).StartsWith(d.Name, StringComparison.OrdinalIgnoreCase)).Select(d => d.Name)],
        files => [.. files.Where(IsWritten)]);

    private static string Of(Environment.SpecialFolder folder) => Environment.GetFolderPath(folder, Environment.SpecialFolderOption.DoNotVerify);

    // Whoever writes a file lets nobody else keep them out of it.
    private static bool IsWritten(string file)
    {
        const int sharing = unchecked((int)0x80070020), locked = unchecked((int)0x80070021);
        const FileAttributes online = (FileAttributes)0x400000 | FileAttributes.Offline;
        try
        {
            // One that is only in the cloud would be fetched.
            if ((File.GetAttributes(file) & online) != 0)
                return false;
            using var _ = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
            return false;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return ex.HResult is sharing or locked;
        }
    }

    /// <summary>How the computer is fed; null without a battery.</summary>
    public static Power? Power()
    {
        const byte charging = 8, none = 128, unknown = 255;
        if (GetSystemPowerStatus(out var now) == 0 || now.Flag == unknown || (now.Flag & none) != 0 || now.Percent > 100)
            return null;
        var (outlet, charges) = (now.Outlet == 1, (now.Flag & charging) != 0);
        return new Power(now.Percent, outlet, charges, now.Percent >= 100);
    }

    /// <summary>How far the network goes, as Windows shows it on the taskbar.</summary>
    public static Reach Internet()
    {
        const int local = 2, internet = 3, signIn = 4;
        return GetNetworkConnectivityHint(out var now) != 0 ? Reach.None : now.Level switch { internet => Reach.Internet, local or signIn => Reach.Local, _ => Reach.None };
    }

    private static string[] Steam()
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam");
        return key?.GetValue("SteamPath") is string { Length: > 0 } path ? [path] : [];
    }

    private static long Taken(string file)
    {
        uint high = 0;
        var low = GetCompressedFileSizeW(file, &high);
        return low == uint.MaxValue && Marshal.GetLastPInvokeError() != 0 ? 0 : ((long)high << 32) + low;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct LastInput { public uint Bytes, At; }

    [StructLayout(LayoutKind.Sequential)]
    private struct PowerStatus { public byte Outlet, Flag, Percent, Saver; public int Left, Whole; }

    [StructLayout(LayoutKind.Sequential)]
    private struct Connectivity { public int Level, Cost; public byte NearLimit, OverLimit, Roaming; }

    [LibraryImport("kernel32")] private static partial int GetSystemPowerStatus(out PowerStatus status);
    [LibraryImport("iphlpapi")] private static partial int GetNetworkConnectivityHint(out Connectivity hint);
    [LibraryImport("user32")] private static partial int GetLastInputInfo(ref LastInput last);
    [LibraryImport("kernel32", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)] private static partial uint GetCompressedFileSizeW(string file, uint* high);
}
