using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text.RegularExpressions;

using Microsoft.Win32;

using TheKrystalShip.Desktop.Screen;

namespace TheKrystalShip.Desktop.Windows;

/// <summary>
/// Tells when Windows is about to delete a file for good. It asks before it does, in words it keeps in <c>shell32.dll</c> in the
/// person's language, so its question is told by those words and never by ours. With the bin switched off it does not ask at all.
/// </summary>
[SupportedOSPlatform("windows10.0.19041")]
internal static unsafe partial class RecycleBin
{
    private const string Dialog = "#32770", Progress = "OperationStatusWindow";
    private const int Question = 16779, Yes = 6;

    // By their numbers in shell32: "Are you sure you want to permanently delete this file?", "This file is too big to recycle",
    // "Deleting an online-only file permanently removes it from your PC without sending it to the Recycle Bin", and their like.
    private static readonly Lazy<string[][]> ForGood = new(() => Load(
        6296, 6297, 9991, 16724, 16725, 16731, 16736, 16737, 16780, 16800, 16801, 16802, 16806, 16808, 16855, 16977, 16980, 16981, 16982, 16983, 16984, 16988, 16989, 16990));

    // "Are you sure you want to move this file to the Recycle Bin?" and its like.
    private static readonly Lazy<string[][]> ToTheBin = new(() => Load(16722, 16723, 16728, 16730, 16738, 16798, 16799, 16854, 33250));

    // "Delete" as menus and the ribbon say it, and the bin itself, which a file can be dropped on.
    private static readonly Lazy<string[][]> Deleting = new(() => Load(4147, 31252, 33230, 33553, 37392, 8964));

    /// <summary>Whether a window is Windows' question whether to delete for good. <paramref name="texts"/> reads what stands in it.</summary>
    public static bool Asks(WindowInfo window, Func<IReadOnlyList<ControlInfo>> texts)
    {
        if (window.Class is not (Dialog or Progress))
            return false;
        // The plain question has a place for its words that nothing else has, so what is not known to go to the bin does not.
        if (window.Class == Dialog && GetDlgItem(window.Id, Question) is var question and not 0 && GetDlgItem(window.Id, Yes) != 0)
            return !Says(TextOf(question), ToTheBin.Value);
        var said = texts();
        return said.Count == 0 ? window.Class == Progress : Says(string.Join(' ', said.Select(t => t.Name)), ForGood.Value);
    }

    /// <summary>Whether what is called <paramref name="name"/> deletes files, or is where they go.</summary>
    public static bool Deletes(string name) => Deleting.Value.Any(t => string.Equals(t[0], Line(name.Replace("&", "", StringComparison.Ordinal)), StringComparison.CurrentCultureIgnoreCase));

    /// <summary>Whether a drive of this computer has its bin switched off.</summary>
    public static bool IsOff()
    {
        const string explorer = @"Software\Microsoft\Windows\CurrentVersion\Explorer\BitBucket", policies = @"Software\Microsoft\Windows\CurrentVersion\Policies\Explorer";
        foreach (var root in (ReadOnlySpan<RegistryKey>)[Registry.CurrentUser, Registry.LocalMachine])
        {
            using var policy = root.OpenSubKey(policies);
            if (policy?.GetValue("NoRecycleFiles") is int and not 0)
                return true;
        }

        foreach (var kind in (ReadOnlySpan<string>)["Volume", "KnownFolder"])
        {
            using var drives = Registry.CurrentUser.OpenSubKey($@"{explorer}\{kind}");
            foreach (var name in drives?.GetSubKeyNames() ?? [])
            {
                using var drive = drives!.OpenSubKey(name);
                if (drive?.GetValue("NukeOnDelete") is int and not 0)
                    return true;
            }
        }

        return false;
    }

    // Whether a text holds every part of one of these.
    private static bool Says(string text, string[][] ones)
    {
        var line = Line(text);
        return ones.Any(parts => parts.All(p => line.Contains(p, StringComparison.OrdinalIgnoreCase)));
    }

    // Each text as its parts: between them stand the names and numbers Windows fills in, and links.
    private static string[][] Load(params ReadOnlySpan<uint> numbers)
    {
        const uint asData = 2;
        var library = LoadLibraryExW("shell32.dll", 0, asData);
        var texts = new List<string[]>();
        var buffer = stackalloc char[2048];
        foreach (var number in numbers)
        {
            var length = LoadStringW(library, number, buffer, 2048);
            var parts = Between().Split(new string(buffer, 0, length).Replace("&", "", StringComparison.Ordinal)).Select(Line).Where(p => p.Length > 1).ToArray();
            if (parts.Length > 0)
                texts.Add(parts);
        }

        return [.. texts];
    }

    private static string Line(string text) => string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private static string TextOf(nint window)
    {
        var text = stackalloc char[2048];
        return new string(text, 0, Native.GetWindowTextW(window, text, 2048));
    }

    [GeneratedRegex("%[0-9]+|<[^>]*>")] private static partial Regex Between();

    [LibraryImport("user32")] private static partial nint GetDlgItem(nint window, int item);
    [LibraryImport("user32")] private static partial int LoadStringW(nint library, uint number, char* text, int length);
    [LibraryImport("kernel32", StringMarshalling = StringMarshalling.Utf16)] private static partial nint LoadLibraryExW(string name, nint file, uint flags);
}
