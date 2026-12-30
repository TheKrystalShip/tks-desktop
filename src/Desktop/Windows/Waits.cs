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

    [LibraryImport("user32")] private static partial int GetLastInputInfo(ref LastInput last);
    [LibraryImport("kernel32", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)] private static partial uint GetCompressedFileSizeW(string file, uint* high);
}
