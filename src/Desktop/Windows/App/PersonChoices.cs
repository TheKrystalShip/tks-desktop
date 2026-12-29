using System.Runtime.InteropServices;
using System.Runtime.Versioning;

using Microsoft.Win32;

using TheKrystalShip.Desktop.App;
using TheKrystalShip.Desktop.Screen;

namespace TheKrystalShip.Desktop.Windows.App;

/// <summary>What the settings ask of Windows itself.</summary>
[SupportedOSPlatform("windows10.0.19041")]
internal sealed unsafe class PersonChoices : IPerson
{
    /// <summary>The search path as it is now, for this person and for everybody: this process has the one from its start.</summary>
    public string SearchPath =>
        string.Join(';', Environment.GetEnvironmentVariable("Path", EnvironmentVariableTarget.User), Environment.GetEnvironmentVariable("Path", EnvironmentVariableTarget.Machine));

    public string MicrophoneBlocked =>
        "Windows does not let the assistant hear you. Under Settings, Privacy, Microphone, allow apps and desktop apps to use the microphone, then start the assistant again.";

    public void OpenMicrophoneSettings() => Programs.Start("ms-settings:privacy-microphone");

    public bool Open(string what) => Programs.Start(what);

    public void Show(string file) => System.Diagnostics.Process.Start("explorer.exe", $"/select,\"{file}\"").Dispose();

    public string NameOf(string file) => OpenWindows.NameOf(file);

    public string NameOf(WindowInfo window) => OpenWindows.NameOf(window);

    private static nint Handle(ISettingsWindow window) => ((SettingsWindow)window).Handle;

    private const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run", Entry = "TKS Assistant";

    private static string Command => $"\"{Environment.ProcessPath}\"";

    /// <summary>Whether Windows starts this very program as the person signs in; a copy of it elsewhere is another.</summary>
    public bool? StartsAtSignIn
    {
        get
        {
            using var run = Registry.CurrentUser.OpenSubKey(Run);
            return run?.GetValue(Entry) as string == Command;
        }
        set
        {
            using var run = Registry.CurrentUser.CreateSubKey(Run);
            if (value == true)
                run.SetValue(Entry, Command);
            else
                run.DeleteValue(Entry, throwOnMissingValue: false);
        }
    }

    public string? PickProgram(ISettingsWindow owner) => Pick(owner, "Add a program", "Programs", "*.exe", Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles));

    public string? Pick(ISettingsWindow owner, string title, string kind, string pattern) => Pick(owner, title, kind, pattern, null);

    private static string? Pick(ISettingsWindow owner, string title, string kind, string pattern, string? folder)
    {
        // Without a folder Windows opens the one the app was started in, which may be its own System32.
        folder ??= Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        const int longest = 1024;
        const uint mustExist = 0x1000, keepFolder = 0x8, noReadOnly = 0x4;
        var chosen = new char[longest];
        fixed (char* file = chosen, kinds = $"{kind}\0{pattern}\0", named = title, from = folder)
        {
            var ask = new AppNative.OpenFile
            {
                Bytes = (uint)sizeof(AppNative.OpenFile), Owner = Handle(owner), Filter = kinds, File = file, MostFile = longest, Folder = from, Title = named, Flags = mustExist | keepFolder | noReadOnly,
            };
            return AppNative.GetOpenFileNameW(ref ask) != 0 ? new string(file) : null;
        }
    }

    /// <summary>The folders most people keep things in, by the name they are called by, wherever they stand: OneDrive takes three of them to its own.</summary>
    public IReadOnlyList<(string Name, string Path)> KnownFolders() =>
        [.. new[]
        {
            ("Documents", Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)), ("Downloads", Downloads()),
            ("Desktop", Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)), ("Pictures", Environment.GetFolderPath(Environment.SpecialFolder.MyPictures)),
        }.Where(f => Directory.Exists(f.Item2))];

    // .NET names no folder for downloads, which a person may have moved to another drive.
    private static string Downloads()
    {
        var place = AppNative.SHGetKnownFolderPath(new("374de290-123f-4565-9164-39c4925e467b"), 0, 0, out var path) < 0 ? null : Marshal.PtrToStringUni(path);
        Marshal.FreeCoTaskMem(path);
        return place ?? "";
    }

    public string? PickFolder(ISettingsWindow owner, string title)
    {
        const uint inProcess = 1, folders = 0x20, onDisk = 0x40, path = 0x80058000;
        if (AppNative.CoCreateInstance(new("dc1c5a9c-e88a-4dde-a5a1-60f82a20aef7"), 0, inProcess, new("d57c7288-d4ad-4768-be02-9d969532d960"), out var dialog) < 0)
            return null;
        nint picked = 0;
        try
        {
            ((delegate* unmanaged<nint, uint, int>)Slot(dialog, 9))(dialog, folders | onDisk);
            fixed (char* named = title)
                ((delegate* unmanaged<nint, char*, int>)Slot(dialog, 17))(dialog, named);
            if (((delegate* unmanaged<nint, nint, int>)Slot(dialog, 3))(dialog, Handle(owner)) < 0 || ((delegate* unmanaged<nint, nint*, int>)Slot(dialog, 20))(dialog, &picked) < 0)
                return null;
            char* at;
            if (((delegate* unmanaged<nint, uint, char**, int>)Slot(picked, 5))(picked, path, &at) < 0)
                return null;
            var folder = new string(at);
            Marshal.FreeCoTaskMem((nint)at);
            return folder;
        }
        finally
        {
            if (picked != 0)
                Marshal.Release(picked);
            Marshal.Release(dialog);
        }
    }

    // The dialog's functions are called by their place in the table, which Windows fixes for good (shobjidl_core.h).
    private static void* Slot(nint made, int place) => (*(void***)made)[place];
}
