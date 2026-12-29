using System.Runtime.InteropServices;
using System.Runtime.Versioning;

using TheKrystalShip.Desktop.Screen;

namespace TheKrystalShip.Desktop.Windows;

/// <summary>The functions of Windows the desktop is worked with, as the Windows SDK declares them.</summary>
[SupportedOSPlatform("windows10.0.19041")]
internal static unsafe partial class Native
{
    /// <summary>Marks the input this program sends, so the emergency stop never takes it for the person's.</summary>
    public const uint Marker = 0x544B5344;

    [StructLayout(LayoutKind.Sequential)]
    public struct Point { public int X, Y; }

    [StructLayout(LayoutKind.Sequential)]
    public struct Rect
    {
        public int Left, Top, Right, Bottom;

        public readonly Area Area => new(Left, Top, Right - Left, Bottom - Top);
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct Message { public nint Window; public uint Id; public nuint W; public nint L; public uint Time; public Point At; public uint Private; }

    [StructLayout(LayoutKind.Sequential)]
    public struct MonitorData { public uint Bytes; public Rect Monitor, Work; public uint Flags; }

    [StructLayout(LayoutKind.Sequential)]
    public struct MouseInput { public int X, Y; public uint Data, Flags, Time; public nuint Extra; }

    [StructLayout(LayoutKind.Sequential)]
    public struct KeyInput { public ushort Key, Scan; public uint Flags, Time; public nuint Extra; }

    [StructLayout(LayoutKind.Explicit)]
    public struct InputUnion { [FieldOffset(0)] public MouseInput Mouse; [FieldOffset(0)] public KeyInput Key; }

    [StructLayout(LayoutKind.Sequential)]
    public struct Input { public uint Type; public InputUnion What; }

    [StructLayout(LayoutKind.Sequential)]
    public struct RawDevice { public ushort Page, Usage; public uint Flags; public nint Window; }

    [StructLayout(LayoutKind.Sequential)]
    public struct RawHeader { public uint Type, Bytes; public nint Device; public nuint W; }

    [StructLayout(LayoutKind.Sequential)]
    public struct RawKeyboard { public RawHeader Header; public ushort Scan, Flags, Reserved, Key; public uint Message, Extra; }

    [StructLayout(LayoutKind.Sequential)]
    public struct BitmapHeader
    {
        public uint Bytes; public int Width, Height; public ushort Planes, Bits; public uint Compression, ImageBytes;
        public int XPerMetre, YPerMetre; public uint Used, Important;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct BlurBehind { public uint Flags; public int Enable; public nint Region; public int OnMaximized; }

    [LibraryImport("user32")] public static partial nint GetForegroundWindow();
    [LibraryImport("user32")] public static partial int SetForegroundWindow(nint window);
    [LibraryImport("user32")] public static partial int ShowWindowAsync(nint window, int how);
    [LibraryImport("user32")] public static partial int IsWindowVisible(nint window);
    [LibraryImport("user32")] public static partial int IsIconic(nint window);
    [LibraryImport("user32")] public static partial int IsZoomed(nint window);
    [LibraryImport("user32")] public static partial int GetWindowTextLengthW(nint window);
    [LibraryImport("user32")] public static partial int GetWindowTextW(nint window, char* text, int length);
    [LibraryImport("user32")] public static partial int GetClassNameW(nint window, char* text, int length);
    [LibraryImport("user32")] public static partial int GetWindowRect(nint window, out Rect rect);
    [LibraryImport("user32")] public static partial nint GetWindowLongPtrW(nint window, int index);
    [LibraryImport("user32")] public static partial uint GetWindowThreadProcessId(nint window, out uint process);
    [LibraryImport("user32")] public static partial int EnumWindows(delegate* unmanaged<nint, nint, int> each, nint data);
    [LibraryImport("user32")] public static partial nint WindowFromPoint(Point point);
    [LibraryImport("user32")] public static partial nint GetAncestor(nint window, uint which);
    [LibraryImport("user32")] public static partial int EnumDisplayMonitors(nint dc, nint clip, delegate* unmanaged<nint, nint, Rect*, nint, int> each, nint data);
    [LibraryImport("user32")] public static partial int GetMonitorInfoW(nint monitor, ref MonitorData info);
    [LibraryImport("user32")] public static partial nint MonitorFromPoint(Point point, uint otherwise);
    [LibraryImport("shcore")] public static partial int GetDpiForMonitor(nint monitor, int kind, out uint x, out uint y);
    [LibraryImport("user32")] public static partial int GetSystemMetrics(int index);
    [LibraryImport("user32")] public static partial nint SetThreadDpiAwarenessContext(nint context);
    [LibraryImport("user32")] public static partial int SetProcessDpiAwarenessContext(nint context);
    [LibraryImport("user32")] public static partial int SystemParametersInfoW(uint action, uint parameter, out int value, uint update);

    [LibraryImport("user32", SetLastError = true)] public static partial uint SendInput(uint count, Input* inputs, int size);
    [LibraryImport("user32")] public static partial short VkKeyScanExW(ushort character, nint layout);
    [LibraryImport("user32")] public static partial uint MapVirtualKeyExW(uint code, uint kind, nint layout);
    [LibraryImport("user32")] public static partial nint GetKeyboardLayout(uint thread);
    [LibraryImport("user32")] public static partial short GetAsyncKeyState(int key);

    [LibraryImport("user32", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    public static partial nint CreateWindowExW(uint extended, string type, string? title, uint style, int x, int y, int width, int height, nint parent, nint menu, nint instance, nint data);
    [LibraryImport("user32")] public static partial int DestroyWindow(nint window);
    [LibraryImport("user32")] public static partial int ShowWindow(nint window, int how);
    [LibraryImport("user32")] public static partial int GetMessageW(out Message message, nint window, uint from, uint to);
    [LibraryImport("user32")] public static partial int PeekMessageW(out Message message, nint window, uint from, uint to, uint remove);
    [LibraryImport("user32")] public static partial nint DispatchMessageW(in Message message);
    [LibraryImport("user32")] public static partial int PostMessageW(nint window, uint message, nuint w, nint l);
    [LibraryImport("user32")] public static partial int PostThreadMessageW(uint thread, uint message, nuint w, nint l);
    [LibraryImport("kernel32")] public static partial uint GetCurrentThreadId();
    [LibraryImport("user32")]
    public static partial nint SetWinEventHook(uint from, uint to, nint module, delegate* unmanaged<nint, uint, nint, int, int, uint, uint, void> heard, uint process, uint thread, uint flags);
    [LibraryImport("user32")] public static partial int UnhookWinEvent(nint hook);
    [LibraryImport("user32", SetLastError = true)] public static partial int RegisterRawInputDevices(RawDevice* devices, uint count, uint size);
    [LibraryImport("user32")] public static partial uint GetRawInputData(nint input, uint command, void* data, ref uint size, uint header);
    [LibraryImport("user32", SetLastError = true)] public static partial int SetWindowDisplayAffinity(nint window, uint affinity);
    [LibraryImport("user32", SetLastError = true)] public static partial int SetLayeredWindowAttributes(nint window, uint key, byte alpha, uint flags);
    [LibraryImport("user32", SetLastError = true)] public static partial int SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);
    [LibraryImport("user32", StringMarshalling = StringMarshalling.Utf16)] public static partial nint FindWindowW(string type, string title);
    [LibraryImport("user32")] public static partial nint BeginDeferWindowPos(int count);
    [LibraryImport("user32")] public static partial nint DeferWindowPos(nint all, nint window, nint after, int x, int y, int width, int height, uint flags);
    [LibraryImport("user32")] public static partial int EndDeferWindowPos(nint all);
    [LibraryImport("winmm")] public static partial uint timeBeginPeriod(uint milliseconds);
    [LibraryImport("winmm")] public static partial uint timeEndPeriod(uint milliseconds);
    [LibraryImport("gdi32")] public static partial nint CreateRectRgn(int left, int top, int right, int bottom);
    [LibraryImport("dwmapi")] public static partial int DwmEnableBlurBehindWindow(nint window, in BlurBehind blur);

    [LibraryImport("user32")] public static partial nint GetDC(nint window);
    [LibraryImport("user32")] public static partial int ReleaseDC(nint window, nint dc);
    [LibraryImport("gdi32")] public static partial nint CreateCompatibleDC(nint dc);
    [LibraryImport("gdi32")] public static partial int DeleteDC(nint dc);
    [LibraryImport("gdi32")] public static partial nint CreateDIBSection(nint dc, in BitmapHeader header, uint usage, out byte* bits, nint section, uint offset);
    [LibraryImport("gdi32")] public static partial nint SelectObject(nint dc, nint what);
    [LibraryImport("gdi32")] public static partial int DeleteObject(nint what);
    [LibraryImport("gdi32", SetLastError = true)] public static partial int BitBlt(nint to, int x, int y, int width, int height, nint from, int fromX, int fromY, uint how);
    [LibraryImport("gdi32")] public static partial int GdiFlush();

    [LibraryImport("dwmapi")] public static partial int DwmGetWindowAttribute(nint window, uint attribute, void* value, uint size);
    [LibraryImport("kernel32")] public static partial nint OpenProcess(uint access, int inherit, uint process);
    [LibraryImport("kernel32")] public static partial int CloseHandle(nint handle);
    [LibraryImport("kernel32")] public static partial int QueryFullProcessImageNameW(nint process, uint flags, char* name, ref uint length);
    [LibraryImport("kernel32")] public static partial nint GetCurrentProcess();
    [LibraryImport("advapi32")] public static partial int OpenProcessToken(nint process, uint access, out nint token);
    [LibraryImport("advapi32")] public static partial int GetTokenInformation(nint token, int kind, void* data, uint length, out uint needed);
    [LibraryImport("advapi32")] public static partial byte* GetSidSubAuthorityCount(nint sid);
    [LibraryImport("advapi32")] public static partial uint* GetSidSubAuthority(nint sid, uint index);
}
