using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace TheKrystalShip.Desktop.Windows.App;

/// <summary>The functions of Windows the app itself needs, beside those the desktop is worked with (<see cref="Native"/>).</summary>
[SupportedOSPlatform("windows10.0.19041")]
internal static unsafe partial class AppNative
{
    [StructLayout(LayoutKind.Sequential)]
    public struct WindowClass
    {
        public uint Bytes, Style; public delegate* unmanaged<nint, uint, nuint, nint, nint> Procedure; public int ClassExtra, WindowExtra;
        public nint Instance, Icon, Cursor, Background; public char* Menu, Name; public nint SmallIcon;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct MouseHook { public Native.Point At; public uint Data, Flags, Time; public nuint Extra; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct TrayIcon
    {
        public uint Bytes; public nint Window; public uint Id, Flags, Message; public nint Icon; public fixed char Tip[128];
        public uint State, StateMask; public fixed char Info[256]; public uint Version; public fixed char InfoTitle[64]; public uint InfoFlags;
        public Guid Item; public nint BalloonIcon;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct OpenFile
    {
        public uint Bytes; public nint Owner, Instance; public char* Filter, CustomFilter; public uint MostCustomFilter, FilterIndex; public char* File; public uint MostFile;
        public char* FileTitle; public uint MostFileTitle; public char* Folder, Title; public uint Flags; public ushort FileOffset, ExtensionOffset; public char* Extension;
        public nint Data, Hook; public char* Template; public nint Reserved; public uint Reserved2, FlagsEx;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct JobLimits
    {
        public long ProcessTime, JobTime; public uint Flags; public nuint LeastWorkingSet, MostWorkingSet; public uint Processes;
        public nuint Affinity; public uint Priority, Scheduling;
        public ulong ReadOperations, WriteOperations, OtherOperations, ReadBytes, WriteBytes, OtherBytes;
        public nuint ProcessMemory, JobMemory, PeakProcessMemory, PeakJobMemory;
    }

    [LibraryImport("user32", SetLastError = true)] public static partial ushort RegisterClassExW(in WindowClass type);
    [LibraryImport("user32")] public static partial nint DefWindowProcW(nint window, uint message, nuint w, nint l);
    [LibraryImport("user32", StringMarshalling = StringMarshalling.Utf16)] public static partial uint RegisterWindowMessageW(string name);
    [LibraryImport("user32")] public static partial int PostMessageW(nint window, uint message, nuint w, nint l);
    [LibraryImport("user32")] public static partial void PostQuitMessage(int code);
    [LibraryImport("user32", SetLastError = true)] public static partial nint SetWindowsHookExW(int kind, delegate* unmanaged<int, nuint, nint, nint> procedure, nint module, uint thread);
    [LibraryImport("user32")] public static partial int UnhookWindowsHookEx(nint hook);
    [LibraryImport("user32")] public static partial nint CallNextHookEx(nint hook, int code, nuint w, nint l);
    [LibraryImport("user32")] public static partial int GetCursorPos(out Native.Point at);
    [LibraryImport("user32")] public static partial nint CreatePopupMenu();
    [LibraryImport("user32")] public static partial int DestroyMenu(nint menu);
    [LibraryImport("user32", StringMarshalling = StringMarshalling.Utf16)] public static partial int AppendMenuW(nint menu, uint flags, nuint id, string? text);
    [LibraryImport("user32")] public static partial int TrackPopupMenu(nint menu, uint flags, int x, int y, int reserved, nint window, nint area);
    [LibraryImport("user32", StringMarshalling = StringMarshalling.Utf16)] public static partial int MessageBoxW(nint owner, string text, string title, uint kind);
    [LibraryImport("user32")] public static partial nint LoadIconW(nint instance, nint name);
    [LibraryImport("gdi32")] public static partial nint GetStockObject(int which);
    [LibraryImport("user32")] public static partial nint LoadCursorW(nint instance, nint name);
    [LibraryImport("user32")] public static partial int GetClientRect(nint window, out Native.Rect rect);
    [LibraryImport("dwmapi")] public static partial int DwmSetWindowAttribute(nint window, uint attribute, void* value, uint size);
    [LibraryImport("comdlg32")] public static partial int GetOpenFileNameW(ref OpenFile ask);
    [LibraryImport("shell32")] public static partial int SHGetKnownFolderPath(in Guid folder, uint flags, nint token, out nint path);
    [LibraryImport("user32")] public static partial int OpenClipboard(nint window);
    [LibraryImport("user32")] public static partial int EmptyClipboard();
    [LibraryImport("user32")] public static partial nint SetClipboardData(uint format, nint data);
    [LibraryImport("user32")] public static partial int CloseClipboard();
    [LibraryImport("kernel32")] public static partial nint GlobalAlloc(uint flags, nuint bytes);
    [LibraryImport("kernel32")] public static partial char* GlobalLock(nint memory);
    [LibraryImport("kernel32")] public static partial int GlobalUnlock(nint memory);
    [LibraryImport("kernel32")] public static partial nint GlobalFree(nint memory);
    [LibraryImport("shell32")] public static partial int Shell_NotifyIconW(uint what, in TrayIcon icon);
    [LibraryImport("kernel32")] public static partial nint GetModuleHandleW(nint name);

    [LibraryImport("kernel32", SetLastError = true)] public static partial nint CreateJobObjectW(nint security, nint name);
    [LibraryImport("kernel32", SetLastError = true)] public static partial int SetInformationJobObject(nint job, int kind, in JobLimits limits, uint size);
    [LibraryImport("kernel32", SetLastError = true)] public static partial int AssignProcessToJobObject(nint job, nint process);
    [LibraryImport("kernel32")] public static partial int TerminateJobObject(nint job, uint code);

    [LibraryImport("ole32")] public static partial int CoInitializeEx(nint reserved, uint kind);
    [LibraryImport("ole32")] public static partial int CoCreateInstance(in Guid type, nint outer, uint where, in Guid asked, out nint made);

    [LibraryImport("WebView2Loader", StringMarshalling = StringMarshalling.Utf16)]
    public static partial int CreateCoreWebView2EnvironmentWithOptions(string? browser, string userData, nint options, nint created);
}
