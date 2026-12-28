using System.Runtime.InteropServices;
using System.Runtime.Versioning;

using Microsoft.Win32;

namespace TheKrystalShip.Desktop.Windows.App;

/// <summary>What the settings ask of Windows itself.</summary>
[SupportedOSPlatform("windows10.0.19041")]
internal static unsafe class PersonChoices
{
    private const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run", Entry = "TKS Assistant";

    private static string Command => $"\"{Environment.ProcessPath}\"";

    /// <summary>Whether Windows starts this very program as the person signs in; a copy of it elsewhere is another.</summary>
    public static bool StartsWithWindows
    {
        get
        {
            using var run = Registry.CurrentUser.OpenSubKey(Run);
            return run?.GetValue(Entry) as string == Command;
        }
        set
        {
            using var run = Registry.CurrentUser.CreateSubKey(Run);
            if (value)
                run.SetValue(Entry, Command);
            else
                run.DeleteValue(Entry, throwOnMissingValue: false);
        }
    }

    /// <summary>Has the person pick a program's file; null when they leave it.</summary>
    public static string? PickProgram(nint owner)
    {
        const int longest = 1024;
        const uint mustExist = 0x1000, keepFolder = 0x8, noReadOnly = 0x4;
        var chosen = new char[longest];
        fixed (char* file = chosen, kinds = "Programs\0*.exe\0", title = "Add a program", folder = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles))
        {
            var ask = new AppNative.OpenFile
            {
                Bytes = (uint)sizeof(AppNative.OpenFile), Owner = owner, Filter = kinds, File = file, MostFile = longest, Folder = folder, Title = title, Flags = mustExist | keepFolder | noReadOnly,
            };
            return AppNative.GetOpenFileNameW(ref ask) != 0 ? new string(file) : null;
        }
    }
}
